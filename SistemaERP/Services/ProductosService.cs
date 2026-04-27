using Microsoft.EntityFrameworkCore;
using SistemaERP.Data;

namespace SistemaERP.Services
{
    public class ProductosService
    {
        private readonly ApplicationDbContext _db;
        public ProductosService(ApplicationDbContext db) { _db = db; }

        public async Task<decimal> CalcularPuntoReordenAsync(int productoId)
        {
            var producto = await _db.Productos.FindAsync(productoId);
            if (producto == null) return 0;

            // Consumo promedio diario (últimos 90 días)
            var hace90 = DateTime.Today.AddDays(-90);
            var totalVendido = await _db.VentasDetalle
                .Where(d => d.ProductoId == productoId && d.Venta!.Fecha >= hace90)
                .SumAsync(d => (decimal?)d.Cantidad) ?? 0;

            var consumoDiario = totalVendido / 90;
            var puntoReorden = (consumoDiario * producto.TiempoReposicionDias) + producto.StockSeguridad;
            return Math.Round(puntoReorden, 2);
        }
    }
}