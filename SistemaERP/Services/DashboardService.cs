using Microsoft.EntityFrameworkCore;
using SistemaERP.Data;

namespace SistemaERP.Services
{
    // ---- ViewModels ----
    public class DashboardVM
    {
        public KPIsFinancieros KPIs { get; set; } = new();
        public List<AlertaOperativa> Alertas { get; set; } = new();
        public List<AprobacionPendiente> Aprobaciones { get; set; } = new();
        public List<VentaResumenItem> VentasHoy { get; set; } = new();
        public List<ProductoStockBajoItem> StockBajo { get; set; } = new();
        public List<CxCVencidaItem> CxCVencidas { get; set; } = new();
        public List<OrdenCompraVencidaItem> OCSinRecibir { get; set; } = new();
    }

    public class KPIsFinancieros
    {
        public decimal VentasHoy { get; set; }
        public decimal VentasMes { get; set; }
        public decimal VentasMesAnterior { get; set; }
        public decimal PorcentajeCambioVentas { get; set; }
        public decimal CobrosHoy { get; set; }
        public decimal SaldoCajas { get; set; }
        public decimal TotalCxCPendiente { get; set; }
        public decimal TotalCxCVencida { get; set; }
        public int DiasCartera { get; set; }
        public decimal TotalCxPPendiente { get; set; }
        public decimal StockValorizado { get; set; }
        public int DiasInventario { get; set; }
        public int CotizacionesPorVencer { get; set; }
        public int PedidosPendientes { get; set; }
        public int DocumentosFELRechazados { get; set; }
        public int LotesPorVencer { get; set; }
        public int DevolucionesPendientes { get; set; }
    }

    public class AlertaOperativa
    {
        public string Tipo { get; set; } = ""; // danger, warning, info
        public string Icono { get; set; } = "";
        public string Titulo { get; set; } = "";
        public string Descripcion { get; set; } = "";
        public int Cantidad { get; set; }
        public string? UrlDetalle { get; set; }
    }

    public class AprobacionPendiente
    {
        public string Tipo { get; set; } = ""; // DESCUENTO, OC, CREDITO, REQUISICION, AJUSTE
        public string Icono { get; set; } = "";
        public string Descripcion { get; set; } = "";
        public string? Solicitante { get; set; }
        public decimal? Monto { get; set; }
        public DateTime Fecha { get; set; }
        public string? UrlAprobacion { get; set; }
        public int ReferenciaId { get; set; }
    }

    public class VentaResumenItem
    {
        public string Hora { get; set; } = "";
        public string NumeroVenta { get; set; } = "";
        public string Cliente { get; set; } = "";
        public string FormaPago { get; set; } = "";
        public decimal Total { get; set; }
        public string Estado { get; set; } = "";
    }

    public class ProductoStockBajoItem
    {
        public int Id { get; set; }
        public string Codigo { get; set; } = "";
        public string Nombre { get; set; } = "";
        public decimal StockActual { get; set; }
        public decimal StockMinimo { get; set; }
        public string Unidad { get; set; } = "";
        public bool TienePedidosPendientes { get; set; }
    }

    public class CxCVencidaItem
    {
        public string Cliente { get; set; } = "";
        public decimal Monto { get; set; }
        public int DiasVencida { get; set; }
    }

    public class OrdenCompraVencidaItem
    {
        public string NumeroOrden { get; set; } = "";
        public string Proveedor { get; set; } = "";
        public DateTime FechaComprometida { get; set; }
        public int DiasRetraso { get; set; }
        public decimal Total { get; set; }
    }

    // ---- Service ----
    public class DashboardService
    {
        private readonly ApplicationDbContext _db;
        public DashboardService(ApplicationDbContext db) { _db = db; }

        public async Task<DashboardVM> ObtenerDashboardAsync()
        {
            var hoy = DateTime.Today;
            var inicioMes = new DateTime(hoy.Year, hoy.Month, 1);
            var inicioMesAnterior = inicioMes.AddMonths(-1);
            var finMesAnterior = inicioMes.AddDays(-1);
            var en30Dias = hoy.AddDays(30);
            var en7Dias = hoy.AddDays(7);

            var vm = new DashboardVM();

            // ---- KPIs ----
            var ventasHoy = await _db.VentasEncabezado
                .Where(v => v.Fecha.Date == hoy && v.Estado != "ANULADA")
                .SumAsync(v => (decimal?)v.Total) ?? 0;

            var ventasMes = await _db.VentasEncabezado
                .Where(v => v.Fecha >= inicioMes && v.Estado != "ANULADA")
                .SumAsync(v => (decimal?)v.Total) ?? 0;

            var ventasMesAnt = await _db.VentasEncabezado
                .Where(v => v.Fecha >= inicioMesAnterior && v.Fecha <= finMesAnterior && v.Estado != "ANULADA")
                .SumAsync(v => (decimal?)v.Total) ?? 0;

            var cobrosHoy = await _db.AbonosCuentas
                .Where(a => a.Fecha.Date == hoy && a.Estado == "APLICADO")
                .SumAsync(a => (decimal?)a.Monto) ?? 0;

            var saldoCajas = await _db.SesionesCaja
                .Where(s => s.Estado == "ABIERTA")
                .SumAsync(s => (decimal?)s.FondoApertura) ?? 0;

            var cxcTotal = await _db.CuentasPorCobrar
                .Where(c => c.Estado == "VIGENTE" || c.Estado == "VENCIDA")
                .SumAsync(c => (decimal?)c.SaldoPendiente) ?? 0;

            var cxcVencida = await _db.CuentasPorCobrar
                .Where(c => c.Estado == "VENCIDA")
                .SumAsync(c => (decimal?)c.SaldoPendiente) ?? 0;

            var cxpTotal = await _db.CuentasPorPagar
                .Where(c => c.Estado == "VIGENTE" || c.Estado == "VENCIDA")
                .SumAsync(c => (decimal?)c.SaldoPendiente) ?? 0;

            var stockVal = await _db.StockBodega
                .SumAsync(s => (decimal?)(s.Cantidad * s.CostoPromedio)) ?? 0;

            int diasCartera = 0;
            if (ventasMes > 0)
                diasCartera = (int)Math.Round(cxcTotal / (ventasMes / 30));

            int diasInventario = 0;
            var costoVentasMes = await _db.VentasDetalle
                .Where(d => d.Venta!.Fecha >= inicioMes && d.Venta.Estado != "ANULADA")
                .SumAsync(d => (decimal?)(d.Cantidad * d.PrecioUnitario)) ?? 0;
            if (costoVentasMes > 0)
                diasInventario = (int)Math.Round(stockVal / (costoVentasMes / 30));

            var felRechazados = await _db.DocumentosFEL
                .CountAsync(d => d.Estado == "RECHAZADO");

            var lotesPorVencer = await _db.LotesProductos
                .CountAsync(l => l.FechaVencimiento.HasValue && l.FechaVencimiento.Value <= en30Dias
                                 && l.CantidadActual > 0 && l.Activo);

            var devPendientes = await _db.Devoluciones
                .CountAsync(d => d.Estado == "PENDIENTE");

            var pedPendientes = await _db.PedidosEncabezado
                .CountAsync(p => p.Estado == "INGRESADO" || p.Estado == "APROBADO");

            var cotVencer = await _db.VentasEncabezado
                .CountAsync(v => v.Estado == "PENDIENTE" && v.Fecha <= hoy.AddDays(-3));

            var pctCambio = ventasMesAnt > 0
                ? Math.Round((ventasMes - ventasMesAnt) / ventasMesAnt * 100, 1)
                : 0;

            vm.KPIs = new KPIsFinancieros
            {
                VentasHoy = ventasHoy,
                VentasMes = ventasMes,
                VentasMesAnterior = ventasMesAnt,
                PorcentajeCambioVentas = pctCambio,
                CobrosHoy = cobrosHoy,
                SaldoCajas = saldoCajas,
                TotalCxCPendiente = cxcTotal,
                TotalCxCVencida = cxcVencida,
                DiasCartera = diasCartera,
                TotalCxPPendiente = cxpTotal,
                StockValorizado = stockVal,
                DiasInventario = diasInventario,
                CotizacionesPorVencer = cotVencer,
                PedidosPendientes = pedPendientes,
                DocumentosFELRechazados = felRechazados,
                LotesPorVencer = lotesPorVencer,
                DevolucionesPendientes = devPendientes
            };

            // ---- Alertas ----
            var alertas = new List<AlertaOperativa>();

            if (felRechazados > 0)
                alertas.Add(new AlertaOperativa { Tipo = "danger", Icono = "receipt-x", Titulo = "Documentos FEL rechazados", Descripcion = $"{felRechazados} documento(s) rechazados por el SAT sin gestionar.", Cantidad = felRechazados, UrlDetalle = "/Facturacion?estado=RECHAZADO" });

            if (lotesPorVencer > 0)
                alertas.Add(new AlertaOperativa { Tipo = "warning", Icono = "calendar-x", Titulo = "Lotes próximos a vencer", Descripcion = $"{lotesPorVencer} lote(s) vencen en los próximos 30 días y tienen stock disponible.", Cantidad = lotesPorVencer, UrlDetalle = "/Bodegas/Lotes?filtro=proximos-vencer" });

            if (cxcVencida > 0)
                alertas.Add(new AlertaOperativa { Tipo = "danger", Icono = "wallet2", Titulo = "Cartera vencida", Descripcion = $"Q {cxcVencida:N2} en cuentas vencidas por cobrar.", Cantidad = 0, UrlDetalle = "/CuentasCobrar?estado=VENCIDA" });

            if (devPendientes > 0)
                alertas.Add(new AlertaOperativa { Tipo = "warning", Icono = "arrow-return-left", Titulo = "Devoluciones pendientes", Descripcion = $"{devPendientes} devolución(es) pendiente(s) de procesar.", Cantidad = devPendientes, UrlDetalle = "/Devoluciones?estado=PENDIENTE" });

            var ocVencidas = await _db.ComprasEncabezado
                .CountAsync(c => c.Estado == "APROBADA" && c.FechaEntregaComprometida.HasValue
                                 && c.FechaEntregaComprometida.Value.Date < hoy);
            if (ocVencidas > 0)
                alertas.Add(new AlertaOperativa { Tipo = "warning", Icono = "bag-x", Titulo = "Órdenes de compra atrasadas", Descripcion = $"{ocVencidas} orden(es) de compra con fecha de entrega vencida sin recibir.", Cantidad = ocVencidas, UrlDetalle = "/Compras?estado=atrasadas" });

            var chequesProximos = await _db.AbonosCuentas
                .CountAsync(a => a.EsPosfechado && a.FechaCheque.HasValue
                                 && a.FechaCheque.Value.Date <= en7Dias && a.Estado == "APLICADO");
            if (chequesProximos > 0)
                alertas.Add(new AlertaOperativa { Tipo = "info", Icono = "bank", Titulo = "Cheques próximos a depositar", Descripcion = $"{chequesProximos} cheque(s) posfechado(s) para depositar en los próximos 7 días.", Cantidad = chequesProximos, UrlDetalle = "/CuentasCobrar/Cheques" });

            vm.Alertas = alertas;

            // ---- Aprobaciones pendientes ----
            var aprobaciones = new List<AprobacionPendiente>();

            var reqPendientes = await _db.Requisiciones
                .Where(r => r.Estado == "PENDIENTE")
                .Take(5)
                .Select(r => new AprobacionPendiente
                {
                    Tipo = "REQUISICION",
                    Icono = "list-check",
                    Descripcion = $"Requisición #{r.NumeroRequisicion}",
                    Solicitante = r.CreadoPor,
                    Fecha = r.Fecha,
                    UrlAprobacion = $"/Requisiciones/Detalle/{r.Id}",
                    ReferenciaId = r.Id
                }).ToListAsync();
            aprobaciones.AddRange(reqPendientes);

            var ocPendAprobacion = await _db.ComprasEncabezado
                .Where(c => c.Estado == "PENDIENTE_APROBACION")
                .Take(5)
                .Select(c => new AprobacionPendiente
                {
                    Tipo = "OC",
                    Icono = "bag-check",
                    Descripcion = $"Orden de Compra #{c.NumeroOrden}",
                    Solicitante = c.CreadoPor,
                    Monto = c.Total,
                    Fecha = c.FechaOrden,
                    UrlAprobacion = $"/Compras/Detalle/{c.Id}",
                    ReferenciaId = c.Id
                }).ToListAsync();
            aprobaciones.AddRange(ocPendAprobacion);

            var credPendientes = await _db.SolicitudesCredito
                .Where(s => s.Estado == "PENDIENTE")
                .Include(s => s.Cliente)
                .Take(5)
                .Select(s => new AprobacionPendiente
                {
                    Tipo = "CREDITO",
                    Icono = "credit-card",
                    Descripcion = $"Crédito: {s.Cliente!.NombreComercial}",
                    Monto = s.MontoSolicitado,
                    Fecha = s.Fecha,
                    UrlAprobacion = $"/Clientes/Credito/{s.Id}",
                    ReferenciaId = s.Id
                }).ToListAsync();
            aprobaciones.AddRange(credPendientes);

            vm.Aprobaciones = aprobaciones.OrderByDescending(a => a.Fecha).Take(10).ToList();

            // ---- Ventas de hoy ----
            vm.VentasHoy = await _db.VentasEncabezado
                .Where(v => v.Fecha.Date == hoy)
                .Include(v => v.Cliente)
                .Include(v => v.Pagos)
                .OrderByDescending(v => v.Fecha)
                .Take(10)
                .Select(v => new VentaResumenItem
                {
                    Hora = v.Fecha.ToString("HH:mm"),
                    NumeroVenta = v.NumeroVenta,
                    Cliente = v.Cliente != null ? v.Cliente.NombreComercial : "Consumidor Final",
                    FormaPago = v.Pagos.Any() ? v.Pagos.First().FormaPago : "—",
                    Total = v.Total,
                    Estado = v.Estado
                }).ToListAsync();

            // ---- Stock bajo ----
            vm.StockBajo = await _db.StockBodega
                .Include(s => s.Producto).ThenInclude(p => p!.UnidadMedida)
                .Where(s => s.Producto != null && s.Cantidad <= s.Producto.StockMinimo && s.Producto.Activo)
                .Take(10)
                .Select(s => new ProductoStockBajoItem
                {
                    Id = s.ProductoId,
                    Codigo = s.Producto!.Codigo,
                    Nombre = s.Producto.Nombre,
                    StockActual = s.Cantidad,
                    StockMinimo = s.Producto.StockMinimo,
                    Unidad = s.Producto.UnidadMedida != null ? s.Producto.UnidadMedida.Abreviatura : ""
                }).ToListAsync();

            // ---- CxC vencidas top 5 ----
            vm.CxCVencidas = await _db.CuentasPorCobrar
                .Where(c => c.Estado == "VENCIDA")
                .Include(c => c.Cliente)
                .OrderByDescending(c => c.SaldoPendiente)
                .Take(5)
                .Select(c => new CxCVencidaItem
                {
                    Cliente = c.Cliente!.NombreComercial,
                    Monto = c.SaldoPendiente,
                    DiasVencida = c.DiasVencida
                }).ToListAsync();

            // ---- OC atrasadas ----
            vm.OCSinRecibir = await _db.ComprasEncabezado
                .Where(c => c.Estado == "APROBADA" && c.FechaEntregaComprometida.HasValue
                            && c.FechaEntregaComprometida.Value.Date < hoy)
                .Include(c => c.Proveedor)
                .Take(5)
                .Select(c => new OrdenCompraVencidaItem
                {
                    NumeroOrden = c.NumeroOrden,
                    Proveedor = c.Proveedor!.NombreComercial,
                    FechaComprometida = c.FechaEntregaComprometida!.Value,
                    DiasRetraso = (int)(DateTime.Today - c.FechaEntregaComprometida.Value.Date).TotalDays,
                    Total = c.Total
                }).ToListAsync();

            return vm;
        }
    }
}