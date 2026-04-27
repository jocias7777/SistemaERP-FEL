using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SistemaERP.Data;
using SistemaERP.Models;

namespace SistemaERP.Controllers
{
    [Authorize]
    public class DespachoController : Controller
    {
        private readonly ApplicationDbContext _db;
        public DespachoController(ApplicationDbContext db) { _db = db; }

        // ── PEDIDOS ───────────────────────────────────────────
        public async Task<IActionResult> Pedidos(string? estado, DateTime? fecha, int page = 1)
        {
            ViewData["Title"] = "Pedidos y Despacho";
            ViewData["Breadcrumb"] = "Ventas";

            fecha ??= DateTime.Today;
            var query = _db.PedidosEncabezado
                .Include(p => p.Cliente)
                .Include(p => p.Detalles)
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(estado)) query = query.Where(p => p.Estado == estado);
            query = query.Where(p => p.Fecha.Date >= fecha.Value.AddDays(-7));

            int total = await query.CountAsync();
            int pageSize = 25;
            var pedidos = await query.OrderByDescending(p => p.Fecha)
                .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();

            var clientes = await _db.Clientes.Where(c => c.Activo).Take(200).ToListAsync();
            var productos = await _db.Productos.Where(p => p.Activo).Include(p => p.UnidadMedida).Take(200).ToListAsync();
            var listas = await _db.ListasPrecios.Where(l => l.Activo).ToListAsync();
            var vendedores = await _db.Users.Where(u => u.Activo).ToListAsync();
            var rutas = await _db.RutasEntrega.Where(r => r.Fecha.Date == DateTime.Today).ToListAsync();
            var bodegas = await _db.Bodegas.Where(b => b.Activo && b.TipoBodega == "PRINCIPAL").ToListAsync();

            var kpis = new
            {
                ingresados = await _db.PedidosEncabezado.CountAsync(p => p.Estado == "INGRESADO"),
                aprobados = await _db.PedidosEncabezado.CountAsync(p => p.Estado == "APROBADO"),
                enPreparacion = await _db.PedidosEncabezado.CountAsync(p => p.Estado == "EN_PREPARACION"),
                enRuta = await _db.PedidosEncabezado.CountAsync(p => p.Estado == "EN_RUTA"),
                entregados = await _db.PedidosEncabezado.CountAsync(p =>
                    p.Estado == "ENTREGADO" && p.Fecha.Date == DateTime.Today)
            };

            ViewBag.Pedidos = pedidos;
            ViewBag.Total = total;
            ViewBag.Page = page;
            ViewBag.PageSize = pageSize;
            ViewBag.Estado = estado;
            ViewBag.Fecha = fecha.Value.ToString("yyyy-MM-dd");
            ViewBag.Clientes = clientes;
            ViewBag.Productos = productos;
            ViewBag.Listas = listas;
            ViewBag.Vendedores = vendedores;
            ViewBag.Rutas = rutas;
            ViewBag.Bodegas = bodegas;
            ViewBag.Kpis = kpis;
            return View();
        }

        // ── CREAR PEDIDO ──────────────────────────────────────
        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> CrearPedido([FromBody] CrearPedidoDto dto)
        {
            var count = await _db.PedidosEncabezado.CountAsync();
            var numero = $"PED-{DateTime.Now:yyyyMM}-{(count + 1):D5}";

            decimal subtotal = 0, descTotal = 0, ivaTotal = 0;
            foreach (var item in dto.Items)
            {
                var base_ = item.Cantidad * item.PrecioUnitario;
                var desc_ = base_ * (item.PorcentajeDescuento / 100);
                var neto_ = base_ - desc_;
                subtotal += base_;
                descTotal += desc_;
                ivaTotal += neto_ * 0.12m;
            }

            var pedido = new PedidoEncabezado
            {
                NumeroPedido = numero,
                ClienteId = dto.ClienteId,
                VendedorId = dto.VendedorId > 0 ? dto.VendedorId : null,
                SucursalId = 1,
                Estado = "INGRESADO",
                Observaciones = dto.Observaciones,
                Subtotal = subtotal,
                DescuentoTotal = descTotal,
                IVA = ivaTotal,
                Total = subtotal - descTotal + ivaTotal,
                Fecha = DateTime.Now,
                FechaEntregaPromesa = dto.FechaEntregaPromesa,
                CreadoPor = User.Identity?.Name ?? ""
            };
            _db.PedidosEncabezado.Add(pedido);
            await _db.SaveChangesAsync();

            foreach (var item in dto.Items)
            {
                var bs = item.Cantidad * item.PrecioUnitario * (1 - item.PorcentajeDescuento / 100);
                _db.PedidosDetalle.Add(new PedidoDetalle
                {
                    PedidoId = pedido.Id,
                    ProductoId = item.ProductoId,
                    ListaPrecioId = dto.ListaPrecioId,
                    Cantidad = item.Cantidad,
                    PrecioUnitario = item.PrecioUnitario,
                    Descuento = item.Cantidad * item.PrecioUnitario * (item.PorcentajeDescuento / 100),
                    IVA = bs * 0.12m,
                    Total = bs + bs * 0.12m,
                    Observacion = item.Nota
                });
            }
            await _db.SaveChangesAsync();
            return Json(new { ok = true, msg = "Pedido creado.", id = pedido.Id, numero });
        }

        // ── APROBAR CRÉDITO DEL PEDIDO ────────────────────────
        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> AprobarCredito([FromBody] AprobacionCreditoPedDto dto)
        {
            var pedido = await _db.PedidosEncabezado
                .Include(p => p.Cliente)
                .FirstOrDefaultAsync(p => p.Id == dto.PedidoId);
            if (pedido == null) return Json(new { ok = false, msg = "Pedido no encontrado." });

            if (pedido.Cliente != null)
            {
                if (pedido.Cliente.EstadoCredito == "BLOQUEADO_TOTAL")
                    return Json(new { ok = false, msg = "Cliente bloqueado. No se puede aprobar." });
                if (dto.TipoVenta == "CREDITO" &&
                    pedido.Cliente.SaldoPendiente + pedido.Total > pedido.Cliente.LimiteCredito &&
                    !dto.AutorizacionEspecial)
                    return Json(new { ok = false, msg = "Excede el límite de crédito.", requiereAutorizacion = true });
            }

            pedido.Estado = "APROBADO";
            pedido.AprobadoCredito = User.Identity?.Name;
            await _db.SaveChangesAsync();
            return Json(new { ok = true, msg = "Crédito aprobado. Pedido listo para preparar." });
        }

        // ── CAMBIAR ESTADO PEDIDO ─────────────────────────────
        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> CambiarEstado([FromBody] CambioEstadoPedDto dto)
        {
            var pedido = await _db.PedidosEncabezado.FindAsync(dto.PedidoId);
            if (pedido == null) return Json(new { ok = false, msg = "No encontrado." });

            var transicionesValidas = new Dictionary<string, string[]>
            {
                ["INGRESADO"] = new[] { "APROBADO" },
                ["APROBADO"] = new[] { "EN_PREPARACION", "ANULADO" },
                ["EN_PREPARACION"] = new[] { "LISTO_DESPACHO" },
                ["LISTO_DESPACHO"] = new[] { "EN_RUTA" },
                ["EN_RUTA"] = new[] { "ENTREGADO", "NO_ENTREGADO" },
                ["ENTREGADO"] = new[] { "FACTURADO" }
            };

            if (!transicionesValidas.TryGetValue(pedido.Estado, out var validos) || !validos.Contains(dto.NuevoEstado))
                return Json(new { ok = false, msg = $"Transición inválida: {pedido.Estado} → {dto.NuevoEstado}" });

            pedido.Estado = dto.NuevoEstado;
            await _db.SaveChangesAsync();
            return Json(new { ok = true, msg = $"Pedido → {dto.NuevoEstado}" });
        }

        // ── GENERAR ORDEN DE DESPACHO ─────────────────────────
        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> GenerarOrdenDespacho([FromBody] GenerarDespachoDto dto)
        {
            var pedido = await _db.PedidosEncabezado
                .Include(p => p.Detalles).ThenInclude(d => d.Producto)
                .FirstOrDefaultAsync(p => p.Id == dto.PedidoId);

            if (pedido == null) return Json(new { ok = false, msg = "Pedido no encontrado." });
            if (pedido.Estado != "APROBADO") return Json(new { ok = false, msg = "El pedido debe estar aprobado." });

            var count = await _db.OrdenesDespacho.CountAsync();
            var numero = $"OD-{DateTime.Now:yyyyMM}-{(count + 1):D5}";

            var orden = new OrdenDespacho
            {
                NumeroOrden = numero,
                PedidoId = pedido.Id,
                BodegaId = dto.BodegaId,
                RutaId = dto.RutaId > 0 ? dto.RutaId : null,
                Estado = "PENDIENTE",
                Fecha = DateTime.Now
            };
            _db.OrdenesDespacho.Add(orden);
            await _db.SaveChangesAsync();

            // Calcular ruta de picking optimizada (zona → pasillo → estante → nivel)
            foreach (var det in pedido.Detalles)
            {
                var ubicacion = await _db.StockBodega
                    .Include(s => s.Ubicacion)
                    .Where(s => s.ProductoId == det.ProductoId && s.BodegaId == dto.BodegaId && s.CantidadDisponible > 0)
                    .OrderBy(s => s.Ubicacion != null ? s.Ubicacion.CodigoCompleto : "Z")
                    .FirstOrDefaultAsync();

                _db.OrdenesDespachoDetalle.Add(new OrdenDespachoDetalle
                {
                    OrdenId = orden.Id,
                    ProductoId = det.ProductoId,
                    UbicacionId = ubicacion?.UbicacionId,
                    CantidadSolicitada = det.Cantidad,
                    CantidadDespachada = 0,
                    Confirmado = false
                });

                // Reservar stock
                if (ubicacion != null)
                    ubicacion.CantidadReservada += det.Cantidad;
            }

            pedido.Estado = "EN_PREPARACION";
            await _db.SaveChangesAsync();
            return Json(new { ok = true, msg = $"Orden de despacho {numero} generada.", id = orden.Id, numero });
        }

        // ── CONFIRMAR ÍTEM DESPACHO ───────────────────────────
        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> ConfirmarItemDespacho([FromBody] ConfirmarItemDto dto)
        {
            var item = await _db.OrdenesDespachoDetalle.FindAsync(dto.DetalleId);
            if (item == null) return Json(new { ok = false, msg = "No encontrado." });

            item.CantidadDespachada = dto.Cantidad;
            item.Confirmado = true;

            if (dto.Cantidad < item.CantidadSolicitada)
            {
                // Notificar diferencia — en producción: WebSocket/SignalR
            }

            // Verificar si toda la orden está confirmada
            var orden = await _db.OrdenesDespacho
                .Include(o => o.Detalles)
                .FirstOrDefaultAsync(o => o.Id == item.OrdenId);

            bool completa = orden?.Detalles.All(d => d.Confirmado) ?? false;
            if (completa && orden != null)
                orden.Estado = "LISTO";

            await _db.SaveChangesAsync();
            return Json(new { ok = true, msg = "Ítem confirmado.", ordenCompleta = completa });
        }

        // ── CONFIRMAR ENTREGA ─────────────────────────────────
        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> ConfirmarEntrega([FromBody] ConfirmarEntregaDto dto)
        {
            var orden = await _db.OrdenesDespacho
                .Include(o => o.Detalles)
                .FirstOrDefaultAsync(o => o.Id == dto.OrdenId);

            if (orden == null) return Json(new { ok = false, msg = "Orden no encontrada." });

            orden.Estado = dto.Entregado ? "ENTREGADO" : "NO_ENTREGADO";
            orden.FechaEntrega = DateTime.Now;
            orden.EntregadoPor = User.Identity?.Name;
            orden.FirmaCliente = dto.FirmaBase64;

            if (!dto.Entregado)
            {
                orden.MotivoNoEntrega = dto.MotivoNoEntrega;
            }
            else
            {
                // Descontar stock del inventario oficialmente
                foreach (var det in orden.Detalles)
                {
                    var stock = await _db.StockBodega
                        .FirstOrDefaultAsync(s => s.ProductoId == det.ProductoId && s.BodegaId == orden.BodegaId);
                    if (stock != null)
                    {
                        stock.Cantidad -= det.CantidadDespachada;
                        stock.CantidadReservada -= det.CantidadSolicitada;
                        stock.CantidadReservada = Math.Max(0, stock.CantidadReservada);
                        stock.UltimaActualizacion = DateTime.Now;

                        _db.MovimientosInventario.Add(new MovimientoInventario
                        {
                            ProductoId = det.ProductoId,
                            BodegaId = orden.BodegaId,
                            TipoMovimiento = "SALIDA_VENTA",
                            Cantidad = det.CantidadDespachada,
                            CostoUnitario = stock.CostoPromedio,
                            CostoTotal = det.CantidadDespachada * stock.CostoPromedio,
                            StockAnterior = stock.Cantidad + det.CantidadDespachada,
                            StockNuevo = stock.Cantidad,
                            Referencia = orden.NumeroOrden,
                            ReferenciaId = orden.Id,
                            CreadoPor = User.Identity?.Name ?? "",
                            Fecha = DateTime.Now
                        });
                    }
                }
                if (orden.PedidoId.HasValue)
                {
                    var pedido = await _db.PedidosEncabezado.FindAsync(orden.PedidoId.Value);
                    if (pedido != null)
                        pedido.Estado = "ENTREGADO";
                }
            }
            await _db.SaveChangesAsync();
            return Json(new { ok = true, msg = dto.Entregado ? "Entrega confirmada." : "No entrega documentada." });
        }

        // ── RUTAS ─────────────────────────────────────────────
        public async Task<IActionResult> Rutas(DateTime? fecha)
        {
            ViewData["Title"] = "Rutas de Entrega";
            ViewData["Breadcrumb"] = "Ventas › Despacho";
            fecha ??= DateTime.Today;

            var rutas = await _db.RutasEntrega
                .Include(r => r.Despachos).ThenInclude(d => d.Venta).ThenInclude(v => v!.Cliente)
                .Where(r => r.Fecha.Date == fecha.Value.Date)
                .ToListAsync();

            ViewBag.Rutas = rutas;
            ViewBag.Fecha = fecha.Value.ToString("yyyy-MM-dd");
            return View();
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> CrearRuta([FromBody] CrearRutaDto dto)
        {
            var ruta = new RutaEntrega
            {
                Nombre = dto.Nombre,
                VehiculoId = dto.VehiculoId > 0 ? dto.VehiculoId : null,
                PilotoId = dto.PilotoId > 0 ? dto.PilotoId : null,
                Estado = "PLANIFICADA",
                Fecha = DateTime.Today
            };
            _db.RutasEntrega.Add(ruta);
            await _db.SaveChangesAsync();
            return Json(new { ok = true, msg = "Ruta creada.", id = ruta.Id });
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> AsignarPedidoRuta([FromBody] AsignarRutaDto dto)
        {
            var orden = await _db.OrdenesDespacho.FindAsync(dto.OrdenDespachoId);
            if (orden == null) return Json(new { ok = false, msg = "Orden no encontrada." });
            orden.RutaId = dto.RutaId;
            await _db.SaveChangesAsync();
            return Json(new { ok = true, msg = "Pedido asignado a ruta." });
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> LiquidarRuta([FromBody] LiquidarRutaDto dto)
        {
            var ruta = await _db.RutasEntrega
                .Include(r => r.Despachos)
                .FirstOrDefaultAsync(r => r.Id == dto.RutaId);

            if (ruta == null) return Json(new { ok = false, msg = "Ruta no encontrada." });
            ruta.Estado = "COMPLETADA";
            ruta.FechaLiquidacion = DateTime.Now;
            await _db.SaveChangesAsync();

            var entregados = ruta.Despachos.Count(d => d.Estado == "ENTREGADO");
            var noEntregados = ruta.Despachos.Count(d => d.Estado == "NO_ENTREGADO");

            return Json(new { ok = true, msg = $"Ruta liquidada. {entregados} entregados, {noEntregados} no entregados.", entregados, noEntregados });
        }

        // ── DETALLE PEDIDO ─────────────────────────────────────
        [HttpGet]
        public async Task<IActionResult> DetallePedido(int id)
        {
            var p = await _db.PedidosEncabezado
                .Include(x => x.Cliente)
                .Include(x => x.Detalles).ThenInclude(d => d.Producto).ThenInclude(p => p!.UnidadMedida)
                .Include(x => x.Ventas)
                .FirstOrDefaultAsync(x => x.Id == id);
            if (p == null) return NotFound();

            var ordenes = await _db.OrdenesDespacho
                .Include(o => o.Ruta)
                .Include(o => o.Detalles)
                .Where(o => o.PedidoId == id)
                .ToListAsync();

            return Json(new
            {
                p.Id,
                p.NumeroPedido,
                p.Estado,
                p.Subtotal,
                p.DescuentoTotal,
                p.IVA,
                p.Total,
                p.Observaciones,
                p.AprobadoCredito,
                fecha = p.Fecha.ToString("dd/MM/yyyy HH:mm"),
                fechaPromesa = p.FechaEntregaPromesa?.ToString("dd/MM/yyyy"),
                cliente = p.Cliente?.NombreComercial,
                nit = p.Cliente?.NIT,
                estadoCredito = p.Cliente?.EstadoCredito,
                detalles = p.Detalles.Select(d => new {
                    d.ProductoId,
                    nombre = d.Producto?.Nombre,
                    um = d.Producto?.UnidadMedida?.Abreviatura,
                    d.Cantidad,
                    d.PrecioUnitario,
                    d.Descuento,
                    d.Total,
                    d.Observacion
                }),
                ordenes = ordenes.Select(o => new {
                    o.Id,
                    o.NumeroOrden,
                    o.Estado,
                    ruta = o.Ruta?.Nombre,
                    o.FechaEntrega,
                    o.MotivoNoEntrega
                }),
                facturado = p.Ventas.Any()
            });
        }
    }

    // DTOs Despacho
    public class CrearPedidoDto
    {
        public int ClienteId { get; set; }
        public int VendedorId { get; set; }
        public int ListaPrecioId { get; set; }
        public string TipoVenta { get; set; } = "CREDITO";
        public string? Observaciones { get; set; }
        public DateTime? FechaEntregaPromesa { get; set; }
        public List<ItemPedidoDto> Items { get; set; } = new();
    }
    public class ItemPedidoDto { public int ProductoId { get; set; } public decimal Cantidad { get; set; } public decimal PrecioUnitario { get; set; } public decimal PorcentajeDescuento { get; set; } public string? Nota { get; set; } }
    public class AprobacionCreditoPedDto { public int PedidoId { get; set; } public bool AutorizacionEspecial { get; set; } public string TipoVenta { get; set; } = "CREDITO"; }
    public class CambioEstadoPedDto { public int PedidoId { get; set; } public string NuevoEstado { get; set; } = ""; }
    public class GenerarDespachoDto { public int PedidoId { get; set; } public int BodegaId { get; set; } public int RutaId { get; set; } }
    public class ConfirmarItemDto { public int DetalleId { get; set; } public decimal Cantidad { get; set; } }
    public class ConfirmarEntregaDto { public int OrdenId { get; set; } public bool Entregado { get; set; } public string? MotivoNoEntrega { get; set; } public string? FirmaBase64 { get; set; } }
    public class CrearRutaDto { public string Nombre { get; set; } = ""; public int VehiculoId { get; set; } public int PilotoId { get; set; } }
    public class AsignarRutaDto { public int OrdenDespachoId { get; set; } public int RutaId { get; set; } }
    public class LiquidarRutaDto { public int RutaId { get; set; } }
}
