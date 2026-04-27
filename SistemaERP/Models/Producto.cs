namespace SistemaERP.Models
{
    public class Producto
    {
        public int Id { get; set; }
        public string Codigo { get; set; } = "";
        public string Nombre { get; set; } = "";
        public string? Descripcion { get; set; }
        public int CategoriaId { get; set; }
        public int? MarcaId { get; set; }
        public int UnidadMedidaId { get; set; }
        public string? CodigoArancelario { get; set; }
        public string? CodigoProveedor { get; set; }
        public string? PaisOrigen { get; set; }
        public decimal PesoKg { get; set; }
        public decimal LargoCm { get; set; }
        public decimal AnchoCm { get; set; }
        public decimal AltoCm { get; set; }
        public int TiempoReposicionDias { get; set; }
        public decimal StockMinimo { get; set; }
        public decimal StockMaximo { get; set; }
        public decimal StockSeguridad { get; set; }
        public decimal PuntoReorden { get; set; }
        public string MetodoValuacion { get; set; } = "PROMEDIO"; // PROMEDIO, FIFO, LIFO, FEFO
        public bool TieneLote { get; set; }
        public bool TieneVencimiento { get; set; }
        public bool TieneSerie { get; set; }
        public bool TieneVariantes { get; set; }
        public bool RequiereDocumentoVenta { get; set; }
        public string? DocumentoRequerido { get; set; }
        public bool RequiereManejoEspecial { get; set; }
        public string? TipoManejoEspecial { get; set; } // INFLAMABLE, FRAGIL, PELIGROSO
        public string? TemperaturaAlmacenamiento { get; set; }
        public bool Activo { get; set; } = true;
        public bool EsServicio { get; set; }
        public string? Imagen { get; set; }
        public string TipoIVA { get; set; } = "AFECTO"; // AFECTO, EXENTO, NO_AFECTO
        public decimal PorcentajeIVA { get; set; } = 12;
        // Navegación
        public virtual CategoriaProducto? Categoria { get; set; }
        public virtual MarcaProducto? Marca { get; set; }
        public virtual UnidadMedida? UnidadMedida { get; set; }
        public virtual ICollection<ProductoCodigo> Codigos { get; set; } = new List<ProductoCodigo>();
        public virtual ICollection<ProductoPrecio> Precios { get; set; } = new List<ProductoPrecio>();
        public virtual ICollection<ProductoVariante> Variantes { get; set; } = new List<ProductoVariante>();
        public virtual ICollection<ProductoProveedor> Proveedores { get; set; } = new List<ProductoProveedor>();
        public virtual ICollection<ProductoSustituto> Sustitutos { get; set; } = new List<ProductoSustituto>();
        public virtual ICollection<ProductoComplementario> Complementarios { get; set; } = new List<ProductoComplementario>();
        public virtual ICollection<StockBodega> Stocks { get; set; } = new List<StockBodega>();
        public virtual ICollection<MovimientoInventario> Movimientos { get; set; } = new List<MovimientoInventario>();
    }

    public class ProductoCodigo
    {
        public int Id { get; set; }
        public int ProductoId { get; set; }
        public string Codigo { get; set; } = "";
        public string TipoCodigo { get; set; } = "EAN13"; // EAN13, UPC, QR, INTERNO
        public bool EsPrincipal { get; set; }
        public virtual Producto? Producto { get; set; }
    }

    public class ProductoVariante
    {
        public int Id { get; set; }
        public int ProductoPadreId { get; set; }
        public string Codigo { get; set; } = "";
        public string Nombre { get; set; } = "";
        public string? Atributos { get; set; } // JSON: {color: rojo, talla: M}
        public decimal FactorConversion { get; set; } = 1;
        public bool Activo { get; set; } = true;
        public virtual Producto? ProductoPadre { get; set; }
        public virtual ICollection<StockBodega> Stocks { get; set; } = new List<StockBodega>();
    }

    public class ProductoProveedor
    {
        public int Id { get; set; }
        public int ProductoId { get; set; }
        public int ProveedorId { get; set; }
        public string? CodigoEnProveedor { get; set; }
        public int Prioridad { get; set; } = 1; // 1=principal, 2=secundario, 3=terciario
        public decimal PrecioUltimaCompra { get; set; }
        public decimal TiempoEntregaDias { get; set; }
        public DateTime? FechaUltimaCompra { get; set; }
        public virtual Producto? Producto { get; set; }
        public virtual Proveedor? Proveedor { get; set; }
    }

    public class ProductoSustituto
    {
        public int Id { get; set; }
        public int ProductoId { get; set; }
        public int ProductoSustitutoId { get; set; }
        public string? Nota { get; set; }
        public virtual Producto? Producto { get; set; }
        public virtual Producto? ProductoSust { get; set; }
    }

    public class ProductoComplementario
    {
        public int Id { get; set; }
        public int ProductoId { get; set; }
        public int ProductoComplementarioId { get; set; }
        public virtual Producto? Producto { get; set; }
        public virtual Producto? ProductoCompl { get; set; }
    }

    public class ProductoPrecio
    {
        public int Id { get; set; }
        public int ProductoId { get; set; }
        public int ListaPrecioId { get; set; }
        public decimal Precio { get; set; }
        public decimal? PrecioMinimo { get; set; }
        public string Moneda { get; set; } = "GTQ";
        public DateTime? VigenciaDesde { get; set; }
        public DateTime? VigenciaHasta { get; set; }
        public bool Activo { get; set; } = true;
        public string? CambiadoPor { get; set; }
        public string? Motivo { get; set; }
        public virtual Producto? Producto { get; set; }
        public virtual ListaPrecio? ListaPrecio { get; set; }
    }

    public class HistorialPrecio
    {
        public int Id { get; set; }
        public int ProductoId { get; set; }
        public int ListaPrecioId { get; set; }
        public decimal PrecioAnterior { get; set; }
        public decimal PrecioNuevo { get; set; }
        public string Motivo { get; set; } = "";
        public string CambiadoPor { get; set; } = "";
        public DateTime Fecha { get; set; } = DateTime.Now;
        public virtual Producto? Producto { get; set; }
    }

    public class ListaPrecio
    {
        public int Id { get; set; }
        public string Nombre { get; set; } = "";
        public string? Descripcion { get; set; }
        public string Moneda { get; set; } = "GTQ";
        public bool Activo { get; set; } = true;
        public virtual ICollection<ProductoPrecio> Precios { get; set; } = new List<ProductoPrecio>();
    }

    public class PrecioVolumen
    {
        public int Id { get; set; }
        public int ProductoId { get; set; }
        public int ListaPrecioId { get; set; }
        public decimal CantidadDesde { get; set; }
        public decimal CantidadHasta { get; set; }
        public decimal Precio { get; set; }
        public virtual Producto? Producto { get; set; }
    }
}