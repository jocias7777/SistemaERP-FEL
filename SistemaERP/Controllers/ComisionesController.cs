using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SistemaERP.Data;
using SistemaERP.Models;

namespace SistemaERP.Controllers
{
    [Authorize]
    public class ComisionesController : Controller
    {
        private readonly ApplicationDbContext _db;
        public ComisionesController(ApplicationDbContext db) { _db = db; }

        public async Task<IActionResult> Index()
        {
            ViewData["Title"] = "Comisiones de Ventas";
            ViewData["Breadcrumb"] = "Comercial";

            var comisiones = await _db.Comisiones.Include(c => c.Liquidaciones.OrderByDescending(l => l.Fecha).Take(3)).ToListAsync();
            var liquidaciones = await _db.LiquidacionesComision
                .OrderByDescending(l => l.Fecha).Take(30).ToListAsync();
            var vendedores = await _db.Users.Where(u => u.Activo).ToListAsync();

            ViewBag.Comisiones = comisiones;
            ViewBag.Liquidaciones = liquidaciones;
            ViewBag.Vendedores = vendedores;
            return View();
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> CrearEsquema([FromBody] EsquemaComisionDto dto)
        {
            _db.Comisiones.Add(new Comision
            {
                VendedorId = dto.VendedorId,
                EsquemaComision = dto.Esquema,
                PorcentajeBase = dto.PorcentajeBase,
                MetaMensual = dto.MetaMensual,
                IncluirCobros = dto.IncluirCobros,
                DeducirDevoluciones = dto.DeducirDevoluciones,
                DeducirCarteraVencida = dto.DeducirCarteraVencida,
                Activo = true
            });
            await _db.SaveChangesAsync();
            return Json(new { ok = true, msg = "Esquema de comisión creado." });
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> GenerarLiquidacion([FromBody] GenerarLiquidacionDto dto)
        {
            var comision = await _db.Comisiones.FirstOrDefaultAsync(c => c.VendedorId == dto.VendedorId && c.Activo);
            if (comision == null) return Json(new { ok = false, msg = "Sin esquema de comisión activo." });

            var inicio = new DateTime(dto.Anio, dto.Mes, 1);
            var fin = inicio.AddMonths(1).AddDays(-1);

            var ventas = await _db.VentasEncabezado
                .Where(v => v.VendedorId == dto.VendedorId &&
                            v.Fecha.Date >= inicio && v.Fecha.Date <= fin &&
                            v.Estado != "ANULADA")
                .ToListAsync();

            decimal totalVentas = ventas.Sum(v => v.Total);

            // Cobros del período
            decimal totalCobrado = 0;
            if (comision.IncluirCobros)
            {
                var ventaIds = ventas.Select(v => v.Id).ToList();
                totalCobrado = await _db.AbonosCuentas
                    .Where(a => a.Cuenta!.Venta != null && ventaIds.Contains(a.Cuenta.VentaId) &&
                                a.Fecha.Date >= inicio && a.Fecha.Date <= fin)
                    .SumAsync(a => (decimal?)a.Monto) ?? 0;
            }

            // Calcular comisión bruta
            decimal comisionBruta = comision.EsquemaComision switch
            {
                "PORCENTAJE_VENTA" => totalVentas * (comision.PorcentajeBase / 100),
                "PORCENTAJE_MARGEN" => totalVentas * (comision.PorcentajeBase / 100), // simplificado
                "CUMPLIMIENTO_META" => CalcularPorMeta(totalVentas, comision),
                _ => totalVentas * (comision.PorcentajeBase / 100)
            };

            // Deducciones
            decimal dedDevoluciones = 0;
            if (comision.DeducirDevoluciones)
            {
                var devolucionesTotal = await _db.Devoluciones
                    .Where(d => d.TipoDevolucion == "CLIENTE" &&
                                d.Fecha.Date >= inicio && d.Fecha.Date <= fin &&
                                d.Estado == "PROCESADA")
                    .SelectMany(d => d.Detalles)
                    .SumAsync(d => (decimal?)(d.Cantidad * d.PrecioUnitario)) ?? 0;
                dedDevoluciones = devolucionesTotal * (comision.PorcentajeBase / 100);
            }

            decimal comisionNeta = Math.Max(0, comisionBruta - dedDevoluciones);

            var liquidacion = new LiquidacionComision
            {
                ComisionId = comision.Id,
                VendedorId = dto.VendedorId,
                Mes = dto.Mes,
                Anio = dto.Anio,
                TotalVentas = totalVentas,
                TotalCobrado = totalCobrado,
                MontoComisionBruta = comisionBruta,
                DeduccionDevoluciones = dedDevoluciones,
                DeduccionCartera = 0,
                MontoComisionNeta = comisionNeta,
                Estado = "BORRADOR",
                Fecha = DateTime.Now
            };
            _db.LiquidacionesComision.Add(liquidacion);
            await _db.SaveChangesAsync();
            return Json(new
            {
                ok = true,
                msg = "Liquidación generada.",
                id = liquidacion.Id,
                totalVentas,
                comisionBruta,
                dedDevoluciones,
                comisionNeta
            });
        }

        private static decimal CalcularPorMeta(decimal totalVentas, Comision comision)
        {
            if (!comision.MetaMensual.HasValue || comision.MetaMensual == 0) return 0;
            var pct = totalVentas / comision.MetaMensual.Value * 100;
            return pct switch
            {
                >= 120 => totalVentas * ((comision.PorcentajeBase + 2) / 100),
                >= 100 => totalVentas * (comision.PorcentajeBase / 100),
                >= 80 => totalVentas * ((comision.PorcentajeBase - 1) / 100),
                _ => 0
            };
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> AprobarLiquidacion([FromBody] IdDtoComision dto)
        {
            var liq = await _db.LiquidacionesComision.FindAsync(dto.Id);
            if (liq == null) return Json(new { ok = false });
            liq.Estado = "APROBADA";
            liq.AprobadoPor = User.Identity?.Name;
            await _db.SaveChangesAsync();
            return Json(new { ok = true, msg = "Liquidación aprobada. Lista para nómina." });
        }

        [HttpGet]
        public async Task<IActionResult> PreLiquidacion(int vendedorId)
        {
            var hoy = DateTime.Today;
            var inicio = new DateTime(hoy.Year, hoy.Month, 1);
            var comision = await _db.Comisiones.FirstOrDefaultAsync(c => c.VendedorId == vendedorId && c.Activo);
            if (comision == null) return Json(new { ok = false, msg = "Sin esquema activo." });

            var totalVentas = await _db.VentasEncabezado
                .Where(v => v.VendedorId == vendedorId && v.Fecha.Date >= inicio && v.Estado != "ANULADA")
                .SumAsync(v => (decimal?)v.Total) ?? 0;

            var comisionActual = totalVentas * (comision.PorcentajeBase / 100);
            var diasTranscurridos = hoy.Day;
            var proyeccion = comision.MetaMensual.HasValue
                ? (totalVentas / diasTranscurridos) * DateTime.DaysInMonth(hoy.Year, hoy.Month)
                : (decimal?)null;

            return Json(new
            {
                totalVentas,
                comisionActual,
                proyeccion,
                pctMeta = comision.MetaMensual.HasValue && comision.MetaMensual > 0
                    ? Math.Round(totalVentas / comision.MetaMensual.Value * 100, 1)
                    : (decimal?)null,
                meta = comision.MetaMensual,
                esquema = comision.EsquemaComision
            });
        }
    }

    public class EsquemaComisionDto { public int VendedorId { get; set; } public string Esquema { get; set; } = "PORCENTAJE_VENTA"; public decimal PorcentajeBase { get; set; } public decimal? MetaMensual { get; set; } public bool IncluirCobros { get; set; } public bool DeducirDevoluciones { get; set; } public bool DeducirCarteraVencida { get; set; } }
    public class GenerarLiquidacionDto { public int VendedorId { get; set; } public int Mes { get; set; } public int Anio { get; set; } }
    public class IdDtoComision { public int Id { get; set; } }
}