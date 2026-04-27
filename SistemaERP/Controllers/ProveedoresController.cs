using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SistemaERP.Data;
using SistemaERP.Models;

namespace SistemaERP.Controllers
{
    [Authorize]
    public class ProveedoresController : Controller
    {
        private readonly ApplicationDbContext _db;
        public ProveedoresController(ApplicationDbContext db) { _db = db; }

        public async Task<IActionResult> Index(string? q, string? estado, string? regimen, int page = 1)
        {
            ViewData["Title"] = "Proveedores";
            ViewData["Breadcrumb"] = "Compras";

            var query = _db.Proveedores.AsQueryable();
            if (!string.IsNullOrWhiteSpace(q))
                query = query.Where(p => p.NombreComercial.Contains(q) || p.NIT.Contains(q) || p.RazonSocial.Contains(q));
            if (estado == "activo") query = query.Where(p => p.Activo);
            if (estado == "inactivo") query = query.Where(p => !p.Activo);
            if (!string.IsNullOrWhiteSpace(regimen)) query = query.Where(p => p.RegimenFiscal == regimen);

            int total = await query.CountAsync();
            int pageSize = 20;
            var proveedores = await query.OrderBy(p => p.NombreComercial)
                .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();

            var kpis = new
            {
                total = await _db.Proveedores.CountAsync(p => p.Activo),
                pendAprobacion = await _db.Proveedores.CountAsync(p => p.EstadoHomologacion == "PENDIENTE"),
                calBaja = await _db.Proveedores.CountAsync(p => p.CalificacionPromedio > 0 && p.CalificacionPromedio < 3 && p.Activo),
                extranjeros = await _db.Proveedores.CountAsync(p => p.EsExtranjero && p.Activo)
            };

            ViewBag.Proveedores = proveedores;
            ViewBag.Total = total;
            ViewBag.Page = page;
            ViewBag.PageSize = pageSize;
            ViewBag.Q = q;
            ViewBag.Estado = estado;
            ViewBag.Regimen = regimen;
            ViewBag.Kpis = kpis;
            return View();
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Crear([FromBody] ProveedorDto dto)
        {
            if (await _db.Proveedores.AnyAsync(p => p.NIT == dto.NIT))
                return Json(new { ok = false, msg = $"Ya existe un proveedor con NIT {dto.NIT}." });

            var prov = new Proveedor
            {
                NIT = dto.NIT.Trim(),
                NombreComercial = dto.NombreComercial.Trim(),
                RazonSocial = dto.RazonSocial.Trim(),
                TipoPersona = dto.TipoPersona,
                Direccion = dto.Direccion,
                Pais = dto.Pais ?? "GT",
                Telefono = dto.Telefono,
                Email = dto.Email,
                EmailOrdenes = dto.EmailOrdenes,
                RegimenFiscal = dto.RegimenFiscal,
                EsExtranjero = dto.EsExtranjero,
                Moneda = dto.Moneda ?? "GTQ",
                DiasCredito = dto.DiasCredito,
                LimiteCredito = dto.LimiteCredito,
                PorcentajeDescuentoVolumen = dto.PctDescuentoVolumen,
                PorcentajeDescuentoProntoPago = dto.PctDescuentoProntoPago,
                DiasDescuentoProntoPago = dto.DiasDescuentoProntoPago,
                PoliticaDevoluciones = dto.PoliticaDevoluciones,
                EstadoHomologacion = dto.EsExtranjero ? "PENDIENTE" : "APROBADO",
                Activo = true,
                FechaCreacion = DateTime.Now
            };
            _db.Proveedores.Add(prov);
            await _db.SaveChangesAsync();
            return Json(new { ok = true, msg = "Proveedor creado.", id = prov.Id });
        }

        [HttpGet]
        public async Task<IActionResult> Detalle(int id)
        {
            var p = await _db.Proveedores
                .Include(x => x.Evaluaciones.OrderByDescending(e => e.Fecha).Take(10))
                .Include(x => x.Compras.OrderByDescending(c => c.FechaOrden).Take(5))
                .FirstOrDefaultAsync(x => x.Id == id);
            if (p == null) return NotFound();

            var evalPromedio = p.Evaluaciones.Any()
                ? new
                {
                    entrega = p.Evaluaciones.Average(e => (double)e.CalificacionEntrega),
                    calidad = p.Evaluaciones.Average(e => (double)e.CalificacionCalidad),
                    completitud = p.Evaluaciones.Average(e => (double)e.CalificacionCompletitud),
                    general = p.Evaluaciones.Average(e => (double)e.CalificacionGeneral)
                }
                : (object)new { entrega = 0, calidad = 0, completitud = 0, general = 0 };

            return Json(new
            {
                p.Id,
                p.NIT,
                p.NombreComercial,
                p.RazonSocial,
                p.TipoPersona,
                p.Direccion,
                p.Pais,
                p.Telefono,
                p.Email,
                p.EmailOrdenes,
                p.RegimenFiscal,
                p.EsExtranjero,
                p.Moneda,
                p.DiasCredito,
                p.LimiteCredito,
                p.PorcentajeDescuentoVolumen,
                p.PorcentajeDescuentoProntoPago,
                p.DiasDescuentoProntoPago,
                p.PoliticaDevoluciones,
                p.CalificacionPromedio,
                p.EstadoHomologacion,
                p.Activo,
                evalPromedio,
                evaluaciones = p.Evaluaciones.Select(e => new {
                    e.CalificacionEntrega,
                    e.CalificacionCalidad,
                    e.CalificacionCompletitud,
                    e.CalificacionGeneral,
                    e.Comentarios,
                    fecha = e.Fecha.ToString("dd/MM/yyyy")
                }),
                ultimasCompras = p.Compras.Select(c => new {
                    c.NumeroOrden,
                    fecha = c.FechaOrden.ToString("dd/MM/yyyy"),
                    c.Total,
                    c.Estado
                })
            });
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Editar([FromBody] ProveedorEditDto dto)
        {
            var p = await _db.Proveedores.FindAsync(dto.Id);
            if (p == null) return Json(new { ok = false, msg = "No encontrado." });
            p.NombreComercial = dto.NombreComercial.Trim();
            p.RazonSocial = dto.RazonSocial.Trim();
            p.Direccion = dto.Direccion;
            p.Telefono = dto.Telefono;
            p.Email = dto.Email;
            p.EmailOrdenes = dto.EmailOrdenes;
            p.RegimenFiscal = dto.RegimenFiscal;
            p.DiasCredito = dto.DiasCredito;
            p.LimiteCredito = dto.LimiteCredito;
            p.PorcentajeDescuentoVolumen = dto.PctDescuentoVolumen;
            p.PorcentajeDescuentoProntoPago = dto.PctDescuentoProntoPago;
            p.DiasDescuentoProntoPago = dto.DiasDescuentoProntoPago;
            p.PoliticaDevoluciones = dto.PoliticaDevoluciones;
            await _db.SaveChangesAsync();
            return Json(new { ok = true, msg = "Proveedor actualizado." });
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Evaluar([FromBody] EvaluacionProveedorDto dto)
        {
            var general = (dto.CalificacionEntrega + dto.CalificacionCalidad + dto.CalificacionCompletitud) / 3m;
            _db.EvaluacionesProveedores.Add(new EvaluacionProveedor
            {
                ProveedorId = dto.ProveedorId,
                CompraId = dto.CompraId,
                CalificacionEntrega = dto.CalificacionEntrega,
                CalificacionCalidad = dto.CalificacionCalidad,
                CalificacionCompletitud = dto.CalificacionCompletitud,
                CalificacionGeneral = general,
                Comentarios = dto.Comentarios,
                CreadoPor = User.Identity?.Name ?? "",
                Fecha = DateTime.Now
            });

            var prov = await _db.Proveedores.FindAsync(dto.ProveedorId);
            if (prov != null)
            {
                var promedio = await _db.EvaluacionesProveedores
                    .Where(e => e.ProveedorId == dto.ProveedorId)
                    .AverageAsync(e => (decimal?)e.CalificacionGeneral) ?? general;
                prov.CalificacionPromedio = Math.Round(promedio, 2);
            }

            await _db.SaveChangesAsync();
            return Json(new { ok = true, msg = "Evaluación registrada.", calificacion = general });
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Homologar([FromBody] HomologacionDto dto)
        {
            var p = await _db.Proveedores.FindAsync(dto.ProveedorId);
            if (p == null) return Json(new { ok = false, msg = "No encontrado." });
            p.EstadoHomologacion = dto.Aprobado ? "APROBADO" : "SUSPENDIDO";
            await _db.SaveChangesAsync();
            return Json(new { ok = true, msg = dto.Aprobado ? "Proveedor homologado." : "Proveedor suspendido." });
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> ToggleActivo([FromBody] IdProveedorDto dto)
        {
            var p = await _db.Proveedores.FindAsync(dto.Id);
            if (p == null) return Json(new { ok = false });
            p.Activo = !p.Activo;
            await _db.SaveChangesAsync();
            return Json(new { ok = true, activo = p.Activo });
        }
    }

    // DTOs Proveedores
    public class ProveedorDto
    {
        public string TipoPersona { get; set; } = "JURIDICA";
        public string NIT { get; set; } = "";
        public string NombreComercial { get; set; } = "";
        public string RazonSocial { get; set; } = "";
        public string? Direccion { get; set; }
        public string? Pais { get; set; }
        public string? Telefono { get; set; }
        public string? Email { get; set; }
        public string? EmailOrdenes { get; set; }
        public string RegimenFiscal { get; set; } = "GENERAL";
        public bool EsExtranjero { get; set; }
        public string? Moneda { get; set; }
        public int DiasCredito { get; set; }
        public decimal LimiteCredito { get; set; }
        public decimal PctDescuentoVolumen { get; set; }
        public decimal PctDescuentoProntoPago { get; set; }
        public int DiasDescuentoProntoPago { get; set; }
        public string? PoliticaDevoluciones { get; set; }
    }
    public class ProveedorEditDto : ProveedorDto { public int Id { get; set; } }
    public class EvaluacionProveedorDto { public int ProveedorId { get; set; } public int? CompraId { get; set; } public decimal CalificacionEntrega { get; set; } public decimal CalificacionCalidad { get; set; } public decimal CalificacionCompletitud { get; set; } public string? Comentarios { get; set; } }
    public class HomologacionDto { public int ProveedorId { get; set; } public bool Aprobado { get; set; } public string? Motivo { get; set; } }
    public class IdProveedorDto { public int Id { get; set; } }
}