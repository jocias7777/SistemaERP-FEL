using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SistemaERP.Data;
using SistemaERP.Models;
using SistemaERP.Services;

namespace SistemaERP.Controllers
{
    [Authorize]
    public class ComprasController : Controller
    {
        private readonly ApplicationDbContext _db;
        private readonly ComprasService _svc;

        public ComprasController(ApplicationDbContext db, ComprasService svc)
        { _db = db; _svc = svc; }

        // ── LISTADO ÓRDENES ───────────────────────────────────
        public async Task<IActionResult> Index(string? q, string? estado, DateTime? desde, DateTime? hasta, int page = 1)
        {
            ViewData["Title"] = "Órdenes de Compra";
            ViewData["Breadcrumb"] = "Compras";

            desde ??= new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
            hasta ??= DateTime.Today;

            var query = _db.ComprasEncabezado
                .Include(c => c.Proveedor)
                .Where(c => c.FechaOrden.Date >= desde.Value.Date && c.FechaOrden.Date <= hasta.Value.Date)
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(q))
                query = query.Where(c => c.NumeroOrden.Contains(q) || c.Proveedor!.NombreComercial.Contains(q));
            if (!string.IsNullOrWhiteSpace(estado))
                query = query.Where(c => c.Estado == estado);

            int total = await query.CountAsync();
            int pageSize = 20;
            var ordenes = await query.OrderByDescending(c => c.FechaOrden)
                .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();

            var proveedores = await _db.Proveedores.Where(p => p.Activo).OrderBy(p => p.NombreComercial).ToListAsync();
            var bodegas = await _db.Bodegas.Where(b => b.Activo).ToListAsync();
            var productos = await _db.Productos.Where(p => p.Activo && !p.EsServicio)
                .Include(p => p.UnidadMedida).Take(200).ToListAsync();

            var kpis = new
            {
                pendAprobacion = await _db.ComprasEncabezado.CountAsync(c => c.Estado == "PENDIENTE_APROBACION"),
                aprobadas = await _db.ComprasEncabezado.CountAsync(c => c.Estado == "APROBADA"),
                atrasadas = await _db.ComprasEncabezado.CountAsync(c =>
                    c.Estado == "APROBADA" && c.FechaEntregaComprometida.HasValue &&
                    c.FechaEntregaComprometida.Value.Date < DateTime.Today),
                totalMes = await _db.ComprasEncabezado
                    .Where(c => c.FechaOrden >= desde && c.Estado != "ANULADA")
                    .SumAsync(c => (decimal?)c.Total) ?? 0
            };

            ViewBag.Ordenes = ordenes;
            ViewBag.Total = total;
            ViewBag.Page = page;
            ViewBag.PageSize = pageSize;
            ViewBag.Q = q;
            ViewBag.Estado = estado;
            ViewBag.Desde = desde.Value.ToString("yyyy-MM-dd");
            ViewBag.Hasta = hasta.Value.ToString("yyyy-MM-dd");
            ViewBag.Proveedores = proveedores;
            ViewBag.Bodegas = bodegas;
            ViewBag.Productos = productos;
            ViewBag.Kpis = kpis;
            return View();
        }

        // ── CREAR ORDEN DE COMPRA ─────────────────────────────
        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Crear([FromBody] CrearOCDto dto)
        {
            var numero = await _svc.GenerarNumeroOrdenAsync();
            var oc = new CompraEncabezado
            {
                NumeroOrden = numero,
                ProveedorId = dto.ProveedorId,
                SucursalId = 1,
                BodegaDestinoId = dto.BodegaDestinoId,
                RequisicionId = dto.RequisicionId,
                CotizacionId = dto.CotizacionId,
                Estado = "BORRADOR",
                TipoCompra = dto.TipoCompra,
                FechaOrden = DateTime.Now,
                FechaEntregaComprometida = dto.FechaEntrega,
                CondicionesPago = dto.CondicionesPago ?? "",
                Moneda = dto.Moneda ?? "GTQ",
                TipoCambio = dto.TipoCambio > 0 ? dto.TipoCambio : 1,
                Observaciones = dto.Observaciones,
                CreadoPor = User.Identity?.Name ?? ""
            };

            // Calcular totales
            decimal subtotal = 0, descuentoTotal = 0, ivaTotal = 0;
            foreach (var item in dto.Items)
            {
                var subtotalItem = item.Cantidad * item.PrecioUnitario;
                var descItem = subtotalItem * (item.PorcentajeDescuento / 100);
                var baseItem = subtotalItem - descItem;
                var ivaItem = item.AplicaIVA ? baseItem * 0.12m : 0;
                subtotal += subtotalItem;
                descuentoTotal += descItem;
                ivaTotal += ivaItem;
            }

            oc.Subtotal = subtotal;
            oc.DescuentoTotal = descuentoTotal;
            oc.IVA = ivaTotal;
            oc.Total = subtotal - descuentoTotal + ivaTotal;

            _db.ComprasEncabezado.Add(oc);
            await _db.SaveChangesAsync();

            foreach (var item in dto.Items)
            {
                var st = item.Cantidad * item.PrecioUnitario;
                var dc = st * (item.PorcentajeDescuento / 100);
                var bs = st - dc;
                _db.ComprasDetalle.Add(new CompraDetalle
                {
                    CompraId = oc.Id,
                    ProductoId = item.ProductoId,
                    Cantidad = item.Cantidad,
                    PrecioUnitario = item.PrecioUnitario,
                    Descuento = dc,
                    IVA = item.AplicaIVA ? bs * 0.12m : 0,
                    Total = bs + (item.AplicaIVA ? bs * 0.12m : 0),
                    CostoTotal = bs
                });
            }
            await _db.SaveChangesAsync();
            return Json(new { ok = true, msg = "Orden de compra creada.", id = oc.Id, numero });
        }

        // ── ENVIAR A APROBACIÓN ───────────────────────────────
        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> EnviarAprobacion([FromBody] IdDto dto)
        {
            var oc = await _db.ComprasEncabezado.FindAsync(dto.Id);
            if (oc == null) return Json(new { ok = false, msg = "No encontrada." });
            oc.Estado = "PENDIENTE_APROBACION";
            await _db.SaveChangesAsync();
            return Json(new { ok = true, msg = "Enviada a aprobación." });
        }

        // ── APROBAR ORDEN ─────────────────────────────────────
        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> AprobarOC([FromBody] AprobacionOCDto dto)
        {
            var oc = await _db.ComprasEncabezado.FindAsync(dto.Id);
            if (oc == null) return Json(new { ok = false, msg = "No encontrada." });
            oc.Estado = dto.Aprobado ? "APROBADA" : "ANULADA";
            oc.AprobadoPor = User.Identity?.Name;
            await _db.SaveChangesAsync();
            return Json(new { ok = true, msg = dto.Aprobado ? "Orden aprobada." : "Orden rechazada." });
        }

        // ── RECEPCIÓN PARCIAL/TOTAL ───────────────────────────
        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> RegistrarRecepcion([FromBody] RecepcionDto dto)
        {
            var oc = await _db.ComprasEncabezado
                .Include(c => c.Detalles)
                .FirstOrDefaultAsync(c => c.Id == dto.CompraId);
            if (oc == null) return Json(new { ok = false, msg = "Orden no encontrada." });

            bool hayDiferencias = false;
            foreach (var item in dto.Items)
            {
                var detalle = oc.Detalles.FirstOrDefault(d => d.ProductoId == item.ProductoId);
                if (detalle == null) continue;

                detalle.CantidadRecibida += item.CantidadRecibida;
                if (detalle.CantidadRecibida < detalle.Cantidad) hayDiferencias = true;

                // Si pasa control de calidad directo → ingresar al inventario
                if (!dto.RequiereCalidad)
                {
                    var bodegaId = dto.BodegaId > 0 ? dto.BodegaId : oc.BodegaDestinoId ?? 1;
                    var stock = await _db.StockBodega
                        .FirstOrDefaultAsync(s => s.ProductoId == item.ProductoId && s.BodegaId == bodegaId);

                    if (stock == null)
                    {
                        stock = new StockBodega { ProductoId = item.ProductoId, BodegaId = bodegaId };
                        _db.StockBodega.Add(stock);
                    }

                    stock.Cantidad += item.CantidadRecibida;
                    stock.UltimaActualizacion = DateTime.Now;
                    // Costo promedio ponderado
                    stock.CostoPromedio = stock.Cantidad > 0
                        ? ((stock.Cantidad - item.CantidadRecibida) * stock.CostoPromedio
                           + item.CantidadRecibida * detalle.PrecioUnitario) / stock.Cantidad
                        : detalle.PrecioUnitario;

                    _db.MovimientosInventario.Add(new MovimientoInventario
                    {
                        ProductoId = item.ProductoId,
                        BodegaId = bodegaId,
                        TipoMovimiento = "ENTRADA_COMPRA",
                        Cantidad = item.CantidadRecibida,
                        CostoUnitario = detalle.PrecioUnitario,
                        CostoTotal = item.CantidadRecibida * detalle.PrecioUnitario,
                        StockAnterior = stock.Cantidad - item.CantidadRecibida,
                        StockNuevo = stock.Cantidad,
                        Referencia = oc.NumeroOrden,
                        ReferenciaId = oc.Id,
                        CreadoPor = User.Identity?.Name ?? "",
                        Fecha = DateTime.Now
                    });

                    // Lote si aplica
                    if (!string.IsNullOrWhiteSpace(item.NumeroLote))
                    {
                        _db.LotesProductos.Add(new LoteProducto
                        {
                            ProductoId = item.ProductoId,
                            BodegaId = bodegaId,
                            NumeroLote = item.NumeroLote,
                            FechaVencimiento = item.FechaVencimiento,
                            FechaFabricacion = DateTime.Today,
                            CantidadInicial = item.CantidadRecibida,
                            CantidadActual = item.CantidadRecibida,
                            CostoUnitario = detalle.PrecioUnitario,
                            CompraDetalleId = detalle.Id,
                            Activo = true
                        });
                    }
                }
            }

            // Actualizar proveedor: ultima compra
            var prod2 = oc.Detalles.FirstOrDefault();
            if (prod2 != null)
            {
                var pp = await _db.ProductosProveedores
                    .FirstOrDefaultAsync(p => p.ProveedorId == oc.ProveedorId && p.ProductoId == prod2.ProductoId);
                if (pp != null) { pp.FechaUltimaCompra = DateTime.Now; }
            }

            bool completa = oc.Detalles.All(d => d.CantidadRecibida >= d.Cantidad);
            oc.Estado = dto.RequiereCalidad ? "RECEPCION_PARCIAL" : completa ? "RECIBIDA" : "RECEPCION_PARCIAL";
            oc.FechaRecepcion = DateTime.Now;

            await _db.SaveChangesAsync();
            return Json(new { ok = true, msg = completa ? "Recepción completa registrada." : "Recepción parcial registrada.", completa, hayDiferencias });
        }

        // ── INGRESAR FACTURA PROVEEDOR ────────────────────────
        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> IngresarFactura([FromBody] FacturaProveedorDto dto)
        {
            var oc = await _db.ComprasEncabezado.FindAsync(dto.CompraId);
            if (oc == null) return Json(new { ok = false, msg = "Orden no encontrada." });

            oc.NumeroFacturaProveedor = dto.NumeroFactura;
            oc.FechaFacturaProveedor = dto.FechaFactura;
            oc.Estado = "FACTURADA";

            // Crear CxP
            var proveedor = await _db.Proveedores.FindAsync(oc.ProveedorId);
            var vencimiento = dto.FechaFactura.AddDays(proveedor?.DiasCredito ?? 30);

            _db.CuentasPorPagar.Add(new CuentaPorPagar
            {
                ProveedorId = oc.ProveedorId,
                CompraId = oc.Id,
                MontoOriginal = dto.MontoFactura,
                MontoPagado = 0,
                SaldoPendiente = dto.MontoFactura,
                FechaVencimiento = vencimiento,
                Estado = "VIGENTE"
            });

            await _db.SaveChangesAsync();
            return Json(new { ok = true, msg = "Factura ingresada y CxP generada.", vencimiento = vencimiento.ToString("dd/MM/yyyy") });
        }

        // ── DETALLE OC ────────────────────────────────────────
        [HttpGet]
        public async Task<IActionResult> Detalle(int id)
        {
            var oc = await _db.ComprasEncabezado
                .Include(c => c.Proveedor)
                .Include(c => c.BodegaDestino)
                .Include(c => c.Detalles).ThenInclude(d => d.Producto).ThenInclude(p => p!.UnidadMedida)
                .FirstOrDefaultAsync(c => c.Id == id);
            if (oc == null) return NotFound();

            return Json(new
            {
                oc.Id,
                oc.NumeroOrden,
                oc.Estado,
                oc.TipoCompra,
                oc.Subtotal,
                oc.DescuentoTotal,
                oc.IVA,
                oc.Total,
                oc.Moneda,
                oc.TipoCambio,
                oc.CondicionesPago,
                oc.Observaciones,
                oc.NumeroFacturaProveedor,
                fechaOrden = oc.FechaOrden.ToString("dd/MM/yyyy"),
                fechaEntrega = oc.FechaEntregaComprometida?.ToString("dd/MM/yyyy"),
                fechaRecep = oc.FechaRecepcion?.ToString("dd/MM/yyyy"),
                proveedor = oc.Proveedor?.NombreComercial,
                bodega = oc.BodegaDestino?.Nombre,
                oc.CreadoPor,
                oc.AprobadoPor,
                detalles = oc.Detalles.Select(d => new {
                    d.ProductoId,
                    nombre = d.Producto?.Nombre,
                    codigo = d.Producto?.Codigo,
                    um = d.Producto?.UnidadMedida?.Abreviatura,
                    d.Cantidad,
                    d.CantidadRecibida,
                    pendiente = d.Cantidad - d.CantidadRecibida,
                    d.PrecioUnitario,
                    d.Descuento,
                    d.IVA,
                    d.Total,
                    d.NumeroLote,
                    d.FechaVencimiento,
                    d.CostoImportacion,
                    d.CostoTotal
                })
            });
        }
    }

    // DTOs Compras
    public class CrearOCDto
    {
        public int ProveedorId { get; set; }
        public int? BodegaDestinoId { get; set; }
        public int? RequisicionId { get; set; }
        public int? CotizacionId { get; set; }
        public string TipoCompra { get; set; } = "LOCAL";
        public DateTime? FechaEntrega { get; set; }
        public string? CondicionesPago { get; set; }
        public string? Moneda { get; set; }
        public decimal TipoCambio { get; set; } = 1;
        public string? Observaciones { get; set; }
        public List<ItemOCDto> Items { get; set; } = new();
    }
    public class ItemOCDto { public int ProductoId { get; set; } public decimal Cantidad { get; set; } public decimal PrecioUnitario { get; set; } public decimal PorcentajeDescuento { get; set; } public bool AplicaIVA { get; set; } = true; }
    public class AprobacionOCDto { public int Id { get; set; } public bool Aprobado { get; set; } public string? Motivo { get; set; } }
    public class RecepcionDto
    {
        public int CompraId { get; set; }
        public int BodegaId { get; set; }
        public bool RequiereCalidad { get; set; }
        public List<ItemRecepcionDto> Items { get; set; } = new();
    }
    public class ItemRecepcionDto { public int ProductoId { get; set; } public decimal CantidadRecibida { get; set; } public string? NumeroLote { get; set; } public DateTime? FechaVencimiento { get; set; } }
    public class FacturaProveedorDto { public int CompraId { get; set; } public string NumeroFactura { get; set; } = ""; public DateTime FechaFactura { get; set; } public decimal MontoFactura { get; set; } }
}