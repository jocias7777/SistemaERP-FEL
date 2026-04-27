using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SistemaERP.Data;
using SistemaERP.Models;
using SistemaERP.Services;

namespace SistemaERP.Controllers
{
    [Authorize]
    public class RequisicionesController : Controller
    {
        private readonly ApplicationDbContext _db;
        private readonly ComprasService _svc;
        public RequisicionesController(ApplicationDbContext db, ComprasService svc)
        { _db = db; _svc = svc; }

        public async Task<IActionResult> Index(string? estado, int page = 1)
        {
            ViewData["Title"] = "Requisiciones";
            ViewData["Breadcrumb"] = "Compras";

            var query = _db.Requisiciones
                .Include(r => r.Detalles).ThenInclude(d => d.Producto)
                .AsQueryable();
            if (!string.IsNullOrWhiteSpace(estado)) query = query.Where(r => r.Estado == estado);

            int total = await query.CountAsync();
            int pageSize = 20;
            var reqs = await query.OrderByDescending(r => r.Fecha)
                .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();

            var productos = await _db.Productos.Where(p => p.Activo && !p.EsServicio)
                .Include(p => p.UnidadMedida).Take(300).ToListAsync();

            var sugerencias = await _svc.GenerarSugerenciasAsync();

            ViewBag.Requisiciones = reqs;
            ViewBag.Total = total;
            ViewBag.Page = page;
            ViewBag.PageSize = pageSize;
            ViewBag.Estado = estado;
            ViewBag.Productos = productos;
            ViewBag.Sugerencias = sugerencias;
            return View();
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Crear([FromBody] CrearReqDto dto)
        {
            var numero = await _svc.GenerarNumeroRequisicionAsync();
            var req = new Requisicion
            {
                NumeroRequisicion = numero,
                SucursalId = 1,
                TipoRequisicion = "COMPRA",
                Estado = "PENDIENTE",
                Justificacion = dto.Justificacion ?? "",
                FechaRequerida = dto.FechaRequerida,
                CreadoPor = User.Identity?.Name ?? "",
                Fecha = DateTime.Now
            };
            _db.Requisiciones.Add(req);
            await _db.SaveChangesAsync();

            foreach (var item in dto.Items)
            {
                _db.RequisicionesDetalle.Add(new RequisicionDetalle
                {
                    RequisicionId = req.Id,
                    ProductoId = item.ProductoId,
                    Cantidad = item.Cantidad,
                    Observacion = item.Observacion
                });
            }
            await _db.SaveChangesAsync();
            return Json(new { ok = true, msg = "Requisición creada.", id = req.Id, numero });
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Aprobar([FromBody] AprobacionReqDto dto)
        {
            var req = await _db.Requisiciones.FindAsync(dto.Id);
            if (req == null) return Json(new { ok = false, msg = "No encontrada." });
            req.Estado = dto.Aprobado ? "APROBADA" : "RECHAZADA";
            req.AprobadoPor = User.Identity?.Name;
            req.FechaAprobacion = DateTime.Now;
            await _db.SaveChangesAsync();
            return Json(new { ok = true, msg = dto.Aprobado ? "Requisición aprobada." : "Requisición rechazada." });
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> GenerarDesdeSugerencias([FromBody] List<SugerenciaAceptadaDto> dto)
        {
            if (!dto.Any()) return Json(new { ok = false, msg = "Sin sugerencias seleccionadas." });
            var numero = await _svc.GenerarNumeroRequisicionAsync();
            var req = new Requisicion
            {
                NumeroRequisicion = numero,
                SucursalId = 1,
                TipoRequisicion = "COMPRA",
                Estado = "PENDIENTE",
                Justificacion = "Generada automáticamente por sugerencias de reposición",
                FechaRequerida = DateTime.Today.AddDays(7),
                CreadoPor = User.Identity?.Name ?? "",
                Fecha = DateTime.Now
            };
            _db.Requisiciones.Add(req);
            await _db.SaveChangesAsync();

            foreach (var s in dto)
            {
                _db.RequisicionesDetalle.Add(new RequisicionDetalle
                {
                    RequisicionId = req.Id,
                    ProductoId = s.ProductoId,
                    Cantidad = s.CantidadAceptada
                });
            }
            await _db.SaveChangesAsync();
            return Json(new { ok = true, msg = $"Requisición {numero} generada con {dto.Count} producto(s).", numero, id = req.Id });
        }

        [HttpGet]
        public async Task<IActionResult> Sugerencias()
        {
            var lista = await _svc.GenerarSugerenciasAsync();
            return Json(lista);
        }
    }

    public class CrearReqDto { public string? Justificacion { get; set; } public DateTime FechaRequerida { get; set; } public List<ItemReqDto> Items { get; set; } = new(); }
    public class ItemReqDto { public int ProductoId { get; set; } public decimal Cantidad { get; set; } public string? Observacion { get; set; } }
    public class AprobacionReqDto { public int Id { get; set; } public bool Aprobado { get; set; } }
    public class SugerenciaAceptadaDto { public int ProductoId { get; set; } public decimal CantidadAceptada { get; set; } }
}