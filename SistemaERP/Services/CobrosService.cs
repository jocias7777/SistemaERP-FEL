using Microsoft.EntityFrameworkCore;
using SistemaERP.Data;
using SistemaERP.Models;

namespace SistemaERP.Services
{
    public class AntiguedadSaldo
    {
        public int ClienteId { get; set; }
        public string Cliente { get; set; } = "";
        public string? Vendedor { get; set; }
        public string? Cobrador { get; set; }
        public decimal Corriente { get; set; }
        public decimal Dias1a30 { get; set; }
        public decimal Dias31a60 { get; set; }
        public decimal Dias61a90 { get; set; }
        public decimal MasDe90 { get; set; }
        public decimal Total { get; set; }
    }

    public class CobrosService
    {
        private readonly ApplicationDbContext _db;
        public CobrosService(ApplicationDbContext db) { _db = db; }

        // ── Antigüedad de saldos ─────────────────────────────
        public async Task<List<AntiguedadSaldo>> ObtenerAntiguedadAsync()
        {
            var hoy = DateTime.Today;
            var cxc = await _db.CuentasPorCobrar
                .Include(c => c.Cliente)
                .Where(c => c.SaldoPendiente > 0 && c.Estado != "PAGADA" && c.Estado != "CASTIGADA")
                .ToListAsync();

            return cxc.GroupBy(c => c.ClienteId).Select(g =>
            {
                var cliente = g.First().Cliente;
                var corr = g.Where(c => c.FechaVencimiento >= hoy).Sum(c => c.SaldoPendiente);
                var d1a30 = g.Where(c => c.FechaVencimiento < hoy && (hoy - c.FechaVencimiento).Days <= 30).Sum(c => c.SaldoPendiente);
                var d31a60 = g.Where(c => (hoy - c.FechaVencimiento).Days is > 30 and <= 60).Sum(c => c.SaldoPendiente);
                var d61a90 = g.Where(c => (hoy - c.FechaVencimiento).Days is > 60 and <= 90).Sum(c => c.SaldoPendiente);
                var mas90 = g.Where(c => (hoy - c.FechaVencimiento).Days > 90).Sum(c => c.SaldoPendiente);
                return new AntiguedadSaldo
                {
                    ClienteId = g.Key,
                    Cliente = cliente?.NombreComercial ?? "",
                    Corriente = corr,
                    Dias1a30 = d1a30,
                    Dias31a60 = d31a60,
                    Dias61a90 = d61a90,
                    MasDe90 = mas90,
                    Total = corr + d1a30 + d31a60 + d61a90 + mas90
                };
            }).OrderByDescending(x => x.Total).ToList();
        }

        // ── Carta de cobro según mora ─────────────────────────
        public string GenerarCartaCobro(Cliente cliente, decimal saldo, int diasMora)
        {
            string nivel = diasMora switch
            {
                <= 5 => "RECORDATORIO",
                <= 15 => "FORMAL",
                <= 30 => "SUSPENSION",
                _ => "LEGAL"
            };

            return nivel switch
            {
                "RECORDATORIO" => $"Estimado(a) {cliente.NombreComercial},\n\nLe recordamos amablemente que tiene un saldo pendiente de Q {saldo:N2} con vencimiento hace {diasMora} día(s). Si ya realizó el pago, por favor ignore este mensaje.\n\nGracias por su preferencia.",
                "FORMAL" => $"Estimado(a) {cliente.NombreComercial},\n\nSu cuenta presenta un saldo vencido de Q {saldo:N2} con {diasMora} días de mora. Le solicitamos regularizar su situación a la brevedad para evitar cargos adicionales.\n\nContacte a nuestro departamento de cobros.",
                "SUSPENSION" => $"Estimado(a) {cliente.NombreComercial},\n\nLamentamos informarle que debido a su saldo vencido de Q {saldo:N2} con {diasMora} días de mora, su línea de crédito ha sido SUSPENDIDA temporalmente.\n\nPara reactivarla, regularice su cuenta inmediatamente.",
                _ => $"Estimado(a) {cliente.NombreComercial},\n\nSu cuenta presenta un saldo vencido de Q {saldo:N2} con {diasMora} días de mora. La presente es una NOTIFICACIÓN FORMAL DE COBRO LEGAL.\n\nEn caso de no recibir pago en 5 días hábiles, el caso será trasladado a nuestro departamento jurídico.\n\nSin otro particular,\nDepartamento Jurídico"
            };
        }

        // ── Retención por pequeño contribuyente ───────────────
        public async Task<(decimal montoRetencion, bool aplica)> CalcularRetencionProveedorAsync(int proveedorId, decimal montoFactura)
        {
            var prov = await _db.Proveedores.FindAsync(proveedorId);
            if (prov == null || prov.RegimenFiscal != "PEQUEÑO") return (0, false);
            return (Math.Round(montoFactura * 0.05m, 2), true);
        }

        // ── Descuento pronto pago ─────────────────────────────
        public async Task<(bool conviene, decimal ahorro, decimal costoFinanciero)> EvaluarProntoPagoAsync(
            int cuentaId, decimal tasaAnualCosto = 0.18m)
        {
            var cxp = await _db.CuentasPorPagar
                .Include(c => c.Proveedor)
                .FirstOrDefaultAsync(c => c.Id == cuentaId);
            if (cxp?.Proveedor == null || cxp.Proveedor.PorcentajeDescuentoProntoPago <= 0)
                return (false, 0, 0);

            var diasHastaProntoPago = cxp.Proveedor.DiasDescuentoProntoPago;
            var diasHastaVencimiento = (cxp.FechaVencimiento - DateTime.Today).Days;
            var diasAnticipar = diasHastaVencimiento - diasHastaProntoPago;
            if (diasAnticipar <= 0) return (false, 0, 0);

            var ahorro = cxp.SaldoPendiente * (cxp.Proveedor.PorcentajeDescuentoProntoPago / 100);
            var costoFinanciero = cxp.SaldoPendiente * (tasaAnualCosto / 365) * diasAnticipar;
            return (ahorro > costoFinanciero, ahorro, costoFinanciero);
        }
    }
}