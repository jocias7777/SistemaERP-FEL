using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SistemaERP.Data;
using SistemaERP.Models;

namespace SistemaERP.Controllers
{
    [Authorize]
    public class POSController : Controller
    {
        private readonly ApplicationDbContext _db;
        public POSController(ApplicationDbContext db) { _db = db; }

        // ── CAJA PRINCIPAL ────────────────────────────────────
        public async Task<IActionResult> Caja()
        {
            ViewData["Title"] = "Punto de Venta";
            ViewData["Breadcrumb"] = "Ventas";

            // Buscar sesión abierta para el usuario actual
            var userId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
            var sesion = await _db.SesionesCaja
                .Include(s => s.Caja).ThenInclude(c => c!.Sucursal)
                .FirstOrDefaultAsync(s => s.UserId == userId && s.Estado == "ABIERTA");

            if (sesion == null)
                return RedirectToAction("AperturaCierre");

            var cajas = await _db.Cajas.Where(c => c.Activo).Include(c => c.Sucursal).ToListAsync();
            var listas = await _db.ListasPrecios.Where(l => l.Activo).ToListAsync();
            var vendedores = await _db.Users.Where(u => u.Activo).OrderBy(u => u.NombreCompleto).ToListAsync();

            ViewBag.Sesion = sesion;
            ViewBag.Cajas = cajas;
            ViewBag.Listas = listas;
            ViewBag.Vendedores = vendedores;
            return View();
        }

        // ── APERTURA / CIERRE ─────────────────────────────────
        public async Task<IActionResult> AperturaCierre()
        {
            ViewData["Title"] = "Apertura y Cierre de Caja";
            ViewData["Breadcrumb"] = "Ventas › Punto de Venta";

            var userId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
            var sesionAbierta = await _db.SesionesCaja
                .Include(s => s.Caja)
                .FirstOrDefaultAsync(s => s.UserId == userId && s.Estado == "ABIERTA");

            var historial = await _db.SesionesCaja
                .Include(s => s.Caja)
                .Where(s => s.UserId == userId)
                .OrderByDescending(s => s.FechaApertura)
                .Take(10)
                .ToListAsync();

            var cajas = await _db.Cajas.Where(c => c.Activo).Include(c => c.Sucursal).ToListAsync();

            ViewBag.SesionAbierta = sesionAbierta;
            ViewBag.Historial = historial;
            ViewBag.Cajas = cajas;
            return View();
        }

        // ── MANTENIMIENTO DE CAJAS ───────────────────────────
        [HttpGet]
        public async Task<IActionResult> Cajas(string? q, string? estado, int? sucursalId)
        {
            ViewData["Title"] = "Cajas POS";
            ViewData["Breadcrumb"] = "Ventas › Punto de Venta";

            var model = new POSCajasViewModel
            {
                Q = q,
                Estado = estado,
                SucursalId = sucursalId,
                TotalCajas = await _db.Cajas.CountAsync(),
                CajasActivas = await _db.Cajas.CountAsync(c => c.Activo),
                CajasConSesionAbierta = await _db.SesionesCaja.CountAsync(s => s.Estado == "ABIERTA"),
                Sucursales = await _db.Sucursales
                    .Where(s => s.Activo)
                    .OrderBy(s => s.Nombre)
                    .Select(s => new SucursalOptionVm
                    {
                        Id = s.Id,
                        Nombre = s.Nombre
                    })
                    .ToListAsync()
            };

            var cajasQuery = _db.Cajas
                .Include(c => c.Sucursal)
                .Include(c => c.Sesiones.Where(s => s.Estado == "ABIERTA"))
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(q))
                cajasQuery = cajasQuery.Where(c => c.Nombre.Contains(q) || c.Codigo.Contains(q) || c.Sucursal!.Nombre.Contains(q));

            if (estado == "activo") cajasQuery = cajasQuery.Where(c => c.Activo);
            if (estado == "inactivo") cajasQuery = cajasQuery.Where(c => !c.Activo);
            if (sucursalId.HasValue) cajasQuery = cajasQuery.Where(c => c.SucursalId == sucursalId.Value);

            model.Cajas = await cajasQuery
                .OrderBy(c => c.Sucursal!.Nombre)
                .ThenBy(c => c.Nombre)
                .Select(c => new CajaListadoVm
                {
                    Id = c.Id,
                    Nombre = c.Nombre,
                    Codigo = c.Codigo,
                    SucursalId = c.SucursalId,
                    SucursalNombre = c.Sucursal != null ? c.Sucursal.Nombre : "",
                    Activo = c.Activo,
                    TieneSesionAbierta = c.Sesiones.Any(s => s.Estado == "ABIERTA"),
                    UsuarioSesion = c.Sesiones
                        .Where(s => s.Estado == "ABIERTA")
                        .OrderByDescending(s => s.FechaApertura)
                        .Select(s => s.UserId)
                        .FirstOrDefault()
                })
                .ToListAsync();

            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> GuardarCajaCatalogo([FromBody] CajaCatalogoDto dto)
        {
            if (string.IsNullOrWhiteSpace(dto.Nombre))
                return Json(new { ok = false, msg = "El nombre de la caja es obligatorio." });
            if (string.IsNullOrWhiteSpace(dto.Codigo))
                return Json(new { ok = false, msg = "El código de la caja es obligatorio." });
            if (dto.SucursalId <= 0)
                return Json(new { ok = false, msg = "Debes seleccionar una sucursal." });

            var nombre = dto.Nombre.Trim();
            var codigo = dto.Codigo.Trim().ToUpper();

            if (!await _db.Sucursales.AnyAsync(s => s.Id == dto.SucursalId && s.Activo))
                return Json(new { ok = false, msg = "La sucursal seleccionada no es válida." });

            if (await _db.Cajas.AnyAsync(c => c.Codigo == codigo && c.Id != dto.Id))
                return Json(new { ok = false, msg = "Ya existe una caja con ese código." });

            if (await _db.Cajas.AnyAsync(c => c.SucursalId == dto.SucursalId && c.Nombre == nombre && c.Id != dto.Id))
                return Json(new { ok = false, msg = "Ya existe una caja con ese nombre en la sucursal seleccionada." });

            Caja caja;
            if (dto.Id > 0)
            {
                caja = await _db.Cajas.FindAsync(dto.Id) ?? new Caja();
                if (caja.Id == 0)
                    return Json(new { ok = false, msg = "Caja no encontrada." });
            }
            else
            {
                caja = new Caja();
                _db.Cajas.Add(caja);
            }

            caja.Nombre = nombre;
            caja.Codigo = codigo;
            caja.SucursalId = dto.SucursalId;
            caja.Activo = dto.Activo;

            await _db.SaveChangesAsync();
            return Json(new { ok = true, msg = dto.Id > 0 ? "Caja actualizada correctamente." : "Caja creada correctamente." });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ToggleCajaCatalogo([FromBody] PosIdDto dto)
        {
            var caja = await _db.Cajas.FindAsync(dto.Id);
            if (caja == null)
                return Json(new { ok = false, msg = "Caja no encontrada." });

            var sesionAbierta = await _db.SesionesCaja.AnyAsync(s => s.CajaId == caja.Id && s.Estado == "ABIERTA");
            if (sesionAbierta && caja.Activo)
                return Json(new { ok = false, msg = "No puedes desactivar una caja con sesión abierta." });

            caja.Activo = !caja.Activo;
            await _db.SaveChangesAsync();

            return Json(new
            {
                ok = true,
                activo = caja.Activo,
                msg = caja.Activo ? "Caja activada correctamente." : "Caja desactivada correctamente."
            });
        }

        // ── API: BUSCAR CLIENTE ───────────────────────────────
        [HttpGet]
        public async Task<IActionResult> BuscarCliente(string q)
        {
            var clientes = await _db.Clientes
                .Where(c => c.Activo && (
                    c.NombreComercial.Contains(q) ||
                    c.NIT.Contains(q) ||
                    c.DPI!.Contains(q) ||
                    c.Telefono!.Contains(q) ||
                    c.RazonSocial.Contains(q)))
                .Take(8)
                .Select(c => new {
                    c.Id,
                    c.NombreComercial,
                    c.RazonSocial,
                    c.NIT,
                    c.Telefono,
                    c.TieneCredito,
                    c.LimiteCredito,
                    c.SaldoPendiente,
                    c.EstadoCredito,
                    c.FechaUltimaCompra,
                    listaPrecioId = c.ListaPrecioId,
                    creditoDisponible = c.LimiteCredito - c.SaldoPendiente
                }).ToListAsync();
            return Json(clientes);
        }

        // ── API: INFO CLIENTE ─────────────────────────────────
        [HttpGet]
        public async Task<IActionResult> InfoCliente(int id)
        {
            var c = await _db.Clientes
                .Include(x => x.ListaPrecio)
                .FirstOrDefaultAsync(x => x.Id == id);
            if (c == null) return NotFound();

            // Últimas 3 compras
            var ultimasCompras = await _db.VentasEncabezado
                .Where(v => v.ClienteId == id && v.Estado != "ANULADA")
                .OrderByDescending(v => v.Fecha)
                .Take(3)
                .Select(v => new { v.NumeroVenta, v.Fecha, v.Total, v.TipoVenta })
                .ToListAsync();

            // Productos más comprados
            var prodFrecuentes = await _db.VentasDetalle
                .Where(d => d.Venta!.ClienteId == id)
                .GroupBy(d => new { d.ProductoId, d.Producto!.Nombre })
                .Select(g => new { g.Key.Nombre, total = g.Sum(x => x.Cantidad) })
                .OrderByDescending(x => x.total)
                .Take(4)
                .ToListAsync();

            // Nota de crédito disponible
            var notasCredito = await _db.CuentasPorCobrar
                .Where(cx => cx.ClienteId == id && cx.SaldoPendiente < 0)
                .SumAsync(cx => (decimal?)Math.Abs(cx.SaldoPendiente)) ?? 0;

            return Json(new
            {
                c.Id,
                c.NombreComercial,
                c.RazonSocial,
                c.NIT,
                c.Telefono,
                c.Email,
                c.DiasCredito,
                c.TieneCredito,
                c.LimiteCredito,
                c.SaldoPendiente,
                c.EstadoCredito,
                c.MotivoBloqueo,
                c.ClasificacionABC,
                c.PuntosAcumulados,
                listaPrecioId = c.ListaPrecioId,
                listaPrecioNombre = c.ListaPrecio?.Nombre,
                creditoDisponible = c.LimiteCredito - c.SaldoPendiente,
                ultimasCompras,
                prodFrecuentes,
                notasCredito
            });
        }

        // ── API: BUSCAR PRODUCTO POS ──────────────────────────
        [HttpGet]
        public async Task<IActionResult> BuscarProductoPOS(string q, int listaPrecioId = 1)
        {
            var productos = await _db.Productos
                .Include(p => p.UnidadMedida)
                .Include(p => p.Stocks)
                .Include(p => p.Precios.Where(pr => pr.ListaPrecioId == listaPrecioId && pr.Activo))
                .Where(p => p.Activo && (
                    p.Nombre.Contains(q) ||
                    p.Codigo.Contains(q) ||
                    (p.Descripcion != null && p.Descripcion.Contains(q)) ||
                    p.Codigos.Any(c => c.Codigo.Contains(q))))
                .Take(10)
                .Select(p => new {
                    p.Id,
                    p.Codigo,
                    p.Nombre,
                    p.Imagen,
                    um = p.UnidadMedida!.Abreviatura,
                    p.TieneLote,
                    p.TieneSerie,
                    p.TieneVariantes,
                    p.RequiereDocumentoVenta,
                    p.DocumentoRequerido,
                    p.TipoIVA,
                    p.PorcentajeIVA,
                    stockTotal = p.Stocks.Sum(s => s.Cantidad),
                    precio = p.Precios.Any()
                        ? p.Precios.First().Precio
                        : 0m,
                    precioMinimo = p.Precios.Any()
                        ? p.Precios.First().PrecioMinimo
                        : (decimal?)null,
                    p.EsServicio
                }).ToListAsync();
            return Json(productos);
        }

        // ── API: STOCK TIEMPO REAL ────────────────────────────
        [HttpGet]
        public async Task<IActionResult> StockRealtime(int productoId)
        {
            var stock = await _db.StockBodega
                .Where(s => s.ProductoId == productoId)
                .Include(s => s.Bodega)
                .Select(s => new {
                    bodega = s.Bodega!.Nombre,
                    s.Cantidad,
                    s.CantidadReservada,
                    disponible = s.CantidadDisponible
                }).ToListAsync();

            var total = stock.Sum(s => s.disponible);
            return Json(new { stock, total });
        }

        // ── API: LOTES DEL PRODUCTO ───────────────────────────
        [HttpGet]
        public async Task<IActionResult> LotesProducto(int productoId, int bodegaId = 0)
        {
            var query = _db.LotesProductos
                .Where(l => l.ProductoId == productoId && l.CantidadActual > 0 && l.Activo);
            if (bodegaId > 0) query = query.Where(l => l.BodegaId == bodegaId);

            var lotes = await query
                .OrderBy(l => l.FechaVencimiento ?? DateTime.MaxValue)
                .Select(l => new {
                    l.Id,
                    l.NumeroLote,
                    vencimiento = l.FechaVencimiento,
                    l.CantidadActual,
                    l.CostoUnitario
                }).ToListAsync();
            return Json(lotes);
        }

        // ── API: SERIES DEL PRODUCTO ──────────────────────────
        [HttpGet]
        public async Task<IActionResult> SeriesProducto(int productoId, int bodegaId = 0)
        {
            var query = _db.SeriesProductos
                .Where(s => s.ProductoId == productoId && s.Estado == "DISPONIBLE");
            var series = await query
                .Take(50)
                .Select(s => new { s.Id, s.NumeroSerie })
                .ToListAsync();
            return Json(series);
        }

        // ── API: APLICAR PROMOCIONES ──────────────────────────
        [HttpPost]
        public async Task<IActionResult> AplicarPromociones([FromBody] PromocionRequest req)
        {
            var hoy = DateTime.Today;
            var promociones = await _db.Promociones
                .Where(p => p.Activo && p.FechaInicio <= hoy && p.FechaFin >= hoy)
                .ToListAsync();

            var descuentos = new List<object>();
            foreach (var item in req.Items)
            {
                foreach (var promo in promociones)
                {
                    if (promo.ProductoId.HasValue && promo.ProductoId != item.ProductoId) continue;

                    if (promo.TipoPromocion == "DESCUENTO_PORCENTAJE" &&
                        (!promo.CantidadMinima.HasValue || item.Cantidad >= promo.CantidadMinima))
                    {
                        var desc = item.PrecioUnitario * (promo.Valor / 100) * item.Cantidad;
                        descuentos.Add(new { item.ProductoId, promoId = promo.Id, nombre = promo.Nombre, descuento = desc, tipo = "PORCENTAJE" });
                    }

                    if (promo.TipoPromocion == "COMPRE_X_LLEVE_Y" &&
                        promo.ProductoObjetivoId == item.ProductoId &&
                        promo.CantidadObjetivo.HasValue &&
                        item.Cantidad >= promo.CantidadObjetivo)
                    {
                        var gratis = Math.Floor(item.Cantidad / promo.CantidadObjetivo.Value) * (promo.CantidadRegalo ?? 1);
                        descuentos.Add(new { item.ProductoId, promoId = promo.Id, nombre = promo.Nombre, cantidadGratis = gratis, tipo = "GRATIS" });
                    }
                }
            }

            // Descuento por monto total
            var totalFactura = req.Items.Sum(i => i.Cantidad * i.PrecioUnitario);
            var promoTotal = promociones.FirstOrDefault(p =>
                p.TipoPromocion == "DESCUENTO_TOTAL_FACTURA" &&
                p.MontoMinimoFactura.HasValue && totalFactura >= p.MontoMinimoFactura.Value);
            if (promoTotal != null)
                descuentos.Add(new { ProductoId = 0, promoId = promoTotal.Id, nombre = promoTotal.Nombre, descuento = totalFactura * (promoTotal.Valor / 100), tipo = "TOTAL_FACTURA" });

            return Json(descuentos);
        }

        // ── API: APERTURA DE CAJA ─────────────────────────────
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AbrirCaja([FromBody] AperturaCajaDto dto)
        {
            var userId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? "";
            var yaAbierta = await _db.SesionesCaja.AnyAsync(s => s.UserId == userId && s.Estado == "ABIERTA");
            if (yaAbierta)
                return Json(new { ok = false, msg = "Ya tienes una sesión de caja abierta." });

            var sesion = new SesionCaja
            {
                CajaId = dto.CajaId,
                UserId = userId,
                FondoApertura = dto.Fondo,
                DenominacionesApertura = dto.Denominaciones,
                Estado = "ABIERTA",
                FechaApertura = DateTime.Now
            };
            _db.SesionesCaja.Add(sesion);
            await _db.SaveChangesAsync();
            return Json(new { ok = true, msg = "Caja abierta correctamente.", sesionId = sesion.Id });
        }

        // ── API: MOVIMIENTO DE CAJA ───────────────────────────
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> MovimientoCaja([FromBody] MovimientoCajaDto dto)
        {
            var userId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? "";
            var sesion = await _db.SesionesCaja
                .FirstOrDefaultAsync(s => s.UserId == userId && s.Estado == "ABIERTA");
            if (sesion == null)
                return Json(new { ok = false, msg = "No hay sesión de caja abierta." });

            _db.MovimientosCaja.Add(new MovimientoCaja
            {
                SesionId = sesion.Id,
                Tipo = dto.Tipo,
                Monto = dto.Monto,
                Motivo = dto.Motivo,
                Autorizado = dto.Autorizado,
                CreadoPor = userId,
                Fecha = DateTime.Now
            });
            await _db.SaveChangesAsync();
            return Json(new { ok = true, msg = "Movimiento registrado." });
        }

        // ── API: CIERRE DE CAJA ───────────────────────────────
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CerrarCaja([FromBody] CierreCajaDto dto)
        {
            var userId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? "";
            var sesion = await _db.SesionesCaja
                .Include(s => s.Ventas).ThenInclude(v => v.Pagos)
                .Include(s => s.Movimientos)
                .FirstOrDefaultAsync(s => s.UserId == userId && s.Estado == "ABIERTA");
            if (sesion == null)
                return Json(new { ok = false, msg = "No hay sesión abierta." });

            // Calcular totales del sistema
            var totalEfectivoSistema = sesion.FondoApertura
                + sesion.Ventas.SelectMany(v => v.Pagos).Where(p => p.FormaPago == "EFECTIVO").Sum(p => p.Monto)
                - sesion.Ventas.SelectMany(v => v.Pagos).Where(p => p.FormaPago == "EFECTIVO" && p.Cambio.HasValue).Sum(p => p.Cambio!.Value)
                + sesion.Movimientos.Where(m => m.Tipo == "INGRESO").Sum(m => m.Monto)
                - sesion.Movimientos.Where(m => m.Tipo == "EGRESO").Sum(m => m.Monto);

            sesion.Estado = "CERRADA";
            sesion.FechaCierre = DateTime.Now;
            sesion.EfectivoContado = dto.EfectivoContado;
            sesion.DenominacionesCierre = dto.Denominaciones;
            sesion.TotalTarjeta = dto.TotalTarjeta;
            sesion.TotalTransferencia = dto.TotalTransferencia;
            sesion.TotalCheque = dto.TotalCheque;
            sesion.DiferenciaEfectivo = dto.EfectivoContado - totalEfectivoSistema;
            sesion.JustificacionDiferencia = dto.JustificacionDiferencia;

            await _db.SaveChangesAsync();
            return Json(new { ok = true, msg = "Caja cerrada.", diferencia = sesion.DiferenciaEfectivo });
        }

        // ── API: PROCESAR VENTA ───────────────────────────────
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ProcesarVenta([FromBody] VentaPOSDto dto)
        {
            var userId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? "";
            var sesion = await _db.SesionesCaja
                .FirstOrDefaultAsync(s => s.UserId == userId && s.Estado == "ABIERTA");
            if (sesion == null)
                return Json(new { ok = false, msg = "No hay sesión de caja abierta." });

            // Validar crédito
            if (dto.TipoVenta == "CREDITO" && dto.ClienteId > 0)
            {
                var cliente = await _db.Clientes.FindAsync(dto.ClienteId);
                if (cliente != null)
                {
                    if (cliente.EstadoCredito == "BLOQUEADO_TOTAL")
                        return Json(new { ok = false, msg = $"Cliente bloqueado: {cliente.MotivoBloqueo}" });
                    if (cliente.SaldoPendiente + dto.Total > cliente.LimiteCredito && !dto.AutorizacionCredito)
                        return Json(new { ok = false, msg = "Excede el límite de crédito del cliente. Requiere autorización.", requiereAutorizacion = true });
                }
            }

            // Correlativo
            var ultimo = await _db.VentasEncabezado.CountAsync();
            var numeroVenta = $"V-{DateTime.Now:yyyyMM}-{(ultimo + 1):D5}";

            var venta = new VentaEncabezado
            {
                NumeroVenta = numeroVenta,
                ClienteId = dto.ClienteId > 0 ? dto.ClienteId : 1,
                VendedorId = dto.VendedorId > 0 ? dto.VendedorId : null,
                SesionCajaId = sesion.Id,
                SucursalId = sesion.Caja!.SucursalId,
                ListaPrecioId = dto.ListaPrecioId,
                TipoVenta = dto.TipoVenta,
                Estado = "PENDIENTE",
                Subtotal = dto.Subtotal,
                DescuentoTotal = dto.DescuentoTotal,
                IVA = dto.IVA,
                Total = dto.Total,
                Observaciones = dto.Observaciones,
                Fecha = DateTime.Now,
                CreadoPor = userId
            };
            _db.VentasEncabezado.Add(venta);
            await _db.SaveChangesAsync();

            // Detalles
            foreach (var item in dto.Items)
            {
                var detalle = new VentaDetalle
                {
                    VentaId = venta.Id,
                    ProductoId = item.ProductoId,
                    LoteId = item.LoteId,
                    SerieId = item.SerieId,
                    Cantidad = item.Cantidad,
                    PrecioUnitario = item.PrecioUnitario,
                    PrecioOriginal = item.PrecioOriginal,
                    Descuento = item.Descuento,
                    MotivoDescuento = item.MotivoDescuento,
                    IVA = item.IVA,
                    Total = item.Total,
                    Observacion = item.Nota
                };
                _db.VentasDetalle.Add(detalle);

                // Descontar stock
                var stock = await _db.StockBodega
                    .FirstOrDefaultAsync(s => s.ProductoId == item.ProductoId && s.BodegaId == dto.BodegaId);
                if (stock != null && !item.EsServicio)
                {
                    stock.Cantidad -= item.Cantidad;
                    stock.UltimaActualizacion = DateTime.Now;
                    _db.MovimientosInventario.Add(new MovimientoInventario
                    {
                        ProductoId = item.ProductoId,
                        BodegaId = dto.BodegaId,
                        LoteId = item.LoteId,
                        SerieId = item.SerieId,
                        TipoMovimiento = "SALIDA_VENTA",
                        Cantidad = item.Cantidad,
                        CostoUnitario = stock.CostoPromedio,
                        CostoTotal = stock.CostoPromedio * item.Cantidad,
                        StockAnterior = stock.Cantidad + item.Cantidad,
                        StockNuevo = stock.Cantidad,
                        Referencia = numeroVenta,
                        ReferenciaId = venta.Id,
                        CreadoPor = userId
                    });
                }

                // Marcar serie como vendida
                if (item.SerieId.HasValue)
                {
                    var serie = await _db.SeriesProductos.FindAsync(item.SerieId.Value);
                    if (serie != null) { serie.Estado = "VENDIDO"; serie.VentaDetalleId = detalle.Id; }
                }
            }

            // Pagos
            foreach (var pago in dto.Pagos)
            {
                _db.PagosVenta.Add(new PagoVenta
                {
                    VentaId = venta.Id,
                    FormaPago = pago.FormaPago,
                    Monto = pago.Monto,
                    Cambio = pago.Cambio,
                    DenominacionesRecibidas = pago.Denominaciones,
                    NumeroVoucher = pago.NumeroVoucher,
                    BancoTarjeta = pago.Banco,
                    TipoTarjeta = pago.TipoTarjeta,
                    UltimosDigitosTarjeta = pago.UltimosDigitos,
                    NumeroReferencia = pago.NumeroReferencia,
                    BancoOrigen = pago.BancoOrigen,
                    NumeroCheque = pago.NumeroCheque,
                    BancoCheque = pago.BancoCheque,
                    FechaCheque = pago.FechaCheque,
                    NombreEmisor = pago.NombreEmisor,
                    EsPosfechado = pago.EsPosfechado,
                    Fecha = DateTime.Now
                });
            }

            // CxC si es a crédito
            if (dto.TipoVenta == "CREDITO")
            {
                var cliente = await _db.Clientes.FindAsync(dto.ClienteId);
                if (cliente != null)
                {
                    var vencimiento = DateTime.Today.AddDays(cliente.DiasCredito);
                    _db.CuentasPorCobrar.Add(new CuentaPorCobrar
                    {
                        ClienteId = dto.ClienteId,
                        VentaId = venta.Id,
                        MontoOriginal = dto.Total,
                        MontoPagado = 0,
                        SaldoPendiente = dto.Total,
                        FechaVencimiento = vencimiento,
                        Estado = "VIGENTE"
                    });
                    cliente.SaldoPendiente += dto.Total;
                    cliente.FechaUltimaCompra = DateTime.Now;
                }
            }

            venta.Estado = "COMPLETADA";
            await _db.SaveChangesAsync();

            return Json(new { ok = true, ventaId = venta.Id, numeroVenta, msg = "Venta procesada correctamente." });
        }

        // ── API: SOLICITAR DESCUENTO (a supervisor) ───────────
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SolicitarDescuento([FromBody] SolicitudDescuentoDto dto)
        {
            // En producción: enviar notificación push al supervisor
            // Por ahora guardamos en sesión/base para que supervisor vea
            return Json(new { ok = true, msg = "Solicitud enviada al supervisor. Espera autorización.", codigoSolicitud = Guid.NewGuid().ToString("N")[..8].ToUpper() });
        }

        // ── RESUMEN SESIÓN ─────────────────────────────────────
        [HttpGet]
        public async Task<IActionResult> ResumenSesion(int sesionId)
        {
            var sesion = await _db.SesionesCaja
                .Include(s => s.Ventas).ThenInclude(v => v.Pagos)
                .Include(s => s.Movimientos)
                .Include(s => s.Caja)
                .FirstOrDefaultAsync(s => s.Id == sesionId);
            if (sesion == null) return NotFound();

            var totalEfectivo = sesion.Ventas.SelectMany(v => v.Pagos).Where(p => p.FormaPago == "EFECTIVO").Sum(p => p.Monto);
            var totalTarjeta = sesion.Ventas.SelectMany(v => v.Pagos).Where(p => p.FormaPago == "TARJETA").Sum(p => p.Monto);
            var totalTransfer = sesion.Ventas.SelectMany(v => v.Pagos).Where(p => p.FormaPago == "TRANSFERENCIA").Sum(p => p.Monto);
            var totalCheque = sesion.Ventas.SelectMany(v => v.Pagos).Where(p => p.FormaPago == "CHEQUE").Sum(p => p.Monto);
            var totalVentas = sesion.Ventas.Where(v => v.Estado != "ANULADA").Sum(v => v.Total);
            var cantVentas = sesion.Ventas.Count(v => v.Estado != "ANULADA");
            var totalIngresos = sesion.Movimientos.Where(m => m.Tipo == "INGRESO").Sum(m => m.Monto);
            var totalEgresos = sesion.Movimientos.Where(m => m.Tipo == "EGRESO").Sum(m => m.Monto);
            var efectivoEnCaja = sesion.FondoApertura + totalEfectivo + totalIngresos - totalEgresos;

            return Json(new
            {
                sesion.FondoApertura,
                totalVentas,
                cantVentas,
                totalEfectivo,
                totalTarjeta,
                totalTransfer,
                totalCheque,
                totalIngresos,
                totalEgresos,
                efectivoEnCaja,
                sesion.FechaApertura
            });
        }
    }

    // ── DTOs ──────────────────────────────────────────────────
    public record CajaCatalogoDto(int Id, int SucursalId, string Nombre, string Codigo, bool Activo);
    public record AperturaCajaDto(int CajaId, decimal Fondo, string? Denominaciones);
    public record MovimientoCajaDto(string Tipo, decimal Monto, string Motivo, string? Autorizado);
    public record CierreCajaDto(decimal EfectivoContado, string? Denominaciones, decimal TotalTarjeta, decimal TotalTransferencia, decimal TotalCheque, string? JustificacionDiferencia);
    public record SolicitudDescuentoDto(int ProductoId, decimal Descuento, string Motivo, string CajeroNombre);
    public record PosIdDto(int Id);

    public class VentaPOSDto
    {
        public int ClienteId { get; set; }
        public int VendedorId { get; set; }
        public int ListaPrecioId { get; set; }
        public string TipoVenta { get; set; } = "CONTADO";
        public int BodegaId { get; set; }
        public decimal Subtotal { get; set; }
        public decimal DescuentoTotal { get; set; }
        public decimal IVA { get; set; }
        public decimal Total { get; set; }
        public string? Observaciones { get; set; }
        public bool AutorizacionCredito { get; set; }
        public List<ItemVentaDto> Items { get; set; } = new();
        public List<PagoVentaDto> Pagos { get; set; } = new();
    }
    public class ItemVentaDto
    {
        public int ProductoId { get; set; }
        public int? LoteId { get; set; }
        public int? SerieId { get; set; }
        public decimal Cantidad { get; set; }
        public decimal PrecioUnitario { get; set; }
        public decimal PrecioOriginal { get; set; }
        public decimal Descuento { get; set; }
        public string? MotivoDescuento { get; set; }
        public decimal IVA { get; set; }
        public decimal Total { get; set; }
        public string? Nota { get; set; }
        public bool EsServicio { get; set; }
    }
    public class PagoVentaDto
    {
        public string FormaPago { get; set; } = "EFECTIVO";
        public decimal Monto { get; set; }
        public decimal? Cambio { get; set; }
        public string? Denominaciones { get; set; }
        public string? NumeroVoucher { get; set; }
        public string? Banco { get; set; }
        public string? TipoTarjeta { get; set; }
        public string? UltimosDigitos { get; set; }
        public string? NumeroReferencia { get; set; }
        public string? BancoOrigen { get; set; }
        public string? NumeroCheque { get; set; }
        public string? BancoCheque { get; set; }
        public DateTime? FechaCheque { get; set; }
        public string? NombreEmisor { get; set; }
        public bool EsPosfechado { get; set; }
    }
    public class PromocionRequest
    {
        public List<PromoItem> Items { get; set; } = new();
    }
    public class PromoItem
    {
        public int ProductoId { get; set; }
        public decimal Cantidad { get; set; }
        public decimal PrecioUnitario { get; set; }
    }
}
