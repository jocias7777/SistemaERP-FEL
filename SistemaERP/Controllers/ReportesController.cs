using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SistemaERP.Data;

namespace SistemaERP.Controllers
{
    [Authorize]
    public class ReportesController : Controller
    {
        private readonly ApplicationDbContext _db;
        public ReportesController(ApplicationDbContext db) { _db = db; }

        // ── ESTADO DE RESULTADOS ──────────────────────────────
        public async Task<IActionResult> Financiero(int mes = 0, int anio = 0)
        {
            ViewData["Title"] = "Reportes Financieros";
            ViewData["Breadcrumb"] = "Reportes";
            if (mes == 0) mes = DateTime.Today.Month;
            if (anio == 0) anio = DateTime.Today.Year;

            var inicio = new DateTime(anio, mes, 1);
            var fin = inicio.AddMonths(1).AddDays(-1);

            // Ingresos
            var totalVentas = await _db.VentasEncabezado
                .Where(v => v.Fecha.Date >= inicio && v.Fecha.Date <= fin && v.Estado != "ANULADA")
                .SumAsync(v => (decimal?)v.Total) ?? 0;

            // Costo de ventas (suma de costo promedio * cantidad vendida)
            var costoVentas = await _db.VentasDetalle
                .Where(d => d.Venta!.Fecha.Date >= inicio && d.Venta.Fecha.Date <= fin && d.Venta.Estado != "ANULADA")
                .Join(_db.StockBodega, d => d.ProductoId, s => s.ProductoId, (d, s) => new { d.Cantidad, s.CostoPromedio })
                .SumAsync(x => (decimal?)(x.Cantidad * x.CostoPromedio)) ?? 0;

            var margenBruto = totalVentas - costoVentas;
            var pctMargen = totalVentas > 0 ? Math.Round(margenBruto / totalVentas * 100, 1) : 0;

            // Compras del período
            var totalCompras = await _db.ComprasEncabezado
                .Where(c => c.FechaOrden.Date >= inicio && c.FechaOrden.Date <= fin && c.Estado != "ANULADA")
                .SumAsync(c => (decimal?)c.Total) ?? 0;

            // Análisis por categoría
            var porCategoria = await _db.VentasDetalle
                .Where(d => d.Venta!.Fecha.Date >= inicio && d.Venta.Fecha.Date <= fin && d.Venta.Estado != "ANULADA")
                .Include(d => d.Producto).ThenInclude(p => p!.Categoria)
                .GroupBy(d => new { d.Producto!.CategoriaId, nombre = d.Producto.Categoria!.Nombre })
                .Select(g => new {
                    Categoria = g.Key.nombre,
                    Total = g.Sum(d => d.Total),
                    Unidades = g.Sum(d => d.Cantidad)
                })
                .OrderByDescending(x => x.Total)
                .Take(10)
                .ToListAsync();

            // Análisis por vendedor
            var porVendedor = await _db.VentasEncabezado
                .Where(v => v.Fecha.Date >= inicio && v.Fecha.Date <= fin && v.Estado != "ANULADA" && v.VendedorId.HasValue)
                .GroupBy(v => v.VendedorId)
                .Select(g => new { VendedorId = g.Key, Total = g.Sum(v => v.Total), CantVentas = g.Count() })
                .ToListAsync();

            // Stock valorizado
            var stockValorizado = await _db.StockBodega
                .SumAsync(s => (decimal?)(s.Cantidad * s.CostoPromedio)) ?? 0;

            // Punto de equilibrio simplificado
            var ventasDia = totalVentas / DateTime.DaysInMonth(anio, mes);
            var diasEquilibrio = costoVentas > 0 && totalVentas > 0 ? Math.Round(costoVentas / ventasDia, 0) : 0;

            ViewBag.TotalVentas = totalVentas;
            ViewBag.CostoVentas = costoVentas;
            ViewBag.MargenBruto = margenBruto;
            ViewBag.PctMargen = pctMargen;
            ViewBag.TotalCompras = totalCompras;
            ViewBag.StockValorizado = stockValorizado;
            ViewBag.PorCategoria = porCategoria;
            ViewBag.PorVendedor = porVendedor;
            ViewBag.DiasEquilibrio = diasEquilibrio;
            ViewBag.Mes = mes;
            ViewBag.Anio = anio;
            return View();
        }

        // ── VENTAS ────────────────────────────────────────────
        public async Task<IActionResult> Ventas(DateTime? desde, DateTime? hasta)
        {
            ViewData["Title"] = "Reporte de Ventas";
            ViewData["Breadcrumb"] = "Reportes";
            desde ??= new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
            hasta ??= DateTime.Today;

            var ventas = await _db.VentasEncabezado
                .Include(v => v.Cliente)
                .Where(v => v.Fecha.Date >= desde.Value.Date && v.Fecha.Date <= hasta.Value.Date && v.Estado != "ANULADA")
                .OrderByDescending(v => v.Fecha)
                .Take(200)
                .ToListAsync();

            ViewBag.Ventas = ventas;
            ViewBag.Desde = desde.Value.ToString("yyyy-MM-dd");
            ViewBag.Hasta = hasta.Value.ToString("yyyy-MM-dd");
            ViewBag.Total = ventas.Sum(v => v.Total);
            ViewBag.Cant = ventas.Count;
            return View();
        }

        // ── INVENTARIO ────────────────────────────────────────
        public async Task<IActionResult> Inventario()
        {
            ViewData["Title"] = "Reporte de Inventario";
            ViewData["Breadcrumb"] = "Reportes";

            var stock = await _db.StockBodega
                .Include(s => s.Producto).ThenInclude(p => p!.Categoria)
                .Include(s => s.Producto).ThenInclude(p => p!.UnidadMedida)
                .Include(s => s.Bodega)
                .Where(s => s.Cantidad != 0)
                .OrderBy(s => s.Producto!.Nombre)
                .ToListAsync();

            var resumen = stock.GroupBy(s => s.Producto!.CategoriaId).Select(g => new {
                categoria = g.First().Producto?.Categoria?.Nombre,
                productos = g.Count(),
                valorCosto = g.Sum(s => s.Cantidad * s.CostoPromedio),
                bajominimo = g.Count(s => s.Cantidad <= s.Producto!.StockMinimo)
            }).ToList();

            ViewBag.Stock = stock;
            ViewBag.Resumen = resumen;
            ViewBag.Total = stock.Sum(s => s.Cantidad * s.CostoPromedio);
            return View();
        }
    }
}