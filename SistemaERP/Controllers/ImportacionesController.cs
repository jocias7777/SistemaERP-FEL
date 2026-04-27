using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SistemaERP.Data;
using SistemaERP.Models;
using SistemaERP.Services;

namespace SistemaERP.Controllers
{
    [Authorize]
    public class ImportacionesController : Controller
    {
        private readonly ApplicationDbContext _db;
        private readonly ComprasService _svc;
        public ImportacionesController(ApplicationDbContext db, ComprasService svc)
        { _db = db; _svc = svc; }

        public async Task<IActionResult> Index(string? estado, int page = 1)
        {
            ViewData["Title"] = "Expedientes de Importación";
            ViewData["Breadcrumb"] = "Compras";

            var query = _db.ExpedientesImportacion
                .Include(e => e.Proveedor)
                .AsQueryable();
            if (!string.IsNullOrWhiteSpace(estado)) query = query.Where(e => e.Estado == estado);

            int total = await query.CountAsync();
            int pageSize = 15;
            var exps = await query.OrderByDescending(e => e.Fecha)
                .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();

            var proveedores = await _db.Proveedores.Where(p => p.Activo && p.EsExtranjero).ToListAsync();
            var ordenes = await _db.ComprasEncabezado
                .Where(c => c.TipoCompra == "IMPORTACION" && c.ImportacionId == null)
                .Include(c => c.Proveedor).Take(50).ToListAsync();

            ViewBag.Expedientes = exps;
            ViewBag.Total = total;
            ViewBag.Page = page;
            ViewBag.PageSize = pageSize;
            ViewBag.Estado = estado;
            ViewBag.Proveedores = proveedores;
            ViewBag.Ordenes = ordenes;
            return View();
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Crear([FromBody] CrearExpedienteDto dto)
        {
            var numero = await _svc.GenerarNumeroExpedienteAsync();
            var exp = new ExpedienteImportacion
            {
                NumeroExpediente = numero,
                NumeroDUA = dto.NumeroDUA,
                NumeroPoliza = dto.NumeroPoliza,
                ProveedorId = dto.ProveedorId,
                Estado = "EN_TRANSITO",
                PaisOrigen = dto.PaisOrigen,
                FechaEmbarque = dto.FechaEmbarque,
                FechaArriboEstimado = dto.FechaArriboEstimado,
                FleteInternacional = dto.FleteInternacional,
                Seguro = dto.Seguro,
                AlmacenajePortuario = dto.AlmacenajePortuario,
                AgenciaAduanal = dto.AgenciaAduanal,
                ImpuestosImportacion = dto.ImpuestosImportacion,
                FleteInterno = dto.FleteInterno,
                OtrosGastos = dto.OtrosGastos,
                MetodoDistribucion = dto.MetodoDistribucion,
                Observaciones = dto.Observaciones,
                Fecha = DateTime.Now
            };

            exp.TotalGastos = exp.FleteInternacional + exp.Seguro + exp.AlmacenajePortuario +
                              exp.AgenciaAduanal + exp.ImpuestosImportacion + exp.FleteInterno + exp.OtrosGastos;

            _db.ExpedientesImportacion.Add(exp);
            await _db.SaveChangesAsync();

            // Asociar órdenes de compra
            if (dto.OrdenesIds?.Any() == true)
            {
                await _db.ComprasEncabezado
                    .Where(c => dto.OrdenesIds.Contains(c.Id))
                    .ExecuteUpdateAsync(s => s.SetProperty(c => c.ImportacionId, exp.Id));
            }

            return Json(new { ok = true, msg = "Expediente creado.", id = exp.Id, numero });
        }

        [HttpPut("{id}/estado"), ValidateAntiForgeryToken]
        public async Task<IActionResult> CambiarEstado(int id, [FromBody] CambioEstadoDto dto)
        {
            var exp = await _db.ExpedientesImportacion.FindAsync(id);
            if (exp == null) return Json(new { ok = false, msg = "No encontrado." });
            exp.Estado = dto.Estado;
            if (dto.Estado == "LIBERADO") exp.FechaLiberacion = DateTime.Now;
            await _db.SaveChangesAsync();
            return Json(new { ok = true, msg = $"Estado actualizado a {dto.Estado}." });
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> DistribuirGastos([FromBody] DistribucionDto dto)
        {
            await _svc.DistribuirGastosImportacionAsync(dto.ExpedienteId, dto.Metodo);
            return Json(new { ok = true, msg = "Gastos distribuidos correctamente." });
        }

        [HttpGet]
        public async Task<IActionResult> Detalle(int id)
        {
            var exp = await _db.ExpedientesImportacion
                .Include(e => e.Proveedor)
                .Include(e => e.Compras).ThenInclude(c => c.Detalles).ThenInclude(d => d.Producto)
                .FirstOrDefaultAsync(e => e.Id == id);
            if (exp == null) return NotFound();

            return Json(new
            {
                exp.Id,
                exp.NumeroExpediente,
                exp.NumeroDUA,
                exp.NumeroPoliza,
                exp.Estado,
                exp.PaisOrigen,
                exp.MetodoDistribucion,
                exp.FleteInternacional,
                exp.Seguro,
                exp.AlmacenajePortuario,
                exp.AgenciaAduanal,
                exp.ImpuestosImportacion,
                exp.FleteInterno,
                exp.OtrosGastos,
                exp.TotalGastos,
                exp.Observaciones,
                fechaEmbarque = exp.FechaEmbarque.ToString("dd/MM/yyyy"),
                fechaArribo = exp.FechaArriboEstimado?.ToString("dd/MM/yyyy"),
                fechaLib = exp.FechaLiberacion?.ToString("dd/MM/yyyy"),
                proveedor = exp.Proveedor?.NombreComercial,
                ordenes = exp.Compras.Select(c => new {
                    c.NumeroOrden,
                    c.Total,
                    c.Estado,
                    items = c.Detalles.Select(d => new {
                        nombre = d.Producto?.Nombre,
                        d.Cantidad,
                        d.PrecioUnitario,
                        d.CostoImportacion,
                        d.CostoTotal
                    })
                })
            });
        }
    }

    public class CrearExpedienteDto
    {
        public int ProveedorId { get; set; }
        public string? NumeroDUA { get; set; }
        public string? NumeroPoliza { get; set; }
        public string PaisOrigen { get; set; } = "";
        public DateTime FechaEmbarque { get; set; }
        public DateTime? FechaArriboEstimado { get; set; }
        public decimal FleteInternacional { get; set; }
        public decimal Seguro { get; set; }
        public decimal AlmacenajePortuario { get; set; }
        public decimal AgenciaAduanal { get; set; }
        public decimal ImpuestosImportacion { get; set; }
        public decimal FleteInterno { get; set; }
        public decimal OtrosGastos { get; set; }
        public string MetodoDistribucion { get; set; } = "VALOR";
        public string? Observaciones { get; set; }
        public List<int>? OrdenesIds { get; set; }
    }
    public class CambioEstadoDto { public string Estado { get; set; } = ""; }
    public class DistribucionDto { public int ExpedienteId { get; set; } public string Metodo { get; set; } = "VALOR"; }
}