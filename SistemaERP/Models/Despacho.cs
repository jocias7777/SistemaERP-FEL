namespace SistemaERP.Models
{
    public class OrdenDespacho
    {
        public int Id { get; set; }
        public string NumeroOrden { get; set; } = "";
        public int? VentaId { get; set; }
        public int? PedidoId { get; set; }
        public int BodegaId { get; set; }
        public int? RutaId { get; set; }
        public string Estado { get; set; } = "PENDIENTE"; // PENDIENTE, EN_PREPARACION, LISTO, EN_RUTA, ENTREGADO, NO_ENTREGADO
        public string? MotivoNoEntrega { get; set; }
        public string? FirmaCliente { get; set; }
        public DateTime Fecha { get; set; } = DateTime.Now;
        public DateTime? FechaEntrega { get; set; }
        public string? EntregadoPor { get; set; }
        public virtual Bodega? Bodega { get; set; }
        public virtual VentaEncabezado? Venta { get; set; }
        public virtual RutaEntrega? Ruta { get; set; }
        public virtual ICollection<OrdenDespachoDetalle> Detalles { get; set; } = new List<OrdenDespachoDetalle>();
    }

    public class OrdenDespachoDetalle
    {
        public int Id { get; set; }
        public int OrdenId { get; set; }
        public int ProductoId { get; set; }
        public int? UbicacionId { get; set; }
        public int? LoteId { get; set; }
        public decimal CantidadSolicitada { get; set; }
        public decimal CantidadDespachada { get; set; }
        public bool Confirmado { get; set; }
        public virtual OrdenDespacho? Orden { get; set; }
        public virtual Producto? Producto { get; set; }
    }

    public class RutaEntrega
    {
        public int Id { get; set; }
        public string Nombre { get; set; } = "";
        public int? VehiculoId { get; set; }
        public int? PilotoId { get; set; }
        public string Estado { get; set; } = "PLANIFICADA"; // PLANIFICADA, EN_RUTA, COMPLETADA
        public DateTime Fecha { get; set; } = DateTime.Now;
        public DateTime? FechaLiquidacion { get; set; }
        public virtual ICollection<OrdenDespacho> Despachos { get; set; } = new List<OrdenDespacho>();
    }

    public class Devolucion
    {
        public int Id { get; set; }
        public string NumeroDevolucion { get; set; } = "";
        public string TipoDevolucion { get; set; } = "CLIENTE"; // CLIENTE, PROVEEDOR
        public int? VentaId { get; set; }
        public int? CompraId { get; set; }
        public int? ClienteId { get; set; }
        public int? ProveedorId { get; set; }
        public string Motivo { get; set; } = "";
        public string Estado { get; set; } = "PENDIENTE"; // PENDIENTE, APROBADA, RECHAZADA, PROCESADA
        public string? InspeccionResultado { get; set; }
        public string? DestinoProducto { get; set; } // INVENTARIO, SEGUNDA_CALIDAD, DESTRUCCION, PROVEEDOR
        public int? BodegaDestinoId { get; set; }
        public string? DocumentoGenerado { get; set; } // NOTA_CREDITO, CAMBIO_PRODUCTO
        public string? AprobadoPor { get; set; }
        public string CreadoPor { get; set; } = "";
        public DateTime Fecha { get; set; } = DateTime.Now;
        public virtual VentaEncabezado? Venta { get; set; }
        public virtual Cliente? Cliente { get; set; }
        public virtual ICollection<DevolucionDetalle> Detalles { get; set; } = new List<DevolucionDetalle>();
    }

    public class DevolucionDetalle
    {
        public int Id { get; set; }
        public int DevolucionId { get; set; }
        public int ProductoId { get; set; }
        public decimal Cantidad { get; set; }
        public decimal PrecioUnitario { get; set; }
        public decimal Total { get; set; }
        public string CondicionProducto { get; set; } = "BUENA"; // BUENA, DAÑADA, VENCIDA
        public virtual Devolucion? Devolucion { get; set; }
        public virtual Producto? Producto { get; set; }
    }
}