namespace SistemaERP.Models
{
    public class CuentaBancaria
    {
        public int Id { get; set; }
        public int EmpresaId { get; set; }
        public string NombreBanco { get; set; } = "";
        public string NumeroCuenta { get; set; } = "";
        public string TipoCuenta { get; set; } = "MONETARIA"; // MONETARIA, AHORRO, INVERSION
        public string Moneda { get; set; } = "GTQ";
        public decimal SaldoContable { get; set; }
        public decimal SaldoBancario { get; set; }
        public bool Activo { get; set; } = true;
        public virtual ICollection<ChequeEmitido> ChequesEmitidos { get; set; } = new List<ChequeEmitido>();
        public virtual ICollection<ConciliacionBancaria> Conciliaciones { get; set; } = new List<ConciliacionBancaria>();
    }

    public class ChequeEmitido
    {
        public int Id { get; set; }
        public int CuentaId { get; set; }
        public string NumeroCheque { get; set; } = "";
        public string Beneficiario { get; set; } = "";
        public decimal Monto { get; set; }
        public DateTime FechaEmision { get; set; } = DateTime.Now;
        public DateTime? FechaCobro { get; set; }
        public string Estado { get; set; } = "EMITIDO"; // EMITIDO, COBRADO, VENCIDO, ANULADO
        public int? PagoProveedorId { get; set; }
        public virtual CuentaBancaria? Cuenta { get; set; }
    }

    public class ConciliacionBancaria
    {
        public int Id { get; set; }
        public int CuentaId { get; set; }
        public int Mes { get; set; }
        public int Anio { get; set; }
        public decimal SaldoEstadoCuenta { get; set; }
        public decimal SaldoLibros { get; set; }
        public decimal Diferencia { get; set; }
        public string Estado { get; set; } = "EN_PROCESO"; // EN_PROCESO, COMPLETADA, FIRMADA
        public string? AprobadoPor { get; set; }
        public DateTime Fecha { get; set; } = DateTime.Now;
        public virtual CuentaBancaria? Cuenta { get; set; }
    }

    public class Garantia
    {
        public int Id { get; set; }
        public int VentaDetalleId { get; set; }
        public int ProductoId { get; set; }
        public int ClienteId { get; set; }
        public string? NumeroSerie { get; set; }
        public int PlazoMeses { get; set; }
        public DateTime FechaVenta { get; set; }
        public DateTime FechaVencimientoGarantia { get; set; }
        public string? Condiciones { get; set; }
        public bool Activo { get; set; } = true;
        public virtual Producto? Producto { get; set; }
        public virtual Cliente? Cliente { get; set; }
        public virtual ICollection<OrdenServicio> OrdenesServicio { get; set; } = new List<OrdenServicio>();
    }

    public class OrdenServicio
    {
        public int Id { get; set; }
        public int? GarantiaId { get; set; }
        public int ClienteId { get; set; }
        public int ProductoId { get; set; }
        public string TipoServicio { get; set; } = "GARANTIA"; // GARANTIA, REPARACION
        public string SintomasReportados { get; set; } = "";
        public string? DiagnosticoTecnico { get; set; }
        public string Estado { get; set; } = "RECIBIDO"; // RECIBIDO, EN_DIAGNOSTICO, EN_REPARACION, LISTO, ENTREGADO
        public string? NumeroSerie { get; set; }
        public DateTime FechaEntregaPrometida { get; set; }
        public DateTime? FechaEntregaReal { get; set; }
        public decimal? CostoRepuesto { get; set; }
        public decimal? CostoManoObra { get; set; }
        public decimal? TotalServicio { get; set; }
        public string CreadoPor { get; set; } = "";
        public DateTime Fecha { get; set; } = DateTime.Now;
        public virtual Garantia? Garantia { get; set; }
        public virtual Cliente? Cliente { get; set; }
        public virtual Producto? Producto { get; set; }
    }
}