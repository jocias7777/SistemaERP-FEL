namespace SistemaERP.Models
{
    public class Promocion
    {
        public int Id { get; set; }
        public string Nombre { get; set; } = "";
        public string TipoPromocion { get; set; } = "DESCUENTO_PORCENTAJE";
        // DESCUENTO_PORCENTAJE, DESCUENTO_MONTO, PRECIO_ESPECIAL, 
        // COMPRE_X_LLEVE_Y, COMBO, DESCUENTO_VOLUMEN, DESCUENTO_TOTAL_FACTURA
        public string? Descripcion { get; set; }
        public decimal Valor { get; set; }
        public DateTime FechaInicio { get; set; }
        public DateTime FechaFin { get; set; }
        public bool Acumulable { get; set; }
        public int? PrioridadAplicacion { get; set; }
        // Condiciones
        public int? ProductoId { get; set; }
        public int? CategoriaId { get; set; }
        public int? ClienteId { get; set; }
        public string? TipoCliente { get; set; }
        public int? ListaPrecioId { get; set; }
        public decimal? CantidadMinima { get; set; }
        public decimal? MontoMinimoFactura { get; set; }
        // Compre X lleve Y
        public int? ProductoObjetivoId { get; set; }
        public decimal? CantidadObjetivo { get; set; }
        public int? ProductoRegaloId { get; set; }
        public decimal? CantidadRegalo { get; set; }
        public bool Activo { get; set; } = true;
        public string CreadoPor { get; set; } = "";
        public virtual Producto? Producto { get; set; }
        public virtual CategoriaProducto? Categoria { get; set; }
    }

    public class Comision
    {
        public int Id { get; set; }
        public int VendedorId { get; set; }
        public string EsquemaComision { get; set; } = "PORCENTAJE_VENTA";
        // PORCENTAJE_VENTA, PORCENTAJE_MARGEN, CUMPLIMIENTO_META, POR_PRODUCTO
        public decimal PorcentajeBase { get; set; }
        public decimal? MetaMensual { get; set; }
        public bool IncluirCobros { get; set; }
        public bool DeducirDevoluciones { get; set; }
        public bool DeducirCarteraVencida { get; set; }
        public bool Activo { get; set; } = true;
        public virtual ICollection<LiquidacionComision> Liquidaciones { get; set; } = new List<LiquidacionComision>();
    }

    public class LiquidacionComision
    {
        public int Id { get; set; }
        public int ComisionId { get; set; }
        public int VendedorId { get; set; }
        public int Mes { get; set; }
        public int Anio { get; set; }
        public decimal TotalVentas { get; set; }
        public decimal TotalCobrado { get; set; }
        public decimal MontoComisionBruta { get; set; }
        public decimal DeduccionDevoluciones { get; set; }
        public decimal DeduccionCartera { get; set; }
        public decimal MontoComisionNeta { get; set; }
        public string Estado { get; set; } = "BORRADOR"; // BORRADOR, PENDIENTE_APROBACION, APROBADA, PAGADA
        public string? AprobadoPor { get; set; }
        public DateTime Fecha { get; set; } = DateTime.Now;
        public virtual Comision? Comision { get; set; }
    }
}