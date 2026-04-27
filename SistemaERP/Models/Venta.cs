namespace SistemaERP.Models
{
    public class Caja
    {
        public int Id { get; set; }
        public int SucursalId { get; set; }
        public string Nombre { get; set; } = "";
        public string Codigo { get; set; } = "";
        public bool Activo { get; set; } = true;
        public virtual Sucursal? Sucursal { get; set; }
        public virtual ICollection<SesionCaja> Sesiones { get; set; } = new List<SesionCaja>();
    }

    public class SesionCaja
    {
        public int Id { get; set; }
        public int CajaId { get; set; }
        public string UserId { get; set; } = "";
        public decimal FondoApertura { get; set; }
        public string? DenominacionesApertura { get; set; } // JSON
        public DateTime FechaApertura { get; set; } = DateTime.Now;
        public DateTime? FechaCierre { get; set; }
        public decimal? EfectivoContado { get; set; }
        public string? DenominacionesCierre { get; set; } // JSON
        public decimal? TotalTarjeta { get; set; }
        public decimal? TotalTransferencia { get; set; }
        public decimal? TotalCheque { get; set; }
        public decimal? TotalVales { get; set; }
        public decimal? DiferenciaEfectivo { get; set; }
        public string? JustificacionDiferencia { get; set; }
        public string Estado { get; set; } = "ABIERTA"; // ABIERTA, CERRADA, CUADRADA
        public string? NumeroBoleta { get; set; }
        public decimal? MontoDeposito { get; set; }
        public virtual Caja? Caja { get; set; }
        public virtual ICollection<VentaEncabezado> Ventas { get; set; } = new List<VentaEncabezado>();
        public virtual ICollection<MovimientoCaja> Movimientos { get; set; } = new List<MovimientoCaja>();
    }

    public class MovimientoCaja
    {
        public int Id { get; set; }
        public int SesionId { get; set; }
        public string Tipo { get; set; } = "INGRESO"; // INGRESO, EGRESO
        public decimal Monto { get; set; }
        public string Motivo { get; set; } = "";
        public string? Autorizado { get; set; }
        public string CreadoPor { get; set; } = "";
        public DateTime Fecha { get; set; } = DateTime.Now;
        public virtual SesionCaja? Sesion { get; set; }
    }

    public class PedidoEncabezado
    {
        public int Id { get; set; }
        public string NumeroPedido { get; set; } = "";
        public int ClienteId { get; set; }
        public int? VendedorId { get; set; }
        public int SucursalId { get; set; }
        public string Estado { get; set; } = "INGRESADO";
        // INGRESADO, APROBADO, EN_PREPARACION, LISTO_DESPACHO, EN_RUTA, ENTREGADO, FACTURADO, ANULADO
        public string? Observaciones { get; set; }
        public decimal Subtotal { get; set; }
        public decimal DescuentoTotal { get; set; }
        public decimal IVA { get; set; }
        public decimal Total { get; set; }
        public DateTime Fecha { get; set; } = DateTime.Now;
        public DateTime? FechaEntregaPromesa { get; set; }
        public string? AprobadoCredito { get; set; }
        public string CreadoPor { get; set; } = "";
        public virtual Cliente? Cliente { get; set; }
        public virtual ICollection<PedidoDetalle> Detalles { get; set; } = new List<PedidoDetalle>();
        public virtual ICollection<VentaEncabezado> Ventas { get; set; } = new List<VentaEncabezado>();
    }

    public class PedidoDetalle
    {
        public int Id { get; set; }
        public int PedidoId { get; set; }
        public int ProductoId { get; set; }
        public int? VarianteId { get; set; }
        public int ListaPrecioId { get; set; }
        public decimal Cantidad { get; set; }
        public decimal PrecioUnitario { get; set; }
        public decimal Descuento { get; set; }
        public decimal IVA { get; set; }
        public decimal Total { get; set; }
        public string? Observacion { get; set; }
        public virtual PedidoEncabezado? Pedido { get; set; }
        public virtual Producto? Producto { get; set; }
    }

    public class VentaEncabezado
    {
        public int Id { get; set; }
        public string NumeroVenta { get; set; } = "";
        public int? PedidoId { get; set; }
        public int ClienteId { get; set; }
        public int? VendedorId { get; set; }
        public int SesionCajaId { get; set; }
        public int SucursalId { get; set; }
        public int? ListaPrecioId { get; set; }
        public string TipoVenta { get; set; } = "CONTADO"; // CONTADO, CREDITO
        public string Estado { get; set; } = "PENDIENTE"; // PENDIENTE, COMPLETADA, ANULADA
        public decimal Subtotal { get; set; }
        public decimal DescuentoTotal { get; set; }
        public decimal IVA { get; set; }
        public decimal Total { get; set; }
        public string Moneda { get; set; } = "GTQ";
        public decimal TipoCambio { get; set; } = 1;
        public string? Observaciones { get; set; }
        public DateTime Fecha { get; set; } = DateTime.Now;
        public string CreadoPor { get; set; } = "";
        // FEL
        public bool FELEmitida { get; set; }
        public string? TipoDTE { get; set; }
        public string? SerieDocumento { get; set; }
        public string? NumeroDocumento { get; set; }
        public string? NumeroAutorizacionSAT { get; set; }
        public DateTime? FechaAutorizacionSAT { get; set; }
        public string? EstadoFEL { get; set; }
        public string? ErrorFEL { get; set; }
        public string? XMLFirmado { get; set; }
        public virtual Cliente? Cliente { get; set; }
        public virtual SesionCaja? SesionCaja { get; set; }
        public virtual PedidoEncabezado? Pedido { get; set; }
        public virtual ICollection<VentaDetalle> Detalles { get; set; } = new List<VentaDetalle>();
        public virtual ICollection<PagoVenta> Pagos { get; set; } = new List<PagoVenta>();
    }

    public class VentaDetalle
    {
        public int Id { get; set; }
        public int VentaId { get; set; }
        public int ProductoId { get; set; }
        public int? VarianteId { get; set; }
        public int? LoteId { get; set; }
        public int? SerieId { get; set; }
        public decimal Cantidad { get; set; }
        public decimal PrecioUnitario { get; set; }
        public decimal PrecioOriginal { get; set; }
        public decimal Descuento { get; set; }
        public string? MotivoDescuento { get; set; }
        public string? DescuentoAutorizadoPor { get; set; }
        public decimal IVA { get; set; }
        public decimal Total { get; set; }
        public string? Observacion { get; set; }
        public int? PromocionAplicadaId { get; set; }
        public virtual VentaEncabezado? Venta { get; set; }
        public virtual Producto? Producto { get; set; }
    }

    public class PagoVenta
    {
        public int Id { get; set; }
        public int VentaId { get; set; }
        public string FormaPago { get; set; } = "EFECTIVO";
        // EFECTIVO, TARJETA, TRANSFERENCIA, CHEQUE, VALE, PUNTOS, CREDITO
        public decimal Monto { get; set; }
        public decimal? Cambio { get; set; }
        // Efectivo
        public string? DenominacionesRecibidas { get; set; } // JSON
        // Tarjeta
        public string? NumeroVoucher { get; set; }
        public string? BancoTarjeta { get; set; }
        public string? TipoTarjeta { get; set; } // CREDITO, DEBITO
        public string? UltimosDigitosTarjeta { get; set; }
        // Transferencia
        public string? NumeroReferencia { get; set; }
        public string? BancoOrigen { get; set; }
        // Cheque
        public string? NumeroCheque { get; set; }
        public string? BancoCheque { get; set; }
        public DateTime? FechaCheque { get; set; }
        public string? NombreEmisor { get; set; }
        public bool EsPosfechado { get; set; }
        public DateTime Fecha { get; set; } = DateTime.Now;
        public virtual VentaEncabezado? Venta { get; set; }
    }
}