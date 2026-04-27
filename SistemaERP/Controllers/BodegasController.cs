using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SistemaERP.Data;
using SistemaERP.Models;

namespace SistemaERP.Controllers
{
    [Authorize]
    public class BodegasController : Controller
    {
        private readonly ApplicationDbContext _db;
        public BodegasController(ApplicationDbContext db) { _db = db; }

        // ── LISTADO BODEGAS ───────────────────────────────────
        public async Task<IActionResult> Index()
        {
            ViewData["Title"] = "Bodegas";
            ViewData["Breadcrumb"] = "Inventario";

            var bodegas = await _db.Bodegas
                .Include(b => b.Sucursal)
                .Include(b => b.Ubicaciones)
                .OrderBy(b => b.Nombre)
                .ToListAsync();

            var stockPorBodega = await _db.StockBodega
                .GroupBy(s => s.BodegaId)
                .Select(g => new { BodegaId = g.Key, TotalProductos = g.Count(), ValorTotal = g.Sum(s => s.Cantidad * s.CostoPromedio) })
                .ToListAsync();

            var sucursales = await _db.Sucursales.Where(s => s.Activo).ToListAsync();

            ViewBag.Bodegas = bodegas;
            ViewBag.StockPorBodega = stockPorBodega;
            ViewBag.Sucursales = sucursales;
            return View();
        }

        // ── CRUD BODEGA ───────────────────────────────────────
        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Crear([FromBody] BodegaDto dto)
        {
            if (await _db.Bodegas.AnyAsync(b => b.Codigo == dto.Codigo))
                return Json(new { ok = false, msg = "El código ya existe." });

            var b = new Bodega
            {
                SucursalId = dto.SucursalId,
                Nombre = dto.Nombre.Trim(),
                Codigo = dto.Codigo.Trim().ToUpper(),
                TipoBodega = dto.TipoBodega,
                EsVirtual = dto.EsVirtual,
                Activo = true
            };
            _db.Bodegas.Add(b);
            await _db.SaveChangesAsync();
            return Json(new { ok = true, msg = "Bodega creada.", id = b.Id });
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Editar([FromBody] BodegaEditDto dto)
        {
            var b = await _db.Bodegas.FindAsync(dto.Id);
            if (b == null) return Json(new { ok = false, msg = "No encontrada." });
            b.Nombre = dto.Nombre.Trim();
            b.TipoBodega = dto.TipoBodega;
            b.EsVirtual = dto.EsVirtual;
            await _db.SaveChangesAsync();
            return Json(new { ok = true, msg = "Bodega actualizada." });
        }

        // ── UBICACIONES ───────────────────────────────────────
        [HttpGet]
        public async Task<IActionResult> Ubicaciones(int bodegaId)
        {
            var ubs = await _db.UbicacionesBodega
                .Where(u => u.BodegaId == bodegaId && u.Activo)
                .OrderBy(u => u.Zona).ThenBy(u => u.Pasillo).ThenBy(u => u.Estante).ThenBy(u => u.Nivel)
                .Select(u => new {
                    u.Id,
                    u.Zona,
                    u.Pasillo,
                    u.Estante,
                    u.Nivel,
                    u.Posicion,
                    u.CodigoCompleto,
                    u.Activo,
                    productos = _db.StockBodega
                        .Where(s => s.UbicacionId == u.Id && s.Cantidad > 0)
                        .Count()
                }).ToListAsync();
            return Json(ubs);
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> CrearUbicacion([FromBody] UbicacionDto dto)
        {
            var codigo = BuildCodigoUbicacion(dto);
            if (await _db.UbicacionesBodega.AnyAsync(u => u.BodegaId == dto.BodegaId && u.CodigoCompleto == codigo))
                return Json(new { ok = false, msg = "La ubicación ya existe." });

            var u = new UbicacionBodega
            {
                BodegaId = dto.BodegaId,
                Zona = dto.Zona.Trim().ToUpper(),
                Pasillo = dto.Pasillo?.Trim().ToUpper(),
                Estante = dto.Estante?.Trim().ToUpper(),
                Nivel = dto.Nivel?.Trim().ToUpper(),
                Posicion = dto.Posicion?.Trim().ToUpper(),
                CodigoCompleto = codigo,
                Activo = true
            };
            _db.UbicacionesBodega.Add(u);
            await _db.SaveChangesAsync();
            return Json(new { ok = true, msg = "Ubicación creada.", id = u.Id, codigo });
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> EliminarUbicacion([FromBody] IdDto dto)
        {
            var u = await _db.UbicacionesBodega.FindAsync(dto.Id);
            if (u == null) return Json(new { ok = false, msg = "No encontrada." });
            bool tieneStock = await _db.StockBodega.AnyAsync(s => s.UbicacionId == dto.Id && s.Cantidad > 0);
            if (tieneStock) return Json(new { ok = false, msg = "La ubicación tiene stock asignado. Mueve el stock antes de eliminarla." });
            u.Activo = false;
            await _db.SaveChangesAsync();
            return Json(new { ok = true, msg = "Ubicación eliminada." });
        }

        // ── ASIGNAR UBICACIÓN A PRODUCTO ──────────────────────
        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> AsignarUbicacion([FromBody] AsignarUbicacionDto dto)
        {
            var stock = await _db.StockBodega
                .FirstOrDefaultAsync(s => s.ProductoId == dto.ProductoId && s.BodegaId == dto.BodegaId);
            if (stock == null) return Json(new { ok = false, msg = "El producto no tiene stock en esta bodega." });
            stock.UbicacionId = dto.UbicacionId;
            await _db.SaveChangesAsync();
            return Json(new { ok = true, msg = "Ubicación asignada." });
        }

        // ── STOCK POR BODEGA ──────────────────────────────────
        [HttpGet]
        public async Task<IActionResult> Stock(int bodegaId, string? q, int page = 1)
        {
            int pageSize = 30;
            var query = _db.StockBodega
                .Include(s => s.Producto).ThenInclude(p => p!.UnidadMedida)
                .Include(s => s.Ubicacion)
                .Where(s => s.BodegaId == bodegaId);

            if (!string.IsNullOrWhiteSpace(q))
                query = query.Where(s => s.Producto!.Nombre.Contains(q) || s.Producto.Codigo.Contains(q));

            int total = await query.CountAsync();
            var stock = await query
                .OrderBy(s => s.Ubicacion != null ? s.Ubicacion.Zona : "Z")
                .ThenBy(s => s.Producto!.Nombre)
                .Skip((page - 1) * pageSize).Take(pageSize)
                .Select(s => new {
                    s.ProductoId,
                    codigo = s.Producto!.Codigo,
                    nombre = s.Producto.Nombre,
                    um = s.Producto.UnidadMedida!.Abreviatura,
                    s.Cantidad,
                    s.CantidadReservada,
                    disponible = s.CantidadDisponible,
                    s.CostoPromedio,
                    ubicacion = s.Ubicacion != null ? s.Ubicacion.CodigoCompleto : "Sin ubicación",
                    valorTotal = s.Cantidad * s.CostoPromedio,
                    stockMinimo = s.Producto.StockMinimo,
                    bajominimo = s.Cantidad <= s.Producto.StockMinimo
                }).ToListAsync();

            return Json(new { stock, total, page, pageSize });
        }

        // ── HISTORIAL MOVIMIENTOS ─────────────────────────────
        [HttpGet]
        public async Task<IActionResult> Movimientos(int bodegaId, int? productoId, int page = 1)
        {
            int pageSize = 30;
            var query = _db.MovimientosInventario
                .Include(m => m.Producto)
                .Where(m => m.BodegaId == bodegaId);
            if (productoId.HasValue) query = query.Where(m => m.ProductoId == productoId.Value);

            int total = await query.CountAsync();
            var movs = await query.OrderByDescending(m => m.Fecha)
                .Skip((page - 1) * pageSize).Take(pageSize)
                .Select(m => new {
                    m.Id,
                    m.TipoMovimiento,
                    m.Cantidad,
                    m.CostoUnitario,
                    m.CostoTotal,
                    m.StockAnterior,
                    m.StockNuevo,
                    m.Referencia,
                    m.Observacion,
                    m.CreadoPor,
                    fecha = m.Fecha.ToString("dd/MM/yyyy HH:mm"),
                    producto = m.Producto!.Nombre,
                    codigo = m.Producto.Codigo
                }).ToListAsync();

            return Json(new { movimientos = movs, total, page, pageSize });
        }

        // ── INVENTARIO FÍSICO ─────────────────────────────────
        [HttpGet]
        public async Task<IActionResult> InventariosFisicos(int bodegaId)
        {
            var lista = await _db.InventariosFisicos
                .Where(i => i.BodegaId == bodegaId)
                .OrderByDescending(i => i.FechaInicio)
                .Take(20)
                .Select(i => new {
                    i.Id,
                    i.Estado,
                    i.CreadoPor,
                    i.AprobadoPor,
                    fechaInicio = i.FechaInicio.ToString("dd/MM/yyyy HH:mm"),
                    fechaCierre = i.FechaCierre.HasValue ? i.FechaCierre.Value.ToString("dd/MM/yyyy HH:mm") : null,
                    totalProductos = i.Detalles.Count,
                    conDiferencias = i.Detalles.Count(d => d.Diferencia.HasValue && d.Diferencia != 0)
                }).ToListAsync();
            return Json(lista);
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> IniciarInventarioFisico([FromBody] IniciarInvDto dto)
        {
            // Verificar si hay uno en proceso
            var enProceso = await _db.InventariosFisicos
                .AnyAsync(i => i.BodegaId == dto.BodegaId && (i.Estado == "EN_PROCESO" || i.Estado == "BORRADOR"));
            if (enProceso) return Json(new { ok = false, msg = "Ya hay un inventario físico en proceso para esta bodega." });

            var inv = new InventarioFisico
            {
                BodegaId = dto.BodegaId,
                Estado = "EN_PROCESO",
                FechaInicio = DateTime.Now,
                CreadoPor = User.Identity?.Name ?? ""
            };
            _db.InventariosFisicos.Add(inv);
            await _db.SaveChangesAsync();

            // Crear detalles con stock actual del sistema (oculto para bodeguero)
            var stocks = await _db.StockBodega
                .Include(s => s.Producto)
                .Where(s => s.BodegaId == dto.BodegaId && s.Cantidad > 0)
                .ToListAsync();

            foreach (var s in stocks)
            {
                _db.InventariosFisicosDetalle.Add(new InventarioFisicoDetalle
                {
                    InventarioId = inv.Id,
                    ProductoId = s.ProductoId,
                    CantidadSistema = s.Cantidad
                });
            }
            await _db.SaveChangesAsync();
            return Json(new { ok = true, msg = "Inventario físico iniciado.", id = inv.Id });
        }

        [HttpGet]
        public async Task<IActionResult> DetalleInventarioFisico(int inventarioId, bool mostrarSistema = false)
        {
            var detalles = await _db.InventariosFisicosDetalle
                .Include(d => d.Producto).ThenInclude(p => p!.UnidadMedida)
                .Where(d => d.InventarioId == inventarioId)
                .OrderBy(d => d.Producto!.Nombre)
                .Select(d => new {
                    d.Id,
                    d.ProductoId,
                    codigo = d.Producto!.Codigo,
                    nombre = d.Producto.Nombre,
                    um = d.Producto.UnidadMedida!.Abreviatura,
                    // Solo mostrar cantidad sistema si está autorizado
                    cantidadSistema = mostrarSistema ? (decimal?)d.CantidadSistema : null,
                    d.CantidadConteo1,
                    d.CantidadConteo2,
                    d.CantidadConteo3,
                    d.CantidadFinal,
                    d.Diferencia,
                    d.Observacion
                }).ToListAsync();
            return Json(detalles);
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> RegistrarConteo([FromBody] ConteoDto dto)
        {
            var detalle = await _db.InventariosFisicosDetalle.FindAsync(dto.DetalleId);
            if (detalle == null) return Json(new { ok = false, msg = "No encontrado." });

            if (dto.NumeroConteo == 1) detalle.CantidadConteo1 = dto.Cantidad;
            else if (dto.NumeroConteo == 2) detalle.CantidadConteo2 = dto.Cantidad;
            else if (dto.NumeroConteo == 3) detalle.CantidadConteo3 = dto.Cantidad;

            // Determinar cantidad final
            if (detalle.CantidadConteo1.HasValue && detalle.CantidadConteo2.HasValue)
            {
                var diff12 = Math.Abs((detalle.CantidadConteo1.Value - detalle.CantidadConteo2.Value));
                if (diff12 <= 0.01m)
                {
                    // Coinciden → usar conteo 1
                    detalle.CantidadFinal = detalle.CantidadConteo1.Value;
                }
                else if (detalle.CantidadConteo3.HasValue)
                {
                    // Tercer conteo → usar el más cercano al sistema o promedio
                    var vals = new[] { detalle.CantidadConteo1.Value, detalle.CantidadConteo2.Value, detalle.CantidadConteo3.Value };
                    detalle.CantidadFinal = vals.OrderBy(v => Math.Abs(v - detalle.CantidadSistema)).First();
                }
                // Si hay diferencia y no hay tercer conteo → pendiente de tercer conteo
                if (detalle.CantidadFinal.HasValue)
                    detalle.Diferencia = detalle.CantidadFinal.Value - detalle.CantidadSistema;
            }

            detalle.Observacion = dto.Observacion;
            await _db.SaveChangesAsync();

            bool requiereTercero = detalle.CantidadConteo1.HasValue && detalle.CantidadConteo2.HasValue
                && Math.Abs(detalle.CantidadConteo1.Value - detalle.CantidadConteo2.Value) > 0.01m
                && !detalle.CantidadConteo3.HasValue;

            return Json(new
            {
                ok = true,
                cantidadFinal = detalle.CantidadFinal,
                diferencia = detalle.Diferencia,
                requiereTerceroConteo = requiereTercero,
                msg = requiereTercero ? "Diferencia detectada — se requiere un tercer conteo." : "Conteo registrado."
            });
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> AprobarInventarioFisico([FromBody] AprobarInvDto dto)
        {
            var inv = await _db.InventariosFisicos
                .Include(i => i.Detalles)
                .FirstOrDefaultAsync(i => i.Id == dto.InventarioId);
            if (inv == null) return Json(new { ok = false, msg = "No encontrado." });

            if (inv.Estado != "PENDIENTE_APROBACION")
                return Json(new { ok = false, msg = "El inventario no está pendiente de aprobación." });

            inv.Estado = "APROBADO";
            inv.AprobadoPor = User.Identity?.Name;
            inv.FechaCierre = DateTime.Now;

            // Aplicar ajustes al inventario
            foreach (var det in inv.Detalles.Where(d => d.CantidadFinal.HasValue && d.Diferencia != 0))
            {
                var stock = await _db.StockBodega
                    .FirstOrDefaultAsync(s => s.ProductoId == det.ProductoId && s.BodegaId == inv.BodegaId);
                if (stock == null) continue;

                var tipoMov = det.Diferencia > 0 ? "AJUSTE_ENTRADA" : "AJUSTE_SALIDA";
                _db.MovimientosInventario.Add(new MovimientoInventario
                {
                    ProductoId = det.ProductoId,
                    BodegaId = inv.BodegaId,
                    TipoMovimiento = tipoMov,
                    Cantidad = Math.Abs(det.Diferencia!.Value),
                    CostoUnitario = stock.CostoPromedio,
                    CostoTotal = Math.Abs(det.Diferencia.Value) * stock.CostoPromedio,
                    StockAnterior = stock.Cantidad,
                    StockNuevo = det.CantidadFinal!.Value,
                    Referencia = $"INV-FISICO-{inv.Id}",
                    CreadoPor = User.Identity?.Name ?? "",
                    Fecha = DateTime.Now
                });
                stock.Cantidad = det.CantidadFinal.Value;
                stock.UltimaActualizacion = DateTime.Now;
            }

            await _db.SaveChangesAsync();
            return Json(new { ok = true, msg = "Inventario aprobado y ajustes aplicados." });
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> CerrarInventarioFisico([FromBody] IdDto dto)
        {
            var inv = await _db.InventariosFisicos.FindAsync(dto.Id);
            if (inv == null) return Json(new { ok = false });
            inv.Estado = "PENDIENTE_APROBACION";
            await _db.SaveChangesAsync();
            return Json(new { ok = true, msg = "Enviado a aprobación del gerente." });
        }

        private static string BuildCodigoUbicacion(UbicacionDto dto)
        {
            var partes = new[] { dto.Zona, dto.Pasillo, dto.Estante, dto.Nivel, dto.Posicion }
                .Where(p => !string.IsNullOrWhiteSpace(p))
                .Select(p => p!.Trim().ToUpper());
            return string.Join("-", partes);
        }
    }

    // DTOs
    public class BodegaDto { public int SucursalId { get; set; } public string Nombre { get; set; } = ""; public string Codigo { get; set; } = ""; public string TipoBodega { get; set; } = "PRINCIPAL"; public bool EsVirtual { get; set; } }
    public class BodegaEditDto : BodegaDto { public int Id { get; set; } }
    public class UbicacionDto { public int BodegaId { get; set; } public string Zona { get; set; } = ""; public string? Pasillo { get; set; } public string? Estante { get; set; } public string? Nivel { get; set; } public string? Posicion { get; set; } }
    public class AsignarUbicacionDto { public int ProductoId { get; set; } public int BodegaId { get; set; } public int UbicacionId { get; set; } }
    public class IniciarInvDto { public int BodegaId { get; set; } }
    public class ConteoDto { public int DetalleId { get; set; } public int NumeroConteo { get; set; } public decimal Cantidad { get; set; } public string? Observacion { get; set; } }
    public class AprobarInvDto { public int InventarioId { get; set; } }
    public class IdDto { public int Id { get; set; } }
}