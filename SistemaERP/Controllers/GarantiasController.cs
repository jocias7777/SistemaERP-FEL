using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SistemaERP.Data;
using SistemaERP.Models;

namespace SistemaERP.Controllers
{
    [Authorize]
    public class GarantiasController : Controller
    {
        private readonly ApplicationDbContext _db;
        public GarantiasController(ApplicationDbContext db) { _db = db; }

        public async Task<IActionResult> Index(string? estado, int page = 1)
        {
            ViewData["Title"] = "Garantías y Servicio";
            ViewData["Breadcrumb"] = "Comercial";

            var query = _db.OrdenesServicio
                .Include(o => o.Cliente)
                .Include(o => o.Producto)
                .Include(o => o.Garantia)
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(estado)) query = query.Where(o => o.Estado == estado);

            int total = await query.CountAsync();
            int pageSize = 20;
            var ordenes = await query.OrderByDescending(o => o.Fecha)
                .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();

            var garantias = await _db.Garantias
                .Include(g => g.Producto)
                .Include(g => g.Cliente)
                .Where(g => g.Activo)
                .Take(50).ToListAsync();

            var clientes = await _db.Clientes.Where(c => c.Activo).Take(200).ToListAsync();
            var productos = await _db.Productos.Where(p => p.Activo).Take(200).ToListAsync();

            var kpis = new
            {
                enServicio = await _db.OrdenesServicio.CountAsync(o => o.Estado != "ENTREGADO"),
                vencenSemana = await _db.Garantias
                    .CountAsync(g => g.Activo && g.FechaVencimientoGarantia.Date <= DateTime.Today.AddDays(30)),
                sinResolver = await _db.OrdenesServicio.CountAsync(o =>
                    o.FechaEntregaPrometida.Date < DateTime.Today && o.Estado != "ENTREGADO")
            };

            ViewBag.Ordenes = ordenes;
            ViewBag.Garantias = garantias;
            ViewBag.Total = total;
            ViewBag.Page = page;
            ViewBag.PageSize = pageSize;
            ViewBag.Estado = estado;
            ViewBag.Clientes = clientes;
            ViewBag.Productos = productos;
            ViewBag.Kpis = kpis;
            return View();
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> CrearOrdenServicio([FromBody] OrdenServicioDto dto)
        {
            // Verificar garantía vigente
            Garantia? garantia = null;
            bool enGarantia = false;
            if (!string.IsNullOrEmpty(dto.NumeroSerie))
            {
                garantia = await _db.Garantias
                    .FirstOrDefaultAsync(g => g.NumeroSerie == dto.NumeroSerie &&
                                             g.ClienteId == dto.ClienteId && g.Activo);
                enGarantia = garantia != null && garantia.FechaVencimientoGarantia.Date >= DateTime.Today;
            }

            var count = await _db.OrdenesServicio.CountAsync();
            var orden = new OrdenServicio
            {
                GarantiaId = garantia?.Id,
                ClienteId = dto.ClienteId,
                ProductoId = dto.ProductoId,
                TipoServicio = enGarantia ? "GARANTIA" : "REPARACION",
                SintomasReportados = dto.Sintomas,
                NumeroSerie = dto.NumeroSerie,
                Estado = "RECIBIDO",
                FechaEntregaPrometida = DateTime.Today.AddDays(dto.DiasEntrega),
                CreadoPor = User.Identity?.Name ?? "",
                Fecha = DateTime.Now
            };
            _db.OrdenesServicio.Add(orden);
            await _db.SaveChangesAsync();
            return Json(new
            {
                ok = true,
                msg = $"Orden de servicio creada. {(enGarantia ? "BAJO GARANTÍA ✓" : "Fuera de garantía — se cotizará")}",
                id = orden.Id,
                enGarantia,
                garantiaVence = garantia?.FechaVencimientoGarantia.ToString("dd/MM/yyyy")
            });
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> ActualizarEstado([FromBody] ActualizarOrdenDto dto)
        {
            var orden = await _db.OrdenesServicio.FindAsync(dto.OrdenId);
            if (orden == null) return Json(new { ok = false });
            orden.Estado = dto.NuevoEstado;
            if (!string.IsNullOrEmpty(dto.Diagnostico)) orden.DiagnosticoTecnico = dto.Diagnostico;
            if (dto.CostoRepuesto.HasValue) orden.CostoRepuesto = dto.CostoRepuesto;
            if (dto.CostoManoObra.HasValue) { orden.CostoManoObra = dto.CostoManoObra; orden.TotalServicio = (orden.CostoRepuesto ?? 0) + dto.CostoManoObra; }
            if (dto.NuevoEstado == "ENTREGADO") orden.FechaEntregaReal = DateTime.Now;
            await _db.SaveChangesAsync();
            return Json(new { ok = true, msg = $"Estado actualizado a {dto.NuevoEstado}." });
        }

        [HttpGet]
        public async Task<IActionResult> VerificarGarantia(int clienteId, string? numeroSerie, int productoId)
        {
            var garantia = await _db.Garantias
                .Include(g => g.Producto)
                .FirstOrDefaultAsync(g => g.ClienteId == clienteId &&
                                         g.ProductoId == productoId &&
                                         (numeroSerie == null || g.NumeroSerie == numeroSerie) &&
                                         g.Activo);
            if (garantia == null) return Json(new { tieneGarantia = false, msg = "Sin garantía registrada." });
            bool vigente = garantia.FechaVencimientoGarantia.Date >= DateTime.Today;
            return Json(new
            {
                tieneGarantia = true,
                vigente,
                producto = garantia.Producto?.Nombre,
                vence = garantia.FechaVencimientoGarantia.ToString("dd/MM/yyyy"),
                plazoMeses = garantia.PlazoMeses,
                condiciones = garantia.Condiciones,
                diasRestantes = vigente ? (garantia.FechaVencimientoGarantia.Date - DateTime.Today).Days : 0,
                msg = vigente ? "✓ PRODUCTO EN GARANTÍA" : "⚠ Garantía vencida"
            });
        }
    }

    public class OrdenServicioDto { public int ClienteId { get; set; } public int ProductoId { get; set; } public string Sintomas { get; set; } = ""; public string? NumeroSerie { get; set; } public int DiasEntrega { get; set; } = 7; }
    public class ActualizarOrdenDto { public int OrdenId { get; set; } public string NuevoEstado { get; set; } = ""; public string? Diagnostico { get; set; } public decimal? CostoRepuesto { get; set; } public decimal? CostoManoObra { get; set; } }
}