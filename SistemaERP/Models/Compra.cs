namespace SistemaERP.Models
{
    public class Requisicion
    {
        public int Id { get; set; }
        public string NumeroRequisicion { get; set; } = "";
        public int SucursalId { get; set; }
        public string TipoRequisicion { get; set; } = "COMPRA"; // COMPRA, TRASLADO
        public string Estado { get; set; } = "PENDIENTE"; // PENDIENTE, APROBADA, RECHAZADA, PROCESADA
        public string Justificacion { get; set; } = "";
        public DateTime FechaRequerida { get; set; }
        public string CreadoPor { get; set; } = "";
        public string? AprobadoPor { get; set; }
        public DateTime Fecha { get; set; } = DateTime.Now;
        public DateTime? FechaAprobacion { get; set; }
        public virtual ICollection<RequisicionDetalle> Detalles { get; set; } = new List<RequisicionDetalle>();
    }

    public class RequisicionDetalle
    {
        public int Id { get; set; }
        public int RequisicionId { get; set; }
        public int ProductoId { get; set; }
        public decimal Cantidad { get; set; }
        public decimal? CantidadAprobada { get; set; }
        public string? Observacion { get; set; }
        public virtual Requisicion? Requisicion { get; set; }
        public virtual Producto? Producto { get; set; }
    }

    public class SolicitudCotizacion
    {
        public int Id { get; set; }
        public string NumeroSolicitud { get; set; } = "";
        public int? RequisicionId { get; set; }
        public int ProveedorId { get; set; }
        public string Estado { get; set; } = "ENVIADA"; // ENVIADA, RESPONDIDA, VENCIDA
        public DateTime FechaLimiteRespuesta { get; set; }
        public string? Observaciones { get; set; }
        public DateTime Fecha { get; set; } = DateTime.Now;
        public virtual Proveedor? Proveedor { get; set; }
        public virtual ICollection<SolicitudCotizacionDetalle> Detalles { get; set; } = new List<SolicitudCotizacionDetalle>();
        public virtual ICollection<CotizacionProveedor> Cotizaciones { get; set; } = new List<CotizacionProveedor>();
    }

    public class SolicitudCotizacionDetalle
    {
        public int Id { get; set; }
        public int SolicitudId { get; set; }
        public int ProductoId { get; set; }
        public decimal Cantidad { get; set; }
        public virtual SolicitudCotizacion? Solicitud { get; set; }
        public virtual Producto? Producto { get; set; }
    }

    public class CotizacionProveedor
    {
        public int Id { get; set; }
        public int SolicitudId { get; set; }
        public int ProveedorId { get; set; }
        public decimal MontoTotal { get; set; }
        public int DiasEntrega { get; set; }
        public string CondicionesPago { get; set; } = "";
        public string? Observaciones { get; set; }
        public bool Seleccionada { get; set; }
        public DateTime Fecha { get; set; } = DateTime.Now;
        public virtual SolicitudCotizacion? Solicitud { get; set; }
        public virtual Proveedor? Proveedor { get; set; }
        public virtual ICollection<CotizacionProveedorDetalle> Detalles { get; set; } = new List<CotizacionProveedorDetalle>();
    }

    public class CotizacionProveedorDetalle
    {
        public int Id { get; set; }
        public int CotizacionId { get; set; }
        public int ProductoId { get; set; }
        public decimal Cantidad { get; set; }
        public decimal PrecioUnitario { get; set; }
        public decimal Total { get; set; }
        public virtual CotizacionProveedor? Cotizacion { get; set; }
        public virtual Producto? Producto { get; set; }
    }

    public class CompraEncabezado
    {
        public int Id { get; set; }
        public string NumeroOrden { get; set; } = "";
        public int ProveedorId { get; set; }
        public int? SucursalId { get; set; }
        public int? BodegaDestinoId { get; set; }
        public int? RequisicionId { get; set; }
        public int? CotizacionId { get; set; }
        public int? ImportacionId { get; set; }
        public string Estado { get; set; } = "BORRADOR";
        // BORRADOR, PENDIENTE_APROBACION, APROBADA, ENVIADA, RECEPCION_PARCIAL, RECIBIDA, FACTURADA, ANULADA
        public string TipoCompra { get; set; } = "LOCAL"; // LOCAL, IMPORTACION
        public DateTime FechaOrden { get; set; } = DateTime.Now;
        public DateTime? FechaEntregaComprometida { get; set; }
        public DateTime? FechaRecepcion { get; set; }
        public string CondicionesPago { get; set; } = "";
        public decimal Subtotal { get; set; }
        public decimal DescuentoTotal { get; set; }
        public decimal IVA { get; set; }
        public decimal Total { get; set; }
        public string Moneda { get; set; } = "GTQ";
        public decimal TipoCambio { get; set; } = 1;
        public string? NumeroFacturaProveedor { get; set; }
        public DateTime? FechaFacturaProveedor { get; set; }
        public string? Observaciones { get; set; }
        public string CreadoPor { get; set; } = "";
        public string? AprobadoPor { get; set; }
        public virtual Proveedor? Proveedor { get; set; }
        public virtual Bodega? BodegaDestino { get; set; }
        public virtual ICollection<CompraDetalle> Detalles { get; set; } = new List<CompraDetalle>();
    }

    public class CompraDetalle
    {
        public int Id { get; set; }
        public int CompraId { get; set; }
        public int ProductoId { get; set; }
        public int? VarianteId { get; set; }
        public decimal Cantidad { get; set; }
        public decimal CantidadRecibida { get; set; }
        public decimal PrecioUnitario { get; set; }
        public decimal Descuento { get; set; }
        public decimal IVA { get; set; }
        public decimal Total { get; set; }
        public string? NumeroLote { get; set; }
        public DateTime? FechaVencimiento { get; set; }
        public decimal CostoImportacion { get; set; }
        public decimal CostoTotal { get; set; }
        public virtual CompraEncabezado? Compra { get; set; }
        public virtual Producto? Producto { get; set; }
    }

    public class ExpedienteImportacion
    {
        public int Id { get; set; }
        public string NumeroExpediente { get; set; } = "";
        public string? NumeroDUA { get; set; }
        public string? NumeroPoliza { get; set; }
        public int ProveedorId { get; set; }
        public int? AgentAduanalId { get; set; }
        public string Estado { get; set; } = "EN_TRANSITO"; // EN_TRANSITO, EN_ADUANA, LIBERADO, EN_BODEGA
        public string PaisOrigen { get; set; } = "";
        public DateTime FechaEmbarque { get; set; }
        public DateTime? FechaArriboEstimado { get; set; }
        public DateTime? FechaLiberacion { get; set; }
        public decimal FleteInternacional { get; set; }
        public decimal Seguro { get; set; }
        public decimal AlmacenajePortuario { get; set; }
        public decimal AgenciaAduanal { get; set; }
        public decimal ImpuestosImportacion { get; set; }
        public decimal FleteInterno { get; set; }
        public decimal OtrosGastos { get; set; }
        public decimal TotalGastos { get; set; }
        public string MetodoDistribucion { get; set; } = "VALOR"; // VALOR, PESO, VOLUMEN, MANUAL
        public string? Observaciones { get; set; }
        public DateTime Fecha { get; set; } = DateTime.Now;
        public virtual Proveedor? Proveedor { get; set; }
        public virtual ICollection<CompraEncabezado> Compras { get; set; } = new List<CompraEncabezado>();
    }
}