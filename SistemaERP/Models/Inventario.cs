namespace SistemaERP.Models
{
    public class Bodega
    {
        public int Id { get; set; }
        public int SucursalId { get; set; }
        public string Nombre { get; set; } = "";
        public string Codigo { get; set; } = "";
        public string TipoBodega { get; set; } = "PRINCIPAL";
        // PRINCIPAL, TRANSITO, CUARENTENA, DEVOLUCION_CLIENTE, 
        // DEVOLUCION_PROVEEDOR, RECHAZO, MUESTRAS, ACTIVOS
        public bool EsVirtual { get; set; }
        public bool Activo { get; set; } = true;
        public virtual Sucursal? Sucursal { get; set; }
        public virtual ICollection<UbicacionBodega> Ubicaciones { get; set; } = new List<UbicacionBodega>();
    }

    public class UbicacionBodega
    {
        public int Id { get; set; }
        public int BodegaId { get; set; }
        public string Zona { get; set; } = "";
        public string? Pasillo { get; set; }
        public string? Estante { get; set; }
        public string? Nivel { get; set; }
        public string? Posicion { get; set; }
        public string CodigoCompleto { get; set; } = "";
        public bool Activo { get; set; } = true;
        public virtual Bodega? Bodega { get; set; }
        public virtual ICollection<StockBodega> Stocks { get; set; } = new List<StockBodega>();
    }

    public class StockBodega
    {
        public int Id { get; set; }
        public int ProductoId { get; set; }
        public int? VarianteId { get; set; }
        public int BodegaId { get; set; }
        public int? UbicacionId { get; set; }
        public decimal Cantidad { get; set; }
        public decimal CantidadReservada { get; set; }
        public decimal CantidadDisponible => Cantidad - CantidadReservada;
        public decimal CostoPromedio { get; set; }
        public DateTime UltimaActualizacion { get; set; } = DateTime.Now;
        public virtual Producto? Producto { get; set; }
        public virtual ProductoVariante? Variante { get; set; }
        public virtual Bodega? Bodega { get; set; }
        public virtual UbicacionBodega? Ubicacion { get; set; }
    }

    public class LoteProducto
    {
        public int Id { get; set; }
        public int ProductoId { get; set; }
        public int BodegaId { get; set; }
        public string NumeroLote { get; set; } = "";
        public DateTime? FechaVencimiento { get; set; }
        public DateTime FechaFabricacion { get; set; }
        public decimal CantidadInicial { get; set; }
        public decimal CantidadActual { get; set; }
        public decimal CostoUnitario { get; set; }
        public int? CompraDetalleId { get; set; }
        public bool Activo { get; set; } = true;
        public virtual Producto? Producto { get; set; }
        public virtual Bodega? Bodega { get; set; }
    }

    public class SerieProducto
    {
        public int Id { get; set; }
        public int ProductoId { get; set; }
        public int BodegaId { get; set; }
        public string NumeroSerie { get; set; } = "";
        public string Estado { get; set; } = "DISPONIBLE"; // DISPONIBLE, VENDIDO, DEVUELTO, GARANTIA
        public int? CompraDetalleId { get; set; }
        public int? VentaDetalleId { get; set; }
        public DateTime FechaIngreso { get; set; } = DateTime.Now;
        public virtual Producto? Producto { get; set; }
    }

    public class MovimientoInventario
    {
        public int Id { get; set; }
        public int ProductoId { get; set; }
        public int? VarianteId { get; set; }
        public int BodegaId { get; set; }
        public int? UbicacionId { get; set; }
        public int? LoteId { get; set; }
        public int? SerieId { get; set; }
        public string TipoMovimiento { get; set; } = "";
        // ENTRADA_COMPRA, SALIDA_VENTA, AJUSTE_ENTRADA, AJUSTE_SALIDA,
        // TRASLADO_ENTRADA, TRASLADO_SALIDA, MERMA, DEVOLUCION_CLIENTE, DEVOLUCION_PROVEEDOR
        public decimal Cantidad { get; set; }
        public decimal CostoUnitario { get; set; }
        public decimal CostoTotal { get; set; }
        public decimal StockAnterior { get; set; }
        public decimal StockNuevo { get; set; }
        public string? Referencia { get; set; }
        public int? ReferenciaId { get; set; }
        public string? Observacion { get; set; }
        public string CreadoPor { get; set; } = "";
        public DateTime Fecha { get; set; } = DateTime.Now;
        public virtual Producto? Producto { get; set; }
        public virtual Bodega? Bodega { get; set; }
    }

    public class TrasladoBodega
    {
        public int Id { get; set; }
        public string NumeroTraslado { get; set; } = "";
        public int BodegaOrigenId { get; set; }
        public int BodegaDestinoId { get; set; }
        public string Estado { get; set; } = "PENDIENTE"; // PENDIENTE, EN_TRANSITO, RECIBIDO, ANULADO
        public string? Motivo { get; set; }
        public string CreadoPor { get; set; } = "";
        public DateTime Fecha { get; set; } = DateTime.Now;
        public DateTime? FechaRecepcion { get; set; }
        public string? RecibidoPor { get; set; }
        public virtual Bodega? BodegaOrigen { get; set; }
        public virtual Bodega? BodegaDestino { get; set; }
        public virtual ICollection<TrasladoDetalle> Detalles { get; set; } = new List<TrasladoDetalle>();
    }

    public class TrasladoDetalle
    {
        public int Id { get; set; }
        public int TrasladoId { get; set; }
        public int ProductoId { get; set; }
        public int? LoteId { get; set; }
        public decimal CantidadSolicitada { get; set; }
        public decimal CantidadEnviada { get; set; }
        public decimal CantidadRecibida { get; set; }
        public virtual TrasladoBodega? Traslado { get; set; }
        public virtual Producto? Producto { get; set; }
    }

    public class InventarioFisico
    {
        public int Id { get; set; }
        public int BodegaId { get; set; }
        public string Estado { get; set; } = "BORRADOR"; // BORRADOR, EN_PROCESO, PENDIENTE_APROBACION, APROBADO, CERRADO
        public DateTime FechaInicio { get; set; } = DateTime.Now;
        public DateTime? FechaCierre { get; set; }
        public string CreadoPor { get; set; } = "";
        public string? AprobadoPor { get; set; }
        public string? Observaciones { get; set; }
        public virtual Bodega? Bodega { get; set; }
        public virtual ICollection<InventarioFisicoDetalle> Detalles { get; set; } = new List<InventarioFisicoDetalle>();
    }

    public class InventarioFisicoDetalle
    {
        public int Id { get; set; }
        public int InventarioId { get; set; }
        public int ProductoId { get; set; }
        public int? LoteId { get; set; }
        public decimal CantidadSistema { get; set; }
        public decimal? CantidadConteo1 { get; set; }
        public decimal? CantidadConteo2 { get; set; }
        public decimal? CantidadConteo3 { get; set; }
        public decimal? CantidadFinal { get; set; }
        public decimal? Diferencia { get; set; }
        public string? Observacion { get; set; }
        public virtual InventarioFisico? Inventario { get; set; }
        public virtual Producto? Producto { get; set; }
    }
}