using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SistemaERP.Data;

namespace SistemaERP.Controllers
{
    [Authorize]
    public class LibroTributarioController : Controller
    {
        private readonly ApplicationDbContext _db;
        public LibroTributarioController(ApplicationDbContext db) { _db = db; }

        public async Task<IActionResult> Index(int mes = 0, int anio = 0)
        {
            ViewData["Title"] = "Libro Tributario GT";
            ViewData["Breadcrumb"] = "Finanzas";
            if (mes == 0) mes = DateTime.Today.Month;
            if (anio == 0) anio = DateTime.Today.Year;

            var inicio = new DateTime(anio, mes, 1);
            var fin = inicio.AddMonths(1).AddDays(-1);

            // ── Libro de ventas ──────────────────────────────
            var ventas = await _db.VentasEncabezado
                .Include(v => v.Cliente)
                .Include(v => v.Detalles)
                .Where(v => v.Fecha.Date >= inicio && v.Fecha.Date <= fin && v.Estado != "ANULADA")
                .ToListAsync();

            var totalAfecto = ventas.Sum(v => v.Detalles.Where(d => true).Sum(d => d.Total));
            var totalIVADebito = totalAfecto / 1.12m * 0.12m;
            var totalVentas = ventas.Sum(v => v.Total);

            // ── Libro de compras ─────────────────────────────
            var compras = await _db.ComprasEncabezado
                .Include(c => c.Proveedor)
                .Include(c => c.Detalles)
                .Where(c => c.FechaFacturaProveedor.HasValue &&
                            c.FechaFacturaProveedor.Value.Date >= inicio &&
                            c.FechaFacturaProveedor.Value.Date <= fin)
                .ToListAsync();

            var totalCompras = compras.Sum(c => c.Total);
            var ivaCredito = compras
                .Where(c => c.Proveedor?.RegimenFiscal == "GENERAL")
                .Sum(c => c.IVA);
            var ivaNoDeducible = compras
                .Where(c => c.Proveedor?.RegimenFiscal != "GENERAL")
                .Sum(c => c.IVA);

            // ── Retenciones del mes ──────────────────────────
            var retenciones = await _db.Retenciones
                .Where(r => r.Fecha.Date >= inicio && r.Fecha.Date <= fin)
                .ToListAsync();

            var totalRetIVA = retenciones.Where(r => r.TipoRetencion == "IVA").Sum(r => r.MontoRetencion);
            var totalRetISR = retenciones.Where(r => r.TipoRetencion == "ISR").Sum(r => r.MontoRetencion);

            // ── IVA a pagar ──────────────────────────────────
            var ivaDebitoFiscal = Math.Round(totalAfecto / 1.12m * 0.12m, 2);
            var ivaCreditoFiscal = Math.Round(ivaCredito, 2);
            var ivaAPagar = Math.Max(0, ivaDebitoFiscal - ivaCreditoFiscal - totalRetIVA);

            ViewBag.Ventas = ventas;
            ViewBag.Compras = compras;
            ViewBag.Retenciones = retenciones;
            ViewBag.Mes = mes;
            ViewBag.Anio = anio;
            ViewBag.TotalVentas = totalVentas;
            ViewBag.TotalAfecto = totalAfecto;
            ViewBag.IVADebitoFiscal = ivaDebitoFiscal;
            ViewBag.TotalCompras = totalCompras;
            ViewBag.IVACreditoFiscal = ivaCreditoFiscal;
            ViewBag.IVANoDeducible = ivaNoDeducible;
            ViewBag.TotalRetIVA = totalRetIVA;
            ViewBag.TotalRetISR = totalRetISR;
            ViewBag.IVAAPagar = ivaAPagar;
            return View();
        }

        [HttpGet]
        public async Task<IActionResult> ExportarLibroVentas(int mes, int anio)
        {
            var inicio = new DateTime(anio, mes, 1);
            var fin = inicio.AddMonths(1).AddDays(-1);

            var ventas = await _db.VentasEncabezado
                .Include(v => v.Cliente)
                .Where(v => v.Fecha.Date >= inicio && v.Fecha.Date <= fin && v.Estado != "ANULADA")
                .OrderBy(v => v.Fecha)
                .Select(v => new {
                    fecha = v.Fecha.ToString("dd/MM/yyyy"),
                    serie = v.SerieDocumento ?? "",
                    numero = v.NumeroDocumento ?? v.NumeroVenta,
                    autorizacion = v.NumeroAutorizacionSAT ?? "",
                    nit = v.Cliente != null ? v.Cliente.NIT : "CF",
                    nombre = v.Cliente != null ? v.Cliente.NombreComercial : "Consumidor Final",
                    v.Total,
                    iva = Math.Round(v.Total / 1.12m * 0.12m, 2)
                }).ToListAsync();

            var csv = "Fecha,Serie,Numero,Autorizacion SAT,NIT,Nombre,Total,IVA\n" +
                      string.Join("\n", ventas.Select(v =>
                          $"{v.fecha},{v.serie},{v.numero},{v.autorizacion},{v.nit},\"{v.nombre}\",{v.Total:N2},{v.iva:N2}"));

            return File(System.Text.Encoding.UTF8.GetBytes(csv),
                "text/csv", $"LibroVentas_{anio}_{mes:D2}.csv");
        }

        [HttpGet]
        public async Task<IActionResult> ExportarLibroCompras(int mes, int anio)
        {
            var inicio = new DateTime(anio, mes, 1);
            var fin = inicio.AddMonths(1).AddDays(-1);

            var compras = await _db.ComprasEncabezado
                .Include(c => c.Proveedor)
                .Where(c => c.FechaFacturaProveedor.HasValue &&
                            c.FechaFacturaProveedor.Value.Date >= inicio &&
                            c.FechaFacturaProveedor.Value.Date <= fin)
                .OrderBy(c => c.FechaFacturaProveedor)
                .Select(c => new {
                    fecha = c.FechaFacturaProveedor!.Value.ToString("dd/MM/yyyy"),
                    numFac = c.NumeroFacturaProveedor ?? "",
                    nit = c.Proveedor!.NIT,
                    nombre = c.Proveedor.NombreComercial,
                    regimen = c.Proveedor.RegimenFiscal,
                    c.Total,
                    c.IVA,
                    deducible = c.Proveedor.RegimenFiscal == "GENERAL"
                }).ToListAsync();

            var csv = "Fecha,No.Factura,NIT,Nombre,Regimen,Total,IVA,Deducible\n" +
                      string.Join("\n", compras.Select(c =>
                          $"{c.fecha},{c.numFac},{c.nit},\"{c.nombre}\",{c.regimen},{c.Total:N2},{c.IVA:N2},{(c.deducible ? "SI" : "NO")}"));

            return File(System.Text.Encoding.UTF8.GetBytes(csv),
                "text/csv", $"LibroCompras_{anio}_{mes:D2}.csv");
        }
    }
}