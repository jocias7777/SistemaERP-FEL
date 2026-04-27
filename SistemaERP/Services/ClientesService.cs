using Microsoft.EntityFrameworkCore;
using SistemaERP.Data;
using SistemaERP.Models;

namespace SistemaERP.Services
{
    public class ClienteAnalisis
    {
        public int ClienteId { get; set; }
        public decimal TotalComprado { get; set; }
        public int NumeroTransacciones { get; set; }
        public decimal MontoPromedio { get; set; }
        public decimal TendenciaPorcentaje { get; set; } // + sube, - baja
        public string Tendencia { get; set; } = "ESTABLE"; // SUBIENDO, BAJANDO, ESTABLE
        public DateTime? UltimaCompra { get; set; }
        public int DiasDesdeUltimaCompra { get; set; }
        public double ProbabilidadDesercion { get; set; } // 0-100
        public string NivelRiesgo { get; set; } = "BAJO"; // BAJO, MEDIO, ALTO, CRITICO
        public List<PuntoTiempo> SerieHistorica { get; set; } = new();
    }

    public class PuntoTiempo
    {
        public string Periodo { get; set; } = "";
        public decimal Monto { get; set; }
    }

    public class ClientesService
    {
        private readonly ApplicationDbContext _db;
        public ClientesService(ApplicationDbContext db) { _db = db; }

        // ── Análisis de comportamiento ────────────────────────
        public async Task<ClienteAnalisis> AnalizarClienteAsync(int clienteId)
        {
            var hoy = DateTime.Today;
            var hace6m = hoy.AddMonths(-6);
            var hace3m = hoy.AddMonths(-3);
            var hace12m = hoy.AddMonths(-12);

            var ventas = await _db.VentasEncabezado
                .Where(v => v.ClienteId == clienteId && v.Estado != "ANULADA" && v.Fecha >= hace12m)
                .OrderBy(v => v.Fecha)
                .Select(v => new { v.Fecha, v.Total })
                .ToListAsync();

            var totalAnio = ventas.Sum(v => v.Total);
            var total3m = ventas.Where(v => v.Fecha >= hace3m).Sum(v => v.Total);
            var total3mAnt = ventas.Where(v => v.Fecha >= hace6m && v.Fecha < hace3m).Sum(v => v.Total);
            var numTrans = ventas.Count;
            var promedio = numTrans > 0 ? totalAnio / numTrans : 0;
            var ultimaCompra = ventas.OrderByDescending(v => v.Fecha).FirstOrDefault()?.Fecha;
            var diasSinComprar = ultimaCompra.HasValue ? (hoy - ultimaCompra.Value.Date).Days : 999;

            // Tendencia
            decimal tendPct = 0;
            string tendencia = "ESTABLE";
            if (total3mAnt > 0)
            {
                tendPct = Math.Round((total3m - total3mAnt) / total3mAnt * 100, 1);
                if (tendPct > 10) tendencia = "SUBIENDO";
                else if (tendPct < -10) tendencia = "BAJANDO";
            }

            // Probabilidad de deserción (modelo simple basado en días sin comprar y tendencia)
            double probDesercion = 0;
            if (diasSinComprar > 180) probDesercion = 85;
            else if (diasSinComprar > 90) probDesercion = 60;
            else if (diasSinComprar > 60) probDesercion = 35;
            else if (diasSinComprar > 30) probDesercion = 15;
            else probDesercion = 5;

            if (tendencia == "BAJANDO") probDesercion = Math.Min(100, probDesercion + 20);
            if (numTrans < 2) probDesercion = Math.Min(100, probDesercion + 15);

            string nivelRiesgo = probDesercion >= 70 ? "CRITICO"
                : probDesercion >= 40 ? "ALTO"
                : probDesercion >= 20 ? "MEDIO" : "BAJO";

            // Serie histórica mensual
            var serie = Enumerable.Range(0, 12)
                .Select(i => hoy.AddMonths(-11 + i))
                .Select(m => new PuntoTiempo
                {
                    Periodo = m.ToString("MMM yy"),
                    Monto = ventas.Where(v => v.Fecha.Year == m.Year && v.Fecha.Month == m.Month)
                                    .Sum(v => v.Total)
                }).ToList();

            return new ClienteAnalisis
            {
                ClienteId = clienteId,
                TotalComprado = totalAnio,
                NumeroTransacciones = numTrans,
                MontoPromedio = promedio,
                TendenciaPorcentaje = tendPct,
                Tendencia = tendencia,
                UltimaCompra = ultimaCompra,
                DiasDesdeUltimaCompra = diasSinComprar,
                ProbabilidadDesercion = Math.Round(probDesercion, 1),
                NivelRiesgo = nivelRiesgo,
                SerieHistorica = serie
            };
        }

        // ── Recalcular clasificación ABC ──────────────────────
        public async Task RecalcularABCAsync()
        {
            var hace12m = DateTime.Today.AddMonths(-12);
            var ventasPorCliente = await _db.VentasEncabezado
                .Where(v => v.Estado != "ANULADA" && v.Fecha >= hace12m)
                .GroupBy(v => v.ClienteId)
                .Select(g => new { ClienteId = g.Key, Total = g.Sum(v => v.Total) })
                .OrderByDescending(x => x.Total)
                .ToListAsync();

            if (!ventasPorCliente.Any()) return;

            decimal totalGlobal = ventasPorCliente.Sum(v => v.Total);
            decimal acumulado = 0;

            foreach (var vc in ventasPorCliente)
            {
                acumulado += vc.Total;
                var pct = acumulado / totalGlobal * 100;
                var abc = pct <= 80 ? "A" : pct <= 95 ? "B" : "C";

                var cliente = await _db.Clientes.FindAsync(vc.ClienteId);
                if (cliente != null)
                {
                    var abcAnterior = cliente.ClasificacionABC;
                    cliente.ClasificacionABC = abc;
                    // Registrar cambio en audit si bajó de categoría
                    if (abcAnterior == "A" && abc != "A")
                    {
                        // TODO: Notificar al jefe de ventas
                    }
                }
            }

            // Clientes sin ventas → C
            var idsConVentas = ventasPorCliente.Select(v => v.ClienteId).ToHashSet();
            await _db.Clientes.Where(c => c.Activo && !idsConVentas.Contains(c.Id))
                .ExecuteUpdateAsync(s => s.SetProperty(c => c.ClasificacionABC, "C"));

            await _db.SaveChangesAsync();
        }

        // ── Calcular puntos por compra ────────────────────────
        public async Task AcumularPuntosAsync(int clienteId, decimal montoVenta, int ventaId)
        {
            var programa = await _db.ProgramasFidelizacion
                .FirstOrDefaultAsync(p => p.ClienteId == clienteId);

            if (programa == null) return;

            // 1 punto por cada Q10 comprados
            var puntos = Math.Floor(montoVenta / 10);
            if (puntos <= 0) return;

            programa.PuntosActuales += puntos;
            programa.PuntosTotalesGanados += puntos;

            // Actualizar nivel de membresía
            programa.NivelMembresia = programa.PuntosTotalesGanados switch
            {
                >= 5000 => "PLATINO",
                >= 2000 => "ORO",
                >= 500 => "PLATA",
                _ => "BRONCE"
            };

            _db.TransaccionesPuntos.Add(new TransaccionPuntos
            {
                ProgramaId = programa.Id,
                Tipo = "GANADO",
                Puntos = puntos,
                Referencia = $"Venta #{ventaId}",
                Fecha = DateTime.Now
            });

            await _db.SaveChangesAsync();
        }

        // ── Redimir puntos ────────────────────────────────────
        public async Task<(bool ok, string msg, decimal descuento)> RedimirPuntosAsync(int clienteId, decimal puntosARedimir)
        {
            var programa = await _db.ProgramasFidelizacion
                .FirstOrDefaultAsync(p => p.ClienteId == clienteId);

            if (programa == null)
                return (false, "El cliente no está inscrito en el programa.", 0);

            if (puntosARedimir > programa.PuntosActuales)
                return (false, $"Puntos insuficientes. Disponibles: {programa.PuntosActuales}", 0);

            // 1 punto = Q 0.10 de descuento
            var descuento = puntosARedimir * 0.10m;
            programa.PuntosActuales -= puntosARedimir;
            programa.PuntosTotalesRedimidos += puntosARedimir;

            _db.TransaccionesPuntos.Add(new TransaccionPuntos
            {
                ProgramaId = programa.Id,
                Tipo = "REDIMIDO",
                Puntos = -puntosARedimir,
                Referencia = "Redención en venta",
                Fecha = DateTime.Now
            });

            await _db.SaveChangesAsync();
            return (true, $"Q {descuento:N2} de descuento aplicado.", descuento);
        }
    }
}