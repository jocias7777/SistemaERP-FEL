using Microsoft.EntityFrameworkCore;
using SistemaERP.Data;
using SistemaERP.Models;

namespace SistemaERP.Services
{
    public class SugerenciaCompra
    {
        public int ProductoId { get; set; }
        public string Codigo { get; set; } = "";
        public string Nombre { get; set; } = "";
        public string UnidadMedida { get; set; } = "";
        public decimal StockActual { get; set; }
        public decimal StockMinimo { get; set; }
        public decimal StockSeguridad { get; set; }
        public decimal PuntoReorden { get; set; }
        public decimal ConsumoDiarioPromedio { get; set; }
        public int TiempoReposicionDias { get; set; }
        public decimal CantidadSugerida { get; set; }
        public int? ProveedorPrincipalId { get; set; }
        public string? ProveedorPrincipal { get; set; }
        public decimal? PrecioUltimaCompra { get; set; }
        public decimal? CostoEstimado { get; set; }
        public string Prioridad { get; set; } = "NORMAL"; // URGENTE, ALTA, NORMAL
    }

    public class ComprasService
    {
        private readonly ApplicationDbContext _db;
        public ComprasService(ApplicationDbContext db) { _db = db; }

        // ── Sugerencias automáticas de compra ────────────────
        public async Task<List<SugerenciaCompra>> GenerarSugerenciasAsync()
        {
            var hace90 = DateTime.Today.AddDays(-90);
            var sugerencias = new List<SugerenciaCompra>();

            var productos = await _db.Productos
                .Include(p => p.UnidadMedida)
                .Include(p => p.Stocks)
                .Include(p => p.Proveedores).ThenInclude(pp => pp.Proveedor)
                .Where(p => p.Activo && !p.EsServicio)
                .ToListAsync();

            foreach (var prod in productos)
            {
                var stockActual = prod.Stocks.Sum(s => s.Cantidad);
                if (stockActual > prod.PuntoReorden) continue; // No necesita reposición

                // Consumo promedio diario (últimos 90 días)
                var totalVendido = await _db.VentasDetalle
                    .Where(d => d.ProductoId == prod.Id && d.Venta!.Fecha >= hace90 && d.Venta.Estado != "ANULADA")
                    .SumAsync(d => (decimal?)d.Cantidad) ?? 0;

                var consumoDiario = totalVendido / 90;
                var cantidadSugerida = Math.Max(
                    (consumoDiario * prod.TiempoReposicionDias) + prod.StockSeguridad - stockActual,
                    prod.StockMinimo - stockActual
                );
                cantidadSugerida = Math.Ceiling(Math.Max(cantidadSugerida, 1));

                var provPrincipal = prod.Proveedores.OrderBy(pp => pp.Prioridad).FirstOrDefault();

                sugerencias.Add(new SugerenciaCompra
                {
                    ProductoId = prod.Id,
                    Codigo = prod.Codigo,
                    Nombre = prod.Nombre,
                    UnidadMedida = prod.UnidadMedida?.Abreviatura ?? "UNI",
                    StockActual = stockActual,
                    StockMinimo = prod.StockMinimo,
                    StockSeguridad = prod.StockSeguridad,
                    PuntoReorden = prod.PuntoReorden,
                    ConsumoDiarioPromedio = Math.Round(consumoDiario, 3),
                    TiempoReposicionDias = prod.TiempoReposicionDias,
                    CantidadSugerida = cantidadSugerida,
                    ProveedorPrincipalId = provPrincipal?.ProveedorId,
                    ProveedorPrincipal = provPrincipal?.Proveedor?.NombreComercial,
                    PrecioUltimaCompra = provPrincipal?.PrecioUltimaCompra,
                    CostoEstimado = provPrincipal != null ? cantidadSugerida * provPrincipal.PrecioUltimaCompra : null,
                    Prioridad = stockActual <= 0 ? "URGENTE" : stockActual <= prod.StockMinimo / 2 ? "ALTA" : "NORMAL"
                });
            }

            return sugerencias.OrderByDescending(s => s.Prioridad == "URGENTE")
                              .ThenByDescending(s => s.Prioridad == "ALTA")
                              .ToList();
        }

        // ── Comparativo de cotizaciones ───────────────────────
        public async Task<object> ComparativoCotizacionesAsync(int solicitudId)
        {
            var cotizaciones = await _db.CotizacionesProveedores
                .Include(c => c.Proveedor)
                .Include(c => c.Detalles).ThenInclude(d => d.Producto)
                .Where(c => c.SolicitudId == solicitudId)
                .ToListAsync();

            var comparativo = cotizaciones.Select(c => new
            {
                c.Id,
                c.ProveedorId,
                proveedor = c.Proveedor?.NombreComercial,
                c.MontoTotal,
                c.DiasEntrega,
                c.CondicionesPago,
                calificacionHistorica = _db.EvaluacionesProveedores
                    .Where(e => e.ProveedorId == c.ProveedorId)
                    .Average(e => (double?)e.CalificacionGeneral) ?? 0,
                c.Detalles,
                score = CalcularScore(c)
            }).OrderByDescending(x => x.score).ToList();

            return new { cotizaciones = comparativo, sugerido = comparativo.FirstOrDefault()?.Id };
        }

        private double CalcularScore(CotizacionProveedor c)
        {
            // Score simple: precio 50%, tiempo entrega 30%, condiciones 20%
            double scorePrecio = c.MontoTotal > 0 ? 1.0 / (double)c.MontoTotal * 1000 : 0;
            double scoreEntrega = c.DiasEntrega > 0 ? 1.0 / c.DiasEntrega * 10 : 0;
            return (scorePrecio * 50) + (scoreEntrega * 30);
        }

        // ── Generar número correlativo ─────────────────────────
        public async Task<string> GenerarNumeroOrdenAsync()
        {
            var count = await _db.ComprasEncabezado.CountAsync();
            return $"OC-{DateTime.Now:yyyyMM}-{(count + 1):D5}";
        }

        public async Task<string> GenerarNumeroRequisicionAsync()
        {
            var count = await _db.Requisiciones.CountAsync();
            return $"REQ-{DateTime.Now:yyyyMM}-{(count + 1):D5}";
        }

        public async Task<string> GenerarNumeroExpedienteAsync()
        {
            var count = await _db.ExpedientesImportacion.CountAsync();
            return $"IMP-{DateTime.Now:yyyy}-{(count + 1):D4}";
        }

        // ── Distribuir gastos de importación ──────────────────
        public async Task DistribuirGastosImportacionAsync(int expedienteId, string metodo)
        {
            var expediente = await _db.ExpedientesImportacion
                .Include(e => e.Compras).ThenInclude(c => c.Detalles).ThenInclude(d => d.Producto)
                .FirstOrDefaultAsync(e => e.Id == expedienteId);

            if (expediente == null) return;

            var totalGastos = expediente.TotalGastos;
            var detallesConProductos = expediente.Compras
                .SelectMany(c => c.Detalles)
                .Where(d => d.Producto != null)
                .ToList();

            if (!detallesConProductos.Any()) return;

            decimal divisor = metodo switch
            {
                "VALOR" => detallesConProductos.Sum(d => d.Cantidad * d.PrecioUnitario),
                "PESO" => detallesConProductos.Sum(d => d.Cantidad * (d.Producto?.PesoKg ?? 1)),
                "VOLUMEN" => detallesConProductos.Sum(d => d.Cantidad * (d.Producto?.LargoCm * d.Producto?.AnchoCm * d.Producto?.AltoCm ?? 1)),
                _ => detallesConProductos.Count
            };

            if (divisor == 0) return;

            foreach (var det in detallesConProductos)
            {
                decimal baseItem = metodo switch
                {
                    "VALOR" => det.Cantidad * det.PrecioUnitario,
                    "PESO" => det.Cantidad * (det.Producto?.PesoKg ?? 1),
                    "VOLUMEN" => det.Cantidad * (det.Producto?.LargoCm * det.Producto?.AnchoCm * det.Producto?.AltoCm ?? 1),
                    _ => 1
                };

                det.CostoImportacion = Math.Round(totalGastos * (baseItem / divisor), 4);
                det.CostoTotal = (det.Cantidad * det.PrecioUnitario) + det.CostoImportacion;
            }
            await _db.SaveChangesAsync();
        }
    }
}