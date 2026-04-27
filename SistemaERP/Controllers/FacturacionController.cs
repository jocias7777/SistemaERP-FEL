using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SistemaERP.Data;
using SistemaERP.Models;
using SistemaERP.Services;

namespace SistemaERP.Controllers
{
    [Authorize]
    public class FacturacionController : Controller
    {
        private readonly ApplicationDbContext _db;
        private readonly FELService _fel;
        private readonly IConfiguration _cfg;

        public FacturacionController(ApplicationDbContext db, FELService fel, IConfiguration cfg)
        { _db = db; _fel = fel; _cfg = cfg; }

        // ── LISTADO DOCUMENTOS ────────────────────────────────
        public async Task<IActionResult> Index(
            string? q, string? tipoDTE, string? estado,
            DateTime? fechaDesde, DateTime? fechaHasta, int page = 1)
        {
            ViewData["Title"] = "Facturación FEL";
            ViewData["Breadcrumb"] = "Ventas";

            fechaDesde ??= new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
            fechaHasta ??= DateTime.Today;

            var query = _db.DocumentosFEL
                .Include(d => d.Venta).ThenInclude(v => v!.Cliente)
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(q))
                query = query.Where(d =>
                    d.NumeroAutorizacion!.Contains(q) ||
                    d.Numero!.Contains(q) ||
                    d.Venta!.Cliente!.NombreComercial.Contains(q) ||
                    d.Venta.Cliente.NIT.Contains(q));

            if (!string.IsNullOrWhiteSpace(tipoDTE)) query = query.Where(d => d.TipoDTE == tipoDTE);
            if (!string.IsNullOrWhiteSpace(estado)) query = query.Where(d => d.Estado == estado);

            query = query.Where(d => d.Fecha.Date >= fechaDesde.Value.Date && d.Fecha.Date <= fechaHasta.Value.Date);

            int total = await query.CountAsync();
            int pageSize = 25;
            var docs = await query
                .OrderByDescending(d => d.Fecha)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            // KPIs del período
            var kpis = await _db.DocumentosFEL
                .Where(d => d.Fecha.Date >= fechaDesde.Value.Date && d.Fecha.Date <= fechaHasta.Value.Date)
                .GroupBy(d => d.Estado)
                .Select(g => new { Estado = g.Key, Cantidad = g.Count() })
                .ToListAsync();

            var totalVentasPeriodo = await _db.VentasEncabezado
                .Where(v => v.Fecha.Date >= fechaDesde.Value.Date && v.Fecha.Date <= fechaHasta.Value.Date && v.FELEmitida)
                .SumAsync(v => (decimal?)v.Total) ?? 0;

            ViewBag.Docs = docs;
            ViewBag.Total = total;
            ViewBag.Page = page;
            ViewBag.PageSize = pageSize;
            ViewBag.Q = q;
            ViewBag.TipoDTE = tipoDTE;
            ViewBag.Estado = estado;
            ViewBag.FechaDesde = fechaDesde.Value.ToString("yyyy-MM-dd");
            ViewBag.FechaHasta = fechaHasta.Value.ToString("yyyy-MM-dd");
            ViewBag.Kpis = kpis;
            ViewBag.TotalPeriodo = totalVentasPeriodo;
            ViewBag.Certificador = _cfg["FEL:Certificador"] ?? "INFILE";
            return View();
        }

        // ── EMITIR DTE MANUAL ─────────────────────────────────
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EmitirDTE([FromBody] EmitirDTEDto dto)
        {
            // Validar NIT módulo 11
            if (!NitValidator.Validar(dto.NITReceptor))
                return Json(new { ok = false, msg = $"NIT inválido: {dto.NITReceptor}. Verifica el número." });

            // Obtener empresa
            var empresa = await _db.Empresas.FirstOrDefaultAsync();
            if (empresa == null) return Json(new { ok = false, msg = "No hay empresa configurada." });

            // Obtener o crear venta relacionada
            VentaEncabezado? venta = null;
            if (dto.VentaId.HasValue)
                venta = await _db.VentasEncabezado.FindAsync(dto.VentaId.Value);

            var correlativo = await _db.DocumentosFEL.CountAsync() + 1;

            var doc = new DocumentoFEL
            {
                VentaId = dto.VentaId,
                TipoDTE = dto.TipoDTE,
                Serie = $"{DateTime.Now.Year}{dto.TipoDTE}",
                Numero = correlativo.ToString("D8"),
                Estado = "PENDIENTE",
                Fecha = DateTime.Now
            };
            _db.DocumentosFEL.Add(doc);
            await _db.SaveChangesAsync();

            // Construir DTEInput
            var input = new DTEInput
            {
                TipoDTE = dto.TipoDTE,
                Empresa = new EmpresaDTO
                {
                    NIT = empresa.NIT,
                    Nombre = empresa.Nombre,
                    RazonSocial = empresa.Nombre,
                    Direccion = empresa.Direccion,
                    Email = empresa.Email
                },
                NITReceptor = NitValidator.FormatearNIT(dto.NITReceptor),
                NombreReceptor = dto.NombreReceptor,
                DireccionReceptor = dto.DireccionReceptor,
                EmailReceptor = dto.EmailReceptor,
                Moneda = dto.Moneda ?? "GTQ",
                Items = dto.Items.Select((i, idx) => new ItemDTEInput
                {
                    NumeroLinea = idx + 1,
                    Cantidad = i.Cantidad,
                    UnidadMedida = i.UnidadMedida ?? "UNI",
                    Descripcion = i.Descripcion,
                    PrecioUnitario = i.PrecioUnitario,
                    Descuento = i.Descuento,
                    TipoImpuesto = i.TipoImpuesto,
                    MontoGravable = i.TipoImpuesto == "AFECTO" ? (i.Cantidad * i.PrecioUnitario - i.Descuento) / 1.12m : 0,
                    IVA = i.TipoImpuesto == "AFECTO" ? ((i.Cantidad * i.PrecioUnitario - i.Descuento) / 1.12m) * 0.12m : 0,
                    Total = i.Cantidad * i.PrecioUnitario - i.Descuento,
                    EsServicio = i.EsServicio
                }).ToList()
            };

            // Calcular ISR/IVA para FESP
            if (dto.TipoDTE == "FESP")
            {
                decimal totalBruto = input.Items.Sum(i => i.Total);
                decimal ivaFESP = totalBruto * 0.12m;
                decimal isrFESP = totalBruto * 0.05m;
                doc.XMLGenerado = $"ISR: Q{isrFESP:N2} / IVA: Q{ivaFESP:N2}";
            }

            var certName = _cfg["FEL:Certificador"] ?? "INFILE";
            var resultado = await _fel.CertificarDTEAsync(doc, input, certName);

            if (resultado.Exitoso && venta != null)
            {
                venta.FELEmitida = true;
                venta.TipoDTE = dto.TipoDTE;
                venta.NumeroAutorizacionSAT = resultado.NumeroAutorizacion;
                venta.FechaAutorizacionSAT = resultado.FechaAutorizacion;
                venta.EstadoFEL = "CERTIFICADO";
                await _db.SaveChangesAsync();
            }

            return Json(new
            {
                ok = resultado.Exitoso || resultado.Contingencia,
                msg = resultado.Exitoso
                    ? $"DTE {dto.TipoDTE} certificado correctamente."
                    : resultado.Contingencia
                        ? "Modo contingencia activado. El DTE se certificará cuando el SAT esté disponible."
                        : resultado.Error,
                docId = doc.Id,
                autorizacion = resultado.NumeroAutorizacion,
                contingencia = resultado.Contingencia,
                estado = doc.Estado
            });
        }

        // ── ANULAR DTE ────────────────────────────────────────
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AnularDTE([FromBody] AnulacionDto dto)
        {
            if (string.IsNullOrWhiteSpace(dto.Motivo))
                return Json(new { ok = false, msg = "El motivo de anulación es obligatorio." });

            var certName = _cfg["FEL:Certificador"] ?? "INFILE";
            var resultado = await _fel.AnularDTEAsync(dto.DocumentoId, dto.Motivo, certName);

            if (!resultado.Exitoso)
                return Json(new { ok = false, msg = resultado.Error });

            // Si venció el plazo, sugerir nota de crédito
            return Json(new { ok = true, msg = "Documento anulado correctamente.", numeroAnulacion = resultado.NumeroAnulacion });
        }

        // ── EMITIR NOTA DE CRÉDITO DE ANULACIÓN ──────────────
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EmitirNotaCreditoAnulacion([FromBody] NotaCreditoAnulacionDto dto)
        {
            var docOriginal = await _db.DocumentosFEL
                .Include(d => d.Venta).ThenInclude(v => v!.Detalles).ThenInclude(d => d.Producto)
                .Include(d => d.Venta).ThenInclude(v => v!.Cliente)
                .FirstOrDefaultAsync(d => d.Id == dto.DocumentoOriginalId);

            if (docOriginal == null) return Json(new { ok = false, msg = "Documento original no encontrado." });
            if (docOriginal.Estado != "CERTIFICADO") return Json(new { ok = false, msg = "Solo se pueden anular documentos certificados." });

            var empresa = await _db.Empresas.FirstOrDefaultAsync();
            if (empresa == null) return Json(new { ok = false, msg = "Empresa no configurada." });

            var ncDoc = new DocumentoFEL
            {
                TipoDTE = "NCRE",
                Serie = $"{DateTime.Now.Year}NCRE",
                Numero = (await _db.DocumentosFEL.CountAsync() + 1).ToString("D8"),
                Estado = "PENDIENTE",
                DocumentoAnuladoId = dto.DocumentoOriginalId,
                EsAnulacion = true,
                Fecha = DateTime.Now
            };
            _db.DocumentosFEL.Add(ncDoc);
            await _db.SaveChangesAsync();

            var venta = docOriginal.Venta;
            var cliente = venta?.Cliente;

            var input = new DTEInput
            {
                TipoDTE = "NCRE",
                Empresa = new EmpresaDTO { NIT = empresa.NIT, Nombre = empresa.Nombre, Direccion = empresa.Direccion },
                NITReceptor = cliente?.NIT ?? "CF",
                NombreReceptor = cliente?.NombreComercial ?? "Consumidor Final",
                Items = venta?.Detalles.Select((d, i) => new ItemDTEInput
                {
                    NumeroLinea = i + 1,
                    Cantidad = d.Cantidad,
                    Descripcion = $"ANULACIÓN: {d.Producto?.Nombre ?? "Producto"}",
                    PrecioUnitario = d.PrecioUnitario,
                    Descuento = 0,
                    TipoImpuesto = "AFECTO",
                    MontoGravable = (d.Cantidad * d.PrecioUnitario) / 1.12m,
                    IVA = ((d.Cantidad * d.PrecioUnitario) / 1.12m) * 0.12m,
                    Total = d.Cantidad * d.PrecioUnitario
                }).ToList() ?? new()
            };

            var certName = _cfg["FEL:Certificador"] ?? "INFILE";
            var resultado = await _fel.CertificarDTEAsync(ncDoc, input, certName);

            if (resultado.Exitoso)
                docOriginal.Estado = "ANULADO";

            await _db.SaveChangesAsync();
            return Json(new
            {
                ok = resultado.Exitoso,
                msg = resultado.Exitoso ? "Nota de crédito de anulación emitida." : resultado.Error,
                ncDocId = ncDoc.Id,
                autorizacion = resultado.NumeroAutorizacion
            });
        }

        // ── VALIDAR NIT EN TIEMPO REAL ────────────────────────
        [HttpGet]
        public IActionResult ValidarNIT(string nit)
        {
            bool valido = NitValidator.Validar(nit);
            return Json(new
            {
                valido,
                formateado = valido ? NitValidator.FormatearNIT(nit) : nit,
                msg = valido ? "NIT válido (módulo 11 OK)" : "NIT inválido — el SAT lo rechazará"
            });
        }

        // ── RETENCIONES ───────────────────────────────────────
        public async Task<IActionResult> Retenciones(DateTime? fechaDesde, DateTime? fechaHasta, string? tipo, int page = 1)
        {
            ViewData["Title"] = "Retenciones FEL";
            ViewData["Breadcrumb"] = "Ventas › Facturación FEL";

            fechaDesde ??= new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
            fechaHasta ??= DateTime.Today;

            var query = _db.Retenciones
                .Where(r => r.Fecha.Date >= fechaDesde.Value.Date && r.Fecha.Date <= fechaHasta.Value.Date)
                .AsQueryable();
            if (!string.IsNullOrWhiteSpace(tipo)) query = query.Where(r => r.TipoRetencion == tipo);

            int total = await query.CountAsync();
            int pageSize = 25;
            var retenciones = await query.OrderByDescending(r => r.Fecha).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();

            var totalIVA = await query.Where(r => r.TipoRetencion == "IVA").SumAsync(r => (decimal?)r.MontoRetencion) ?? 0;
            var totalISR = await query.Where(r => r.TipoRetencion == "ISR").SumAsync(r => (decimal?)r.MontoRetencion) ?? 0;

            ViewBag.Retenciones = retenciones;
            ViewBag.Total = total;
            ViewBag.Page = page;
            ViewBag.PageSize = pageSize;
            ViewBag.FechaDesde = fechaDesde.Value.ToString("yyyy-MM-dd");
            ViewBag.FechaHasta = fechaHasta.Value.ToString("yyyy-MM-dd");
            ViewBag.TipoFiltro = tipo;
            ViewBag.TotalIVA = totalIVA;
            ViewBag.TotalISR = totalISR;
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> RegistrarRetencion([FromBody] RetencionDto dto)
        {
            var porcentaje = dto.TipoRetencion == "IVA" ? 5m : 5m; // IVA pequeño contrib: 5%, ISR: 5%
            var monto = dto.BaseRetencion * (porcentaje / 100);
            var constancia = $"RET-{DateTime.Now:yyyyMM}-{(await _db.Retenciones.CountAsync() + 1):D5}";

            _db.Retenciones.Add(new Retencion
            {
                VentaId = dto.VentaId,
                TipoRetencion = dto.TipoRetencion,
                NitRetenedor = dto.NitRetenedor,
                NombreRetenedor = dto.NombreRetenedor,
                BaseRetencion = dto.BaseRetencion,
                PorcentajeRetencion = porcentaje,
                MontoRetencion = monto,
                NumeroConstancia = constancia,
                Fecha = DateTime.Now,
                Estado = "EMITIDA"
            });
            await _db.SaveChangesAsync();
            return Json(new { ok = true, msg = "Retención registrada.", constancia, monto });
        }

        // ── ANULACIONES VIEW ──────────────────────────────────
        public async Task<IActionResult> Anulaciones(string? q, int page = 1)
        {
            ViewData["Title"] = "Anulaciones FEL";
            ViewData["Breadcrumb"] = "Ventas › Facturación FEL";

            var query = _db.DocumentosFEL
                .Include(d => d.Venta).ThenInclude(v => v!.Cliente)
                .Where(d => d.Estado == "CERTIFICADO" || d.Estado == "ANULADO")
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(q))
                query = query.Where(d => d.NumeroAutorizacion!.Contains(q) || d.Numero!.Contains(q));

            int total = await query.CountAsync();
            int pageSize = 25;
            var docs = await query.OrderByDescending(d => d.Fecha).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();

            ViewBag.Docs = docs;
            ViewBag.Total = total;
            ViewBag.Page = page;
            ViewBag.PageSize = pageSize;
            ViewBag.Q = q;
            return View();
        }

        // ── PROFORMA / NOTA ENTREGA (NO FEL) ─────────────────
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EmitirProforma([FromBody] EmitirDTEDto dto)
        {
            // Proforma: mismo flujo pero no se certifica con SAT
            var correlativo = await _db.DocumentosFEL.CountAsync() + 1;
            var doc = new DocumentoFEL
            {
                TipoDTE = "PROFORMA",
                Serie = $"{DateTime.Now.Year}PRF",
                Numero = correlativo.ToString("D8"),
                Estado = "PROFORMA",
                Fecha = DateTime.Now
            };
            _db.DocumentosFEL.Add(doc);
            await _db.SaveChangesAsync();
            return Json(new { ok = true, msg = "Proforma generada.", docId = doc.Id, numero = doc.Numero });
        }

        // ── DETALLE JSON ──────────────────────────────────────
        [HttpGet]
        public async Task<IActionResult> Detalle(int id)
        {
            var doc = await _db.DocumentosFEL
                .Include(d => d.Venta).ThenInclude(v => v!.Cliente)
                .Include(d => d.Venta).ThenInclude(v => v!.Detalles).ThenInclude(d => d.Producto)
                .Include(d => d.Venta).ThenInclude(v => v!.Pagos)
                .Include(d => d.DocumentoAnulado)
                .FirstOrDefaultAsync(d => d.Id == id);

            if (doc == null) return NotFound();

            return Json(new
            {
                doc.Id,
                doc.TipoDTE,
                doc.Serie,
                doc.Numero,
                doc.NumeroAutorizacion,
                doc.FechaAutorizacion,
                doc.Estado,
                doc.ErrorDescripcion,
                doc.EsAnulacion,
                doc.Certificador,
                fecha = doc.Fecha.ToString("dd/MM/yyyy HH:mm"),
                cliente = doc.Venta?.Cliente?.NombreComercial ?? "CF",
                nit = doc.Venta?.Cliente?.NIT ?? "CF",
                total = doc.Venta?.Total ?? 0,
                items = doc.Venta?.Detalles.Select(d => new {
                    nombre = d.Producto?.Nombre,
                    d.Cantidad,
                    d.PrecioUnitario,
                    d.Descuento,
                    d.Total
                }),
                pagos = doc.Venta?.Pagos.Select(p => new { p.FormaPago, p.Monto }),
                docAnulado = doc.DocumentoAnuladoId.HasValue ? new { doc.DocumentoAnulado!.NumeroAutorizacion } : null
            });
        }

        // ── RECERTIFICAR CONTINGENCIA ─────────────────────────
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> RecertificarContingencia([FromBody] FacturacionIdDto dto)
        {
            var doc = await _db.DocumentosFEL.FindAsync(dto.Id);
            if (doc == null || doc.Estado != "CONTINGENCIA")
                return Json(new { ok = false, msg = "Solo se pueden recertificar documentos en contingencia." });

            var empresa = await _db.Empresas.FirstOrDefaultAsync();
            if (empresa == null) return Json(new { ok = false, msg = "Empresa no configurada." });

            // Recertificar con el XML que ya se generó
            var cert = new CertificadorFactory(
                _cfg,
                HttpContext.RequestServices.GetRequiredService<IHttpClientFactory>()
            ).ObtenerCertificador(_cfg["FEL:Certificador"] ?? "INFILE");

            var result = await cert.CertificarAsync(doc.XMLGenerado!, empresa.NIT);
            if (result.Exitoso)
            {
                doc.Estado = "CERTIFICADO";
                doc.NumeroAutorizacion = result.NumeroAutorizacion;
                doc.FechaAutorizacion = result.FechaAutorizacion;
                doc.XMLCertificado = result.XMLCertificado;
                await _db.SaveChangesAsync();
            }
            return Json(new { ok = result.Exitoso, msg = result.Exitoso ? "Recertificado correctamente." : result.Error });
        }
    }

    // ── DTOs Controller ───────────────────────────────────────
    public class EmitirDTEDto
    {
        public string TipoDTE { get; set; } = "FACT";
        public int? VentaId { get; set; }
        public string NITReceptor { get; set; } = "CF";
        public string NombreReceptor { get; set; } = "Consumidor Final";
        public string? DireccionReceptor { get; set; }
        public string? EmailReceptor { get; set; }
        public string? Moneda { get; set; } = "GTQ";
        public List<ItemDTEDto> Items { get; set; } = new();
    }
    public class ItemDTEDto
    {
        public decimal Cantidad { get; set; }
        public string? UnidadMedida { get; set; }
        public string Descripcion { get; set; } = "";
        public decimal PrecioUnitario { get; set; }
        public decimal Descuento { get; set; }
        public string TipoImpuesto { get; set; } = "AFECTO";
        public bool EsServicio { get; set; }
    }
    public class AnulacionDto { public int DocumentoId { get; set; } public string Motivo { get; set; } = ""; }
    public class NotaCreditoAnulacionDto { public int DocumentoOriginalId { get; set; } }
    public class RetencionDto { public int? VentaId { get; set; } public string TipoRetencion { get; set; } = "IVA"; public string NitRetenedor { get; set; } = ""; public string NombreRetenedor { get; set; } = ""; public decimal BaseRetencion { get; set; } }
    public class FacturacionIdDto { public int Id { get; set; } }
}
