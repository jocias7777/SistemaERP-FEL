using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using SistemaERP.Models;

namespace SistemaERP.Data
{
    public class ApplicationDbContext : IdentityDbContext<ApplicationUser>
    {
        public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : base(options) { }

        // Configuración
        public DbSet<Empresa> Empresas => Set<Empresa>();
        public DbSet<Sucursal> Sucursales => Set<Sucursal>();
        public DbSet<ConfiguracionFEL> ConfiguracionesFEL => Set<ConfiguracionFEL>();
        public DbSet<TipoCambio> TiposCambio => Set<TipoCambio>();
        public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

        // Catálogos
        public DbSet<UnidadMedida> UnidadesMedida => Set<UnidadMedida>();
        public DbSet<CategoriaProducto> CategoriasProducto => Set<CategoriaProducto>();
        public DbSet<MarcaProducto> MarcasProducto => Set<MarcaProducto>();
        public DbSet<ZonaGeografica> ZonasGeograficas => Set<ZonaGeografica>();
        public DbSet<Departamento> Departamentos => Set<Departamento>();
        public DbSet<Municipio> Municipios => Set<Municipio>();
        public DbSet<ListaPrecio> ListasPrecios => Set<ListaPrecio>();

        // Productos
        public DbSet<Producto> Productos => Set<Producto>();
        public DbSet<ProductoCodigo> ProductosCodigos => Set<ProductoCodigo>();
        public DbSet<ProductoVariante> ProductosVariantes => Set<ProductoVariante>();
        public DbSet<ProductoProveedor> ProductosProveedores => Set<ProductoProveedor>();
        public DbSet<ProductoSustituto> ProductosSustitutos => Set<ProductoSustituto>();
        public DbSet<ProductoComplementario> ProductosComplementarios => Set<ProductoComplementario>();
        public DbSet<ProductoPrecio> ProductosPrecios => Set<ProductoPrecio>();
        public DbSet<HistorialPrecio> HistorialPrecios => Set<HistorialPrecio>();
        public DbSet<PrecioVolumen> PreciosVolumen => Set<PrecioVolumen>();
        public DbSet<Promocion> Promociones => Set<Promocion>();

        // Inventario
        public DbSet<Bodega> Bodegas => Set<Bodega>();
        public DbSet<UbicacionBodega> UbicacionesBodega => Set<UbicacionBodega>();
        public DbSet<StockBodega> StockBodega => Set<StockBodega>();
        public DbSet<LoteProducto> LotesProductos => Set<LoteProducto>();
        public DbSet<SerieProducto> SeriesProductos => Set<SerieProducto>();
        public DbSet<MovimientoInventario> MovimientosInventario => Set<MovimientoInventario>();
        public DbSet<TrasladoBodega> TrasladosBodega => Set<TrasladoBodega>();
        public DbSet<TrasladoDetalle> TrasladosDetalle => Set<TrasladoDetalle>();
        public DbSet<InventarioFisico> InventariosFisicos => Set<InventarioFisico>();
        public DbSet<InventarioFisicoDetalle> InventariosFisicosDetalle => Set<InventarioFisicoDetalle>();

        // Clientes
        public DbSet<Cliente> Clientes => Set<Cliente>();
        public DbSet<ClienteContacto> ClientesContactos => Set<ClienteContacto>();
        public DbSet<ClienteReferencia> ClientesReferencias => Set<ClienteReferencia>();
        public DbSet<SolicitudCredito> SolicitudesCredito => Set<SolicitudCredito>();
        public DbSet<ProgramaFidelizacion> ProgramasFidelizacion => Set<ProgramaFidelizacion>();
        public DbSet<TransaccionPuntos> TransaccionesPuntos => Set<TransaccionPuntos>();

        // Proveedores
        public DbSet<Proveedor> Proveedores => Set<Proveedor>();
        public DbSet<EvaluacionProveedor> EvaluacionesProveedores => Set<EvaluacionProveedor>();

        // Compras
        public DbSet<Requisicion> Requisiciones => Set<Requisicion>();
        public DbSet<RequisicionDetalle> RequisicionesDetalle => Set<RequisicionDetalle>();
        public DbSet<SolicitudCotizacion> SolicitudesCotizacion => Set<SolicitudCotizacion>();
        public DbSet<SolicitudCotizacionDetalle> SolicitudesCotizacionDetalle => Set<SolicitudCotizacionDetalle>();
        public DbSet<CotizacionProveedor> CotizacionesProveedores => Set<CotizacionProveedor>();
        public DbSet<CotizacionProveedorDetalle> CotizacionesProveedoresDetalle => Set<CotizacionProveedorDetalle>();
        public DbSet<CompraEncabezado> ComprasEncabezado => Set<CompraEncabezado>();
        public DbSet<CompraDetalle> ComprasDetalle => Set<CompraDetalle>();
        public DbSet<ExpedienteImportacion> ExpedientesImportacion => Set<ExpedienteImportacion>();

        // Ventas / POS
        public DbSet<Caja> Cajas => Set<Caja>();
        public DbSet<SesionCaja> SesionesCaja => Set<SesionCaja>();
        public DbSet<MovimientoCaja> MovimientosCaja => Set<MovimientoCaja>();
        public DbSet<PedidoEncabezado> PedidosEncabezado => Set<PedidoEncabezado>();
        public DbSet<PedidoDetalle> PedidosDetalle => Set<PedidoDetalle>();
        public DbSet<VentaEncabezado> VentasEncabezado => Set<VentaEncabezado>();
        public DbSet<VentaDetalle> VentasDetalle => Set<VentaDetalle>();
        public DbSet<PagoVenta> PagosVenta => Set<PagoVenta>();

        // FEL
        public DbSet<DocumentoFEL> DocumentosFEL => Set<DocumentoFEL>();
        public DbSet<Retencion> Retenciones => Set<Retencion>();

        // Cobros / Pagos
        public DbSet<CuentaPorCobrar> CuentasPorCobrar => Set<CuentaPorCobrar>();
        public DbSet<AbonoCuenta> AbonosCuentas => Set<AbonoCuenta>();
        public DbSet<AcuerdoPago> AcuerdosPago => Set<AcuerdoPago>();
        public DbSet<CuotaAcuerdoPago> CuotasAcuerdoPago => Set<CuotaAcuerdoPago>();
        public DbSet<CuentaPorPagar> CuentasPorPagar => Set<CuentaPorPagar>();
        public DbSet<PagoProveedor> PagosProveedor => Set<PagoProveedor>();

        // Despacho / Devoluciones
        public DbSet<OrdenDespacho> OrdenesDespacho => Set<OrdenDespacho>();
        public DbSet<OrdenDespachoDetalle> OrdenesDespachoDetalle => Set<OrdenDespachoDetalle>();
        public DbSet<RutaEntrega> RutasEntrega => Set<RutaEntrega>();
        public DbSet<Devolucion> Devoluciones => Set<Devolucion>();
        public DbSet<DevolucionDetalle> DevolucionesDetalle => Set<DevolucionDetalle>();

        // Comisiones
        public DbSet<Comision> Comisiones => Set<Comision>();
        public DbSet<LiquidacionComision> LiquidacionesComision => Set<LiquidacionComision>();

        // Tesorería
        public DbSet<CuentaBancaria> CuentasBancarias => Set<CuentaBancaria>();
        public DbSet<ChequeEmitido> ChequesEmitidos => Set<ChequeEmitido>();
        public DbSet<ConciliacionBancaria> ConciliacionesBancarias => Set<ConciliacionBancaria>();
        public DbSet<Garantia> Garantias => Set<Garantia>();
        public DbSet<OrdenServicio> OrdenesServicio => Set<OrdenServicio>();

        protected override void OnModelCreating(ModelBuilder builder)
        {
            base.OnModelCreating(builder);

            // Self-referencing categoria
            builder.Entity<CategoriaProducto>()
                .HasOne(c => c.CategoriaPadre)
                .WithMany(c => c.Subcategorias)
                .HasForeignKey(c => c.CategoriaPadreId)
                .OnDelete(DeleteBehavior.Restrict);

            // ProductoSustituto — evitar ciclos
            builder.Entity<ProductoSustituto>()
                .HasOne(p => p.Producto)
                .WithMany(p => p.Sustitutos)
                .HasForeignKey(p => p.ProductoId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.Entity<ProductoSustituto>()
                .HasOne(p => p.ProductoSust)
                .WithMany()
                .HasForeignKey(p => p.ProductoSustitutoId)
                .OnDelete(DeleteBehavior.Restrict);

            // ProductoComplementario
            builder.Entity<ProductoComplementario>()
                .HasOne(p => p.Producto)
                .WithMany(p => p.Complementarios)
                .HasForeignKey(p => p.ProductoId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.Entity<ProductoComplementario>()
                .HasOne(p => p.ProductoCompl)
                .WithMany()
                .HasForeignKey(p => p.ProductoComplementarioId)
                .OnDelete(DeleteBehavior.Restrict);

            // DocumentoFEL auto-referencia
            builder.Entity<DocumentoFEL>()
                .HasOne(d => d.DocumentoAnulado)
                .WithMany()
                .HasForeignKey(d => d.DocumentoAnuladoId)
                .OnDelete(DeleteBehavior.Restrict);

            // Evitar cascadas múltiples en VentaEncabezado
            builder.Entity<VentaEncabezado>()
                .HasOne(v => v.SesionCaja)
                .WithMany(s => s.Ventas)
                .HasForeignKey(v => v.SesionCajaId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.Entity<VentaEncabezado>()
                .HasOne(v => v.Cliente)
                .WithMany(c => c.Ventas)
                .HasForeignKey(v => v.ClienteId)
                .OnDelete(DeleteBehavior.Restrict);

            // CuentaPorCobrar
            builder.Entity<CuentaPorCobrar>()
                .HasOne(c => c.Venta)
                .WithMany()
                .HasForeignKey(c => c.VentaId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.Entity<CuentaPorCobrar>()
                .HasOne(c => c.Cliente)
                .WithMany(cl => cl.CuentasCobrar)
                .HasForeignKey(c => c.ClienteId)
                .OnDelete(DeleteBehavior.Restrict);

            // Evitar cascadas múltiples en CotizacionProveedor: no hacer cascade desde Solicitud
            builder.Entity<CotizacionProveedor>()
                .HasOne(c => c.Solicitud)
                .WithMany(s => s.Cotizaciones)
                .HasForeignKey(c => c.SolicitudId)
                .OnDelete(DeleteBehavior.Restrict);

            // TrasladoBodega: evitar ciclos de cascade con dos FK a Bodegas
            builder.Entity<TrasladoBodega>()
                .HasOne(t => t.BodegaOrigen)
                .WithMany()
                .HasForeignKey(t => t.BodegaOrigenId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.Entity<TrasladoBodega>()
                .HasOne(t => t.BodegaDestino)
                .WithMany()
                .HasForeignKey(t => t.BodegaDestinoId)
                .OnDelete(DeleteBehavior.Restrict);

            // CuentaPorPagar: evitar ciclos de cascade
            builder.Entity<CuentaPorPagar>()
                .HasOne(c => c.Proveedor)
                .WithMany()
                .HasForeignKey(c => c.ProveedorId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.Entity<CuentaPorPagar>()
                .HasOne(c => c.Compra)
                .WithMany()
                .HasForeignKey(c => c.CompraId)
                .OnDelete(DeleteBehavior.Restrict);

            // PagoProveedor
            builder.Entity<PagoProveedor>()
                .HasOne(p => p.Cuenta)
                .WithMany(c => c.Pagos)
                .HasForeignKey(p => p.CuentaId)
                .OnDelete(DeleteBehavior.Restrict);

            // Precisión decimal
            foreach (var property in builder.Model.GetEntityTypes()
                .SelectMany(e => e.GetProperties())
                .Where(p => p.ClrType == typeof(decimal) || p.ClrType == typeof(decimal?)))
            {
                property.SetPrecision(18);
                property.SetScale(4);
            }
        }
    }
}