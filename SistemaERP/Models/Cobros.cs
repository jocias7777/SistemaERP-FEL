namespace SistemaERP.Models
{
    public class CuentaPorCobrar
    {
        public int Id { get; set; }
        public int ClienteId { get; set; }
        public int VentaId { get; set; }
        public decimal MontoOriginal { get; set; }
        public decimal MontoPagado { get; set; }
        public decimal SaldoPendiente { get; set; }
        public DateTime FechaVencimiento { get; set; }
        public int DiasVencida { get; set; }
        public string Estado { get; set; } = "VIGENTE"; // VIGENTE, VENCIDA, PAGADA, CASTIGADA, JUDICIAL
        public int? CobradorId { get; set; }
        public bool EnAcuerdoPago { get; set; }
        public virtual Cliente? Cliente { get; set; }
        public virtual VentaEncabezado? Venta { get; set; }
        public virtual ICollection<AbonoCuenta> Abonos { get; set; } = new List<AbonoCuenta>();
    }

    public class AbonoCuenta
    {
        public int Id { get; set; }
        public int CuentaId { get; set; }
        public int? SesionCajaId { get; set; }
        public decimal Monto { get; set; }
        public string FormaPago { get; set; } = "EFECTIVO";
        public string? Referencia { get; set; }
        public string? NumeroCheque { get; set; }
        public DateTime? FechaCheque { get; set; }
        public bool EsPosfechado { get; set; }
        public string Estado { get; set; } = "APLICADO"; // APLICADO, REVERTIDO
        public string CreadoPor { get; set; } = "";
        public DateTime Fecha { get; set; } = DateTime.Now;
        public virtual CuentaPorCobrar? Cuenta { get; set; }
    }

    public class AcuerdoPago
    {
        public int Id { get; set; }
        public int ClienteId { get; set; }
        public decimal MontoTotal { get; set; }
        public int NumeroCuotas { get; set; }
        public string Estado { get; set; } = "VIGENTE";
        public string? Observaciones { get; set; }
        public DateTime FechaAcuerdo { get; set; } = DateTime.Now;
        public string? AprobadoPor { get; set; }
        public virtual Cliente? Cliente { get; set; }
        public virtual ICollection<CuotaAcuerdoPago> Cuotas { get; set; } = new List<CuotaAcuerdoPago>();
    }

    public class CuotaAcuerdoPago
    {
        public int Id { get; set; }
        public int AcuerdoId { get; set; }
        public int NumeroCuota { get; set; }
        public decimal Monto { get; set; }
        public DateTime FechaVencimiento { get; set; }
        public decimal MontoPagado { get; set; }
        public string Estado { get; set; } = "PENDIENTE";
        public virtual AcuerdoPago? Acuerdo { get; set; }
    }

    public class CuentaPorPagar
    {
        public int Id { get; set; }
        public int ProveedorId { get; set; }
        public int CompraId { get; set; }
        public decimal MontoOriginal { get; set; }
        public decimal MontoPagado { get; set; }
        public decimal SaldoPendiente { get; set; }
        public DateTime FechaVencimiento { get; set; }
        public string Estado { get; set; } = "VIGENTE"; // VIGENTE, VENCIDA, PAGADA
        public bool RetencionIVAAplicada { get; set; }
        public bool RetencionISRAplicada { get; set; }
        public decimal MontoRetencionIVA { get; set; }
        public decimal MontoRetencionISR { get; set; }
        public virtual Proveedor? Proveedor { get; set; }
        public virtual CompraEncabezado? Compra { get; set; }
        public virtual ICollection<PagoProveedor> Pagos { get; set; } = new List<PagoProveedor>();
    }

    public class PagoProveedor
    {
        public int Id { get; set; }
        public int CuentaId { get; set; }
        public decimal Monto { get; set; }
        public string FormaPago { get; set; } = "TRANSFERENCIA"; // CHEQUE, TRANSFERENCIA, EFECTIVO
        public string? NumeroCheque { get; set; }
        public string? NumeroReferencia { get; set; }
        public int? CuentaBancariaId { get; set; }
        public string Estado { get; set; } = "EMITIDO"; // EMITIDO, COBRADO, ANULADO
        public string? AprobadoPor { get; set; }
        public string CreadoPor { get; set; } = "";
        public DateTime Fecha { get; set; } = DateTime.Now;
        public virtual CuentaPorPagar? Cuenta { get; set; }
    }
}