using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SistemaERP.Data;
using SistemaERP.Models;
using SistemaERP.Services;

namespace SistemaERP.Controllers
{
    [Authorize]
    public class ClientesController : Controller
    {
        private readonly ApplicationDbContext _db;
        private readonly ClientesService _svc;

        public ClientesController(ApplicationDbContext db, ClientesService svc)
        { _db = db; _svc = svc; }

        // ── LISTADO ───────────────────────────────────────────
        public async Task<IActionResult> Index(
            string? q, string? abc, string? estado,
            string? credito, int page = 1)
        {
            ViewData["Title"] = "Clientes";
            ViewData["Breadcrumb"] = "Clientes";

            var query = _db.Clientes
                .Include(c => c.ListaPrecio)
                .Include(c => c.Zona)
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(q))
                query = query.Where(c =>
                    c.NombreComercial.Contains(q) || c.RazonSocial.Contains(q) ||
                    c.NIT.Contains(q) || c.Telefono!.Contains(q));

            if (!string.IsNullOrWhiteSpace(abc)) query = query.Where(c => c.ClasificacionABC == abc);
            if (estado == "activo") query = query.Where(c => c.Activo);
            if (estado == "inactivo") query = query.Where(c => !c.Activo);
            if (credito == "bloqueado") query = query.Where(c => c.EstadoCredito != "ACTIVO");
            if (credito == "vencido")
            {
                var idsVencidos = await _db.CuentasPorCobrar
                    .Where(cx => cx.Estado == "VENCIDA")
                    .Select(cx => cx.ClienteId)
                    .Distinct().ToListAsync();
                query = query.Where(c => idsVencidos.Contains(c.Id));
            }

            int total = await query.CountAsync();
            int pageSize = 20;
            var clientes = await query.OrderBy(c => c.NombreComercial)
                .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();

            // KPIs
            var totalClientes = await _db.Clientes.CountAsync(c => c.Activo);
            var clientesA = await _db.Clientes.CountAsync(c => c.ClasificacionABC == "A" && c.Activo);
            var clientesBloq = await _db.Clientes.CountAsync(c => c.EstadoCredito != "ACTIVO" && c.Activo);
            var solicitudesPend = await _db.SolicitudesCredito.CountAsync(s => s.Estado == "PENDIENTE");

            var zonas = await _db.ZonasGeograficas.Where(z => z.Activo).ToListAsync();
            var listas = await _db.ListasPrecios.Where(l => l.Activo).ToListAsync();
            var vendedores = await _db.Users.Where(u => u.Activo).OrderBy(u => u.NombreCompleto).ToListAsync();

            ViewBag.Clientes = clientes;
            ViewBag.Total = total;
            ViewBag.Page = page;
            ViewBag.PageSize = pageSize;
            ViewBag.Q = q;
            ViewBag.ABC = abc;
            ViewBag.Estado = estado;
            ViewBag.Credito = credito;
            ViewBag.TotalClientes = totalClientes;
            ViewBag.ClientesA = clientesA;
            ViewBag.ClientesBloq = clientesBloq;
            ViewBag.SolicitudesPend = solicitudesPend;
            ViewBag.Zonas = zonas;
            ViewBag.Listas = listas;
            ViewBag.Vendedores = vendedores;
            return View();
        }

        // ── CREAR ─────────────────────────────────────────────
        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Crear([FromBody] ClienteCreateDto dto)
        {
            if (await _db.Clientes.AnyAsync(c => c.NIT == dto.NIT))
                return Json(new { ok = false, msg = $"Ya existe un cliente con NIT {dto.NIT}." });

            var cliente = new Cliente
            {
                TipoPersona = dto.TipoPersona,
                NIT = dto.NIT.Trim(),
                DPI = dto.DPI,
                NombreComercial = dto.NombreComercial.Trim(),
                RazonSocial = dto.RazonSocial.Trim(),
                Direccion = dto.Direccion,
                Telefono = dto.Telefono,
                TelefonoAlterno = dto.TelefonoAlterno,
                Email = dto.Email,
                EmailFacturacion = dto.EmailFacturacion,
                RegimenFiscal = dto.RegimenFiscal,
                EsAgenteRetenedorIVA = dto.EsAgenteRetenedorIVA,
                EsAgenteRetenedorISR = dto.EsAgenteRetenedorISR,
                ListaPrecioId = dto.ListaPrecioId > 0 ? dto.ListaPrecioId : null,
                ZonaId = dto.ZonaId > 0 ? dto.ZonaId : null,
                TieneCredito = dto.TieneCredito,
                LimiteCredito = dto.LimiteCredito,
                DiasCredito = dto.DiasCredito,
                ClasificacionABC = "C",
                EstadoCredito = "ACTIVO",
                Activo = true,
                FechaCreacion = DateTime.Now,
                CreadoPor = User.Identity?.Name
            };
            _db.Clientes.Add(cliente);
            await _db.SaveChangesAsync();

            // Contactos
            foreach (var ct in dto.Contactos ?? new())
            {
                _db.ClientesContactos.Add(new ClienteContacto
                {
                    ClienteId = cliente.Id,
                    Nombre = ct.Nombre,
                    Tipo = ct.Tipo,
                    Telefono = ct.Telefono,
                    Email = ct.Email,
                    Activo = true
                });
            }

            // Referencias comerciales
            foreach (var ref_ in dto.Referencias ?? new())
            {
                _db.ClientesReferencias.Add(new ClienteReferencia
                {
                    ClienteId = cliente.Id,
                    NombreProveedor = ref_.NombreProveedor,
                    Telefono = ref_.Telefono,
                    Contacto = ref_.Contacto,
                    MontoCredito = ref_.MontoCredito
                });
            }

            // Inscribir en fidelización si aplica
            if (dto.InscribirFidelizacion)
            {
                _db.ProgramasFidelizacion.Add(new ProgramaFidelizacion
                {
                    ClienteId = cliente.Id,
                    NivelMembresia = "BRONCE",
                    PuntosActuales = 0,
                    FechaInscripcion = DateTime.Now
                });
            }

            await _db.SaveChangesAsync();
            return Json(new { ok = true, msg = "Cliente creado correctamente.", id = cliente.Id });
        }

        // ── DETALLE ───────────────────────────────────────────
        [HttpGet]
        public async Task<IActionResult> Detalle(int id)
        {
            var c = await _db.Clientes
                .Include(x => x.ListaPrecio)
                .Include(x => x.Zona)
                .Include(x => x.Contactos.Where(ct => ct.Activo))
                .Include(x => x.Referencias)
                .Include(x => x.SolicitudesCredito.OrderByDescending(s => s.Fecha).Take(5))
                .FirstOrDefaultAsync(x => x.Id == id);

            if (c == null) return NotFound();

            var programa = await _db.ProgramasFidelizacion
                .Include(p => p.Transacciones.OrderByDescending(t => t.Fecha).Take(10))
                .FirstOrDefaultAsync(p => p.ClienteId == id);

            var cxcResumen = await _db.CuentasPorCobrar
                .Where(cx => cx.ClienteId == id)
                .GroupBy(cx => cx.Estado)
                .Select(g => new { Estado = g.Key, Total = g.Sum(cx => cx.SaldoPendiente), Cant = g.Count() })
                .ToListAsync();

            var retencionesCliente = await _db.Retenciones
                .Where(r => r.VentaId.HasValue)
                .Join(_db.VentasEncabezado.Where(v => v.ClienteId == id),
                      r => r.VentaId, v => v.Id, (r, v) => r)
                .OrderByDescending(r => r.Fecha)
                .Take(10)
                .Select(r => new { r.TipoRetencion, r.MontoRetencion, r.NumeroConstancia, fecha = r.Fecha.ToString("dd/MM/yyyy") })
                .ToListAsync();

            var ultimasVentas = await _db.VentasEncabezado
                .Where(v => v.ClienteId == id && v.Estado != "ANULADA")
                .OrderByDescending(v => v.Fecha)
                .Take(5)
                .Select(v => new { v.NumeroVenta, v.Fecha, v.Total, v.TipoVenta, v.Estado })
                .ToListAsync();

            return Json(new
            {
                c.Id,
                c.TipoPersona,
                c.NIT,
                c.DPI,
                c.NombreComercial,
                c.RazonSocial,
                c.Direccion,
                c.Telefono,
                c.TelefonoAlterno,
                c.Email,
                c.EmailFacturacion,
                c.RegimenFiscal,
                c.EsAgenteRetenedorIVA,
                c.EsAgenteRetenedorISR,
                c.ListaPrecioId,
                listaPrecio = c.ListaPrecio?.Nombre,
                c.ZonaId,
                zona = c.Zona?.Nombre,
                c.TieneCredito,
                c.LimiteCredito,
                c.DiasCredito,
                c.SaldoPendiente,
                c.EstadoCredito,
                c.MotivoBloqueo,
                c.ClasificacionABC,
                c.PuntosAcumulados,
                c.FechaUltimaCompra,
                c.Activo,
                creditoDisponible = c.LimiteCredito - c.SaldoPendiente,
                contactos = c.Contactos.Select(ct => new { ct.Id, ct.Nombre, ct.Tipo, ct.Telefono, ct.Email }),
                referencias = c.Referencias.Select(r => new { r.Id, r.NombreProveedor, r.Telefono, r.Contacto, r.MontoCredito }),
                solicitudes = c.SolicitudesCredito.Select(s => new { s.Id, s.MontoSolicitado, DiasCredito = s.DiasSolicitados, s.Estado, Motivo = s.Justificacion, fecha = s.Fecha.ToString("dd/MM/yyyy"), s.EsTemporal }),
                programa = programa == null ? null : new
                {
                    programa.NivelMembresia,
                    programa.PuntosActuales,
                    programa.PuntosTotalesGanados,
                    programa.PuntosTotalesRedimidos,
                    transacciones = programa.Transacciones.Select(t => new { t.Tipo, t.Puntos, t.Referencia, fecha = t.Fecha.ToString("dd/MM HH:mm") })
                },
                cxcResumen,
                retencionesCliente,
                ultimasVentas = ultimasVentas.Select(v => new { v.NumeroVenta, fecha = v.Fecha.ToString("dd/MM/yyyy"), v.Total, v.TipoVenta, v.Estado })
            });
        }

        // ── EDITAR ────────────────────────────────────────────
        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Editar([FromBody] ClienteEditDto dto)
        {
            var c = await _db.Clientes.FindAsync(dto.Id);
            if (c == null) return Json(new { ok = false, msg = "Cliente no encontrado." });

            if (await _db.Clientes.AnyAsync(x => x.NIT == dto.NIT && x.Id != dto.Id))
                return Json(new { ok = false, msg = $"El NIT {dto.NIT} ya está en uso por otro cliente." });

            c.NombreComercial = dto.NombreComercial.Trim();
            c.RazonSocial = dto.RazonSocial.Trim();
            c.NIT = dto.NIT.Trim();
            c.DPI = dto.DPI;
            c.Direccion = dto.Direccion;
            c.Telefono = dto.Telefono;
            c.TelefonoAlterno = dto.TelefonoAlterno;
            c.Email = dto.Email;
            c.EmailFacturacion = dto.EmailFacturacion;
            c.RegimenFiscal = dto.RegimenFiscal;
            c.EsAgenteRetenedorIVA = dto.EsAgenteRetenedorIVA;
            c.EsAgenteRetenedorISR = dto.EsAgenteRetenedorISR;
            c.ListaPrecioId = dto.ListaPrecioId > 0 ? dto.ListaPrecioId : null;
            c.ZonaId = dto.ZonaId > 0 ? dto.ZonaId : null;
            c.DiasCredito = dto.DiasCredito;

            await _db.SaveChangesAsync();
            return Json(new { ok = true, msg = "Cliente actualizado." });
        }

        // ── GESTIÓN DE CRÉDITO ────────────────────────────────
        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> SolicitarCredito([FromBody] SolicitudCreditoDto dto)
        {
            var cliente = await _db.Clientes.FindAsync(dto.ClienteId);
            if (cliente == null) return Json(new { ok = false, msg = "Cliente no encontrado." });

            _db.SolicitudesCredito.Add(new SolicitudCredito
            {
                ClienteId = dto.ClienteId,
                MontoSolicitado = dto.Monto,
                DiasSolicitados = dto.Dias,
                Justificacion = dto.Justificacion,
                EsTemporal = dto.EsTemporal,
                FechaExpiracion = dto.EsTemporal ? DateTime.Today.AddDays(dto.DiasTemporales) : null,
                Estado = "PENDIENTE",
                Fecha = DateTime.Now
            });
            await _db.SaveChangesAsync();
            return Json(new { ok = true, msg = "Solicitud de crédito enviada para aprobación." });
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> AprobarCredito([FromBody] AprobacionCreditoDto dto)
        {
            var sol = await _db.SolicitudesCredito
                .Include(s => s.Cliente)
                .FirstOrDefaultAsync(s => s.Id == dto.SolicitudId);
            if (sol == null) return Json(new { ok = false, msg = "Solicitud no encontrada." });

            sol.Estado = dto.Aprobado ? "APROBADO" : "RECHAZADO";
            sol.AprobadoPor = User.Identity?.Name;
            sol.MotivoRechazo = dto.Aprobado ? null : dto.Motivo;
            sol.FechaResolucion = DateTime.Now;

            if (dto.Aprobado && sol.Cliente != null)
            {
                sol.Cliente.LimiteCredito = dto.NuevoLimite ?? sol.MontoSolicitado;
                sol.Cliente.DiasCredito = sol.DiasSolicitados;
                sol.Cliente.TieneCredito = true;
                sol.Cliente.EstadoCredito = "ACTIVO";
            }

            await _db.SaveChangesAsync();
            return Json(new { ok = true, msg = dto.Aprobado ? "Crédito aprobado." : "Crédito rechazado." });
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> BloquearCliente([FromBody] BloqueoDto dto)
        {
            var c = await _db.Clientes.FindAsync(dto.ClienteId);
            if (c == null) return Json(new { ok = false, msg = "Cliente no encontrado." });

            c.EstadoCredito = dto.TipoBloqueo;
            c.MotivoBloqueo = dto.Motivo;

            await _db.SaveChangesAsync();
            return Json(new { ok = true, msg = $"Cliente {dto.TipoBloqueo.Replace("_", " ").ToLower()}." });
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> DesbloquearCliente([FromBody] IdClienteDto dto)
        {
            var c = await _db.Clientes.FindAsync(dto.ClienteId);
            if (c == null) return Json(new { ok = false, msg = "No encontrado." });
            c.EstadoCredito = "ACTIVO";
            c.MotivoBloqueo = null;
            await _db.SaveChangesAsync();
            return Json(new { ok = true, msg = "Cliente desbloqueado." });
        }

        // ── CONTACTOS ─────────────────────────────────────────
        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> GuardarContacto([FromBody] ContactoDto dto)
        {
            if (dto.Id > 0)
            {
                var ct = await _db.ClientesContactos.FindAsync(dto.Id);
                if (ct != null) { ct.Nombre = dto.Nombre; ct.Tipo = dto.Tipo; ct.Telefono = dto.Telefono; ct.Email = dto.Email; }
            }
            else
            {
                _db.ClientesContactos.Add(new ClienteContacto
                {
                    ClienteId = dto.ClienteId,
                    Nombre = dto.Nombre,
                    Tipo = dto.Tipo,
                    Telefono = dto.Telefono,
                    Email = dto.Email,
                    Activo = true
                });
            }
            await _db.SaveChangesAsync();
            return Json(new { ok = true, msg = "Contacto guardado." });
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> EliminarContacto([FromBody] ClienteIdDto dto)
        {
            var ct = await _db.ClientesContactos.FindAsync(dto.Id);
            if (ct != null) { ct.Activo = false; await _db.SaveChangesAsync(); }
            return Json(new { ok = true });
        }

        // ── ANÁLISIS ──────────────────────────────────────────
        [HttpGet]
        public async Task<IActionResult> Analisis(int id)
        {
            var analisis = await _svc.AnalizarClienteAsync(id);
            return Json(analisis);
        }

        // ── ABC MANUAL ────────────────────────────────────────
        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> RecalcularABC()
        {
            await _svc.RecalcularABCAsync();
            return Json(new { ok = true, msg = "Clasificación ABC recalculada." });
        }

        // ── FIDELIZACIÓN ──────────────────────────────────────
        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> InscribirFidelizacion([FromBody] IdClienteDto dto)
        {
            if (await _db.ProgramasFidelizacion.AnyAsync(p => p.ClienteId == dto.ClienteId))
                return Json(new { ok = false, msg = "El cliente ya está inscrito." });

            _db.ProgramasFidelizacion.Add(new ProgramaFidelizacion
            {
                ClienteId = dto.ClienteId,
                NivelMembresia = "BRONCE",
                PuntosActuales = 0,
                FechaInscripcion = DateTime.Now
            });
            await _db.SaveChangesAsync();
            return Json(new { ok = true, msg = "Cliente inscrito en el programa de fidelización." });
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> RedimirPuntos([FromBody] RedimirPuntosDto dto)
        {
            var (ok, msg, descuento) = await _svc.RedimirPuntosAsync(dto.ClienteId, dto.Puntos);
            return Json(new { ok, msg, descuento });
        }

        // ── TOGGLE ACTIVO ─────────────────────────────────────
        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> ToggleActivo([FromBody] ClienteIdDto dto)
        {
            var c = await _db.Clientes.FindAsync(dto.Id);
            if (c == null) return Json(new { ok = false });
            c.Activo = !c.Activo;
            await _db.SaveChangesAsync();
            return Json(new { ok = true, activo = c.Activo, msg = c.Activo ? "Cliente activado." : "Cliente desactivado." });
        }
    }

    // ── DTOs ──────────────────────────────────────────────────
    public class ClienteCreateDto
    {
        public string TipoPersona { get; set; } = "JURIDICA";
        public string NIT { get; set; } = "";
        public string? DPI { get; set; }
        public string NombreComercial { get; set; } = "";
        public string RazonSocial { get; set; } = "";
        public string? Direccion { get; set; }
        public string? Telefono { get; set; }
        public string? TelefonoAlterno { get; set; }
        public string? Email { get; set; }
        public string? EmailFacturacion { get; set; }
        public string RegimenFiscal { get; set; } = "GENERAL";
        public bool EsAgenteRetenedorIVA { get; set; }
        public bool EsAgenteRetenedorISR { get; set; }
        public int ListaPrecioId { get; set; }
        public int ZonaId { get; set; }
        public bool TieneCredito { get; set; }
        public decimal LimiteCredito { get; set; }
        public int DiasCredito { get; set; }
        public bool InscribirFidelizacion { get; set; }
        public List<ContactoDto>? Contactos { get; set; }
        public List<ReferenciaDto>? Referencias { get; set; }
    }
    public class ClienteEditDto
    {
        public int Id { get; set; }
        public string NIT { get; set; } = ""; public string NombreComercial { get; set; } = "";
        public string RazonSocial { get; set; } = ""; public string? DPI { get; set; }
        public string? Direccion { get; set; }
        public string? Telefono { get; set; }
        public string? TelefonoAlterno { get; set; }
        public string? Email { get; set; }
        public string? EmailFacturacion { get; set; }
        public string RegimenFiscal { get; set; } = "GENERAL";
        public bool EsAgenteRetenedorIVA { get; set; }
        public bool EsAgenteRetenedorISR { get; set; }
        public int ListaPrecioId { get; set; }
        public int ZonaId { get; set; }
        public int DiasCredito { get; set; }
    }
    public class SolicitudCreditoDto { public int ClienteId { get; set; } public decimal Monto { get; set; } public int Dias { get; set; } public string? Justificacion { get; set; } public bool EsTemporal { get; set; } public int DiasTemporales { get; set; } }
    public class AprobacionCreditoDto { public int SolicitudId { get; set; } public bool Aprobado { get; set; } public decimal? NuevoLimite { get; set; } public string? Motivo { get; set; } }
    public class BloqueoDto { public int ClienteId { get; set; } public string TipoBloqueo { get; set; } = "BLOQUEADO_TOTAL"; public string Motivo { get; set; } = ""; }
    public class ContactoDto { public int Id { get; set; } public int ClienteId { get; set; } public string Nombre { get; set; } = ""; public string Tipo { get; set; } = "GENERAL"; public string? Telefono { get; set; } public string? Email { get; set; } }
    public class ReferenciaDto { public string NombreProveedor { get; set; } = ""; public string? Telefono { get; set; } public string? Contacto { get; set; } public decimal? MontoCredito { get; set; } }
    public class IdClienteDto { public int ClienteId { get; set; } }
    public class ClienteIdDto { public int Id { get; set; } }
    public class RedimirPuntosDto { public int ClienteId { get; set; } public decimal Puntos { get; set; } }
}
