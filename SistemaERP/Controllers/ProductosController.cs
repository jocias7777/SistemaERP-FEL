using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SistemaERP.Data;
using SistemaERP.Models;
using SistemaERP.Services;

namespace SistemaERP.Controllers
{
    [Authorize]
    public class ProductosController : Controller
    {
        private readonly ApplicationDbContext _db;
        private readonly ProductosService _svc;
        private readonly IWebHostEnvironment _env;

        public ProductosController(ApplicationDbContext db, ProductosService svc, IWebHostEnvironment env)
        {
            _db = db;
            _svc = svc;
            _env = env;
        }

        // ── LISTADO ──────────────────────────────────────────
        public async Task<IActionResult> Index(string? q, int? categoriaId, string? estado, string? stockFiltro, int page = 1)
        {
            ViewData["Title"] = "Productos";
            ViewData["Breadcrumb"] = "Inventario";

            page = Math.Max(1, page);

            var query = _db.Productos
                .Include(p => p.Categoria)
                .Include(p => p.Marca)
                .Include(p => p.UnidadMedida)
                .Include(p => p.Stocks)
                .Include(p => p.Precios.Where(pr => pr.Activo))
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(q))
                query = query.Where(p => p.Nombre.Contains(q) || p.Codigo.Contains(q));

            if (categoriaId.HasValue)
                query = query.Where(p => p.CategoriaId == categoriaId.Value);

            if (estado == "activo") query = query.Where(p => p.Activo);
            if (estado == "inactivo") query = query.Where(p => !p.Activo);

            if (stockFiltro == "bajo")
                query = query.Where(p => p.Stocks.Sum(s => s.Cantidad) > 0 && p.Stocks.Sum(s => s.Cantidad) <= p.StockMinimo);
            if (stockFiltro == "sinStock")
                query = query.Where(p => p.Stocks.Sum(s => s.Cantidad) <= 0);

            int total = await query.CountAsync();
            int pageSize = 20;
            int totalPages = total > 0 ? (int)Math.Ceiling((double)total / pageSize) : 1;
            page = Math.Min(page, totalPages);

            var productos = await query
                .OrderBy(p => p.Nombre)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            var categorias = await _db.CategoriasProducto.Where(c => c.Activo).OrderBy(c => c.Nombre).ToListAsync();
            var unidades = await _db.UnidadesMedida.Where(u => u.Activo).OrderBy(u => u.Nombre).ToListAsync();
            var marcas = await _db.MarcasProducto.Where(m => m.Activo).OrderBy(m => m.Nombre).ToListAsync();
            var listas = await _db.ListasPrecios.Where(l => l.Activo).OrderBy(l => l.Nombre).ToListAsync();
            var proveedores = await _db.Proveedores.Where(p => p.Activo).OrderBy(p => p.NombreComercial).ToListAsync();

            ViewBag.Productos = productos;
            ViewBag.Categorias = categorias;
            ViewBag.Unidades = unidades;
            ViewBag.Marcas = marcas;
            ViewBag.ListasPrecios = listas;
            ViewBag.Proveedores = proveedores;
            ViewBag.Total = total;
            ViewBag.Page = page;
            ViewBag.PageSize = pageSize;
            ViewBag.TotalPages = totalPages;
            ViewBag.Q = q;
            ViewBag.CategoriaId = categoriaId;
            ViewBag.Estado = estado;
            ViewBag.StockFiltro = stockFiltro;

            return View();
        }

        // ── CATÁLOGOS ────────────────────────────────────────
        [HttpGet]
        public async Task<IActionResult> Catalogos(string tipo = "categorias", string? q = null, string? estado = null)
        {
            tipo = NormalizarTipoCatalogo(tipo);

            ViewData["Title"] = "Catálogos de Productos";
            ViewData["Breadcrumb"] = "Inventario";

            var model = new CatalogosProductosViewModel
            {
                Tipo = tipo,
                Q = q,
                Estado = estado,
                TotalCategorias = await _db.CategoriasProducto.CountAsync(),
                CategoriasActivas = await _db.CategoriasProducto.CountAsync(c => c.Activo),
                TotalMarcas = await _db.MarcasProducto.CountAsync(),
                MarcasActivas = await _db.MarcasProducto.CountAsync(m => m.Activo),
                TotalUnidades = await _db.UnidadesMedida.CountAsync(),
                UnidadesActivas = await _db.UnidadesMedida.CountAsync(u => u.Activo),
                CategoriasPadre = await _db.CategoriasProducto
                    .Where(c => c.Activo)
                    .OrderBy(c => c.Nombre)
                    .Select(c => new CategoriaPadreOption
                    {
                        Id = c.Id,
                        Nombre = c.Nombre
                    })
                    .ToListAsync()
            };

            if (tipo == "categorias")
            {
                var categoriasQuery = _db.CategoriasProducto
                    .Include(c => c.CategoriaPadre)
                    .AsQueryable();

                if (!string.IsNullOrWhiteSpace(q))
                    categoriasQuery = categoriasQuery.Where(c =>
                        c.Nombre.Contains(q) ||
                        (c.Descripcion != null && c.Descripcion.Contains(q)) ||
                        (c.CodigoArancelario != null && c.CodigoArancelario.Contains(q)));

                if (estado == "activo") categoriasQuery = categoriasQuery.Where(c => c.Activo);
                if (estado == "inactivo") categoriasQuery = categoriasQuery.Where(c => !c.Activo);

                model.Categorias = await categoriasQuery
                    .OrderBy(c => c.Nombre)
                    .Select(c => new CategoriaCatalogoItem
                    {
                        Id = c.Id,
                        Nombre = c.Nombre,
                        Descripcion = c.Descripcion,
                        CodigoArancelario = c.CodigoArancelario,
                        CategoriaPadreId = c.CategoriaPadreId,
                        CategoriaPadreNombre = c.CategoriaPadre != null ? c.CategoriaPadre.Nombre : null,
                        Activo = c.Activo,
                        ProductosAsociados = c.Productos.Count()
                    })
                    .ToListAsync();
            }
            else if (tipo == "marcas")
            {
                var marcasQuery = _db.MarcasProducto.AsQueryable();

                if (!string.IsNullOrWhiteSpace(q))
                    marcasQuery = marcasQuery.Where(m => m.Nombre.Contains(q));

                if (estado == "activo") marcasQuery = marcasQuery.Where(m => m.Activo);
                if (estado == "inactivo") marcasQuery = marcasQuery.Where(m => !m.Activo);

                model.Marcas = await marcasQuery
                    .OrderBy(m => m.Nombre)
                    .Select(m => new MarcaCatalogoItem
                    {
                        Id = m.Id,
                        Nombre = m.Nombre,
                        Activo = m.Activo,
                        ProductosAsociados = _db.Productos.Count(p => p.MarcaId == m.Id)
                    })
                    .ToListAsync();
            }
            else
            {
                var unidadesQuery = _db.UnidadesMedida.AsQueryable();

                if (!string.IsNullOrWhiteSpace(q))
                    unidadesQuery = unidadesQuery.Where(u =>
                        u.Nombre.Contains(q) ||
                        u.Abreviatura.Contains(q));

                if (estado == "activo") unidadesQuery = unidadesQuery.Where(u => u.Activo);
                if (estado == "inactivo") unidadesQuery = unidadesQuery.Where(u => !u.Activo);

                model.Unidades = await unidadesQuery
                    .OrderBy(u => u.Nombre)
                    .Select(u => new UnidadCatalogoItem
                    {
                        Id = u.Id,
                        Nombre = u.Nombre,
                        Abreviatura = u.Abreviatura,
                        Activo = u.Activo,
                        ProductosAsociados = _db.Productos.Count(p => p.UnidadMedidaId == u.Id)
                    })
                    .ToListAsync();
            }

            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> GuardarCategoriaCatalogo([FromBody] CategoriaCatalogoDto dto)
        {
            if (string.IsNullOrWhiteSpace(dto.Nombre))
                return Json(new { ok = false, msg = "El nombre de la categoría es obligatorio." });

            var nombre = dto.Nombre.Trim();
            var descripcion = string.IsNullOrWhiteSpace(dto.Descripcion) ? null : dto.Descripcion.Trim();
            var codigoArancelario = string.IsNullOrWhiteSpace(dto.CodigoArancelario) ? null : dto.CodigoArancelario.Trim();
            var categoriaPadreId = dto.CategoriaPadreId > 0 ? dto.CategoriaPadreId : null;

            if (await _db.CategoriasProducto.AnyAsync(c => c.Nombre == nombre && c.Id != dto.Id))
                return Json(new { ok = false, msg = "Ya existe una categoría con ese nombre." });

            if (dto.CategoriaPadreId == dto.Id && dto.Id > 0)
                return Json(new { ok = false, msg = "Una categoría no puede ser su propia categoría padre." });

            if (dto.Id > 0 && categoriaPadreId.HasValue &&
                await CategoriaGeneraCicloAsync(dto.Id, categoriaPadreId.Value))
                return Json(new { ok = false, msg = "La categoría padre seleccionada genera un ciclo inválido." });

            CategoriaProducto categoria;

            if (dto.Id > 0)
            {
                categoria = await _db.CategoriasProducto.FindAsync(dto.Id) ?? new CategoriaProducto();
                if (categoria.Id == 0)
                    return Json(new { ok = false, msg = "Categoría no encontrada." });
            }
            else
            {
                categoria = new CategoriaProducto();
                _db.CategoriasProducto.Add(categoria);
            }

            categoria.Nombre = nombre;
            categoria.Descripcion = descripcion;
            categoria.CodigoArancelario = codigoArancelario;
            categoria.CategoriaPadreId = categoriaPadreId;
            categoria.Activo = dto.Activo;

            await _db.SaveChangesAsync();
            return Json(new { ok = true, msg = dto.Id > 0 ? "Categoría actualizada correctamente." : "Categoría creada correctamente." });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> GuardarMarcaCatalogo([FromBody] MarcaCatalogoDto dto)
        {
            if (string.IsNullOrWhiteSpace(dto.Nombre))
                return Json(new { ok = false, msg = "El nombre de la marca es obligatorio." });

            var nombre = dto.Nombre.Trim();

            if (await _db.MarcasProducto.AnyAsync(m => m.Nombre == nombre && m.Id != dto.Id))
                return Json(new { ok = false, msg = "Ya existe una marca con ese nombre." });

            MarcaProducto marca;

            if (dto.Id > 0)
            {
                marca = await _db.MarcasProducto.FindAsync(dto.Id) ?? new MarcaProducto();
                if (marca.Id == 0)
                    return Json(new { ok = false, msg = "Marca no encontrada." });
            }
            else
            {
                marca = new MarcaProducto();
                _db.MarcasProducto.Add(marca);
            }

            marca.Nombre = nombre;
            marca.Activo = dto.Activo;

            await _db.SaveChangesAsync();
            return Json(new { ok = true, msg = dto.Id > 0 ? "Marca actualizada correctamente." : "Marca creada correctamente." });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> GuardarUnidadCatalogo([FromBody] UnidadCatalogoDto dto)
        {
            if (string.IsNullOrWhiteSpace(dto.Nombre))
                return Json(new { ok = false, msg = "El nombre de la unidad es obligatorio." });
            if (string.IsNullOrWhiteSpace(dto.Abreviatura))
                return Json(new { ok = false, msg = "La abreviatura es obligatoria." });

            var nombre = dto.Nombre.Trim();
            var abreviatura = dto.Abreviatura.Trim().ToUpper();

            if (await _db.UnidadesMedida.AnyAsync(u => u.Nombre == nombre && u.Id != dto.Id))
                return Json(new { ok = false, msg = "Ya existe una unidad de medida con ese nombre." });

            if (await _db.UnidadesMedida.AnyAsync(u => u.Abreviatura == abreviatura && u.Id != dto.Id))
                return Json(new { ok = false, msg = "La abreviatura ya está en uso por otra unidad." });

            UnidadMedida unidad;

            if (dto.Id > 0)
            {
                unidad = await _db.UnidadesMedida.FindAsync(dto.Id) ?? new UnidadMedida();
                if (unidad.Id == 0)
                    return Json(new { ok = false, msg = "Unidad de medida no encontrada." });
            }
            else
            {
                unidad = new UnidadMedida();
                _db.UnidadesMedida.Add(unidad);
            }

            unidad.Nombre = nombre;
            unidad.Abreviatura = abreviatura;
            unidad.Activo = dto.Activo;

            await _db.SaveChangesAsync();
            return Json(new { ok = true, msg = dto.Id > 0 ? "Unidad actualizada correctamente." : "Unidad creada correctamente." });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ToggleCategoriaCatalogo([FromBody] IdDto dto)
        {
            var categoria = await _db.CategoriasProducto.FindAsync(dto.Id);
            if (categoria == null) return Json(new { ok = false, msg = "Categoría no encontrada." });

            categoria.Activo = !categoria.Activo;
            await _db.SaveChangesAsync();
            return Json(new { ok = true, activo = categoria.Activo, msg = categoria.Activo ? "Categoría activada." : "Categoría desactivada." });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ToggleMarcaCatalogo([FromBody] IdDto dto)
        {
            var marca = await _db.MarcasProducto.FindAsync(dto.Id);
            if (marca == null) return Json(new { ok = false, msg = "Marca no encontrada." });

            marca.Activo = !marca.Activo;
            await _db.SaveChangesAsync();
            return Json(new { ok = true, activo = marca.Activo, msg = marca.Activo ? "Marca activada." : "Marca desactivada." });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ToggleUnidadCatalogo([FromBody] IdDto dto)
        {
            var unidad = await _db.UnidadesMedida.FindAsync(dto.Id);
            if (unidad == null) return Json(new { ok = false, msg = "Unidad no encontrada." });

            unidad.Activo = !unidad.Activo;
            await _db.SaveChangesAsync();
            return Json(new { ok = true, activo = unidad.Activo, msg = unidad.Activo ? "Unidad activada." : "Unidad desactivada." });
        }

        // ── CREAR ─────────────────────────────────────────────
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Crear([FromBody] ProductoCreateDto dto)
        {
            if (await _db.Productos.AnyAsync(p => p.Codigo == dto.Codigo))
                return Json(new { ok = false, msg = "Ya existe un producto con ese código." });

            var producto = new Producto
            {
                Codigo = dto.Codigo.Trim().ToUpper(),
                Nombre = dto.Nombre.Trim(),
                Descripcion = dto.Descripcion,
                CategoriaId = dto.CategoriaId,
                MarcaId = dto.MarcaId > 0 ? dto.MarcaId : null,
                UnidadMedidaId = dto.UnidadMedidaId,
                CodigoArancelario = dto.CodigoArancelario,
                CodigoProveedor = dto.CodigoProveedor,
                PaisOrigen = dto.PaisOrigen,
                PesoKg = dto.PesoKg,
                LargoCm = dto.LargoCm,
                AnchoCm = dto.AnchoCm,
                AltoCm = dto.AltoCm,
                TiempoReposicionDias = dto.TiempoReposicionDias,
                StockMinimo = dto.StockMinimo,
                StockMaximo = dto.StockMaximo,
                StockSeguridad = dto.StockSeguridad,
                PuntoReorden = dto.PuntoReorden,
                MetodoValuacion = dto.MetodoValuacion,
                TieneLote = dto.TieneLote,
                TieneVencimiento = dto.TieneVencimiento,
                TieneSerie = dto.TieneSerie,
                TieneVariantes = dto.TieneVariantes,
                RequiereDocumentoVenta = dto.RequiereDocumentoVenta,
                DocumentoRequerido = dto.DocumentoRequerido,
                RequiereManejoEspecial = dto.RequiereManejoEspecial,
                TipoManejoEspecial = dto.TipoManejoEspecial,
                TemperaturaAlmacenamiento = dto.TemperaturaAlmacenamiento,
                TipoIVA = dto.TipoIVA,
                PorcentajeIVA = dto.TipoIVA == "AFECTO" ? 12 : 0,
                EsServicio = dto.EsServicio,
                Activo = true
            };

            _db.Productos.Add(producto);
            await _db.SaveChangesAsync();

            // Códigos de barra adicionales
            if (dto.Codigos != null)
            {
                foreach (var c in dto.Codigos.Where(x => !string.IsNullOrWhiteSpace(x.Codigo)))
                {
                    _db.ProductosCodigos.Add(new ProductoCodigo
                    {
                        ProductoId = producto.Id,
                        Codigo = c.Codigo.Trim(),
                        TipoCodigo = c.TipoCodigo,
                        EsPrincipal = c.EsPrincipal
                    });
                }
            }

            // Precio inicial por lista
            if (dto.Precios != null)
            {
                foreach (var p in dto.Precios.Where(x => x.Precio > 0))
                {
                    _db.ProductosPrecios.Add(new ProductoPrecio
                    {
                        ProductoId = producto.Id,
                        ListaPrecioId = p.ListaPrecioId,
                        Precio = p.Precio,
                        PrecioMinimo = p.PrecioMinimo,
                        Moneda = p.Moneda ?? "GTQ",
                        CambiadoPor = User.Identity?.Name,
                        Motivo = "Precio inicial",
                        Activo = true
                    });
                }
            }

            // Proveedor principal
            if (dto.ProveedorId > 0)
            {
                _db.ProductosProveedores.Add(new ProductoProveedor
                {
                    ProductoId = producto.Id,
                    ProveedorId = dto.ProveedorId,
                    Prioridad = 1,
                    PrecioUltimaCompra = dto.PrecioUltimaCompra,
                    TiempoEntregaDias = dto.TiempoReposicionDias
                });
            }

            await _db.SaveChangesAsync();
            return Json(new { ok = true, msg = "Producto creado correctamente.", id = producto.Id });
        }

        // ── DETALLE (para modal editar) ───────────────────────
        [HttpGet]
        public async Task<IActionResult> Detalle(int id)
        {
            var p = await _db.Productos
                .Include(x => x.Categoria)
                .Include(x => x.Marca)
                .Include(x => x.UnidadMedida)
                .Include(x => x.Codigos)
                .Include(x => x.Precios).ThenInclude(pr => pr.ListaPrecio)
                .Include(x => x.Proveedores).ThenInclude(pp => pp.Proveedor)
                .Include(x => x.Variantes)
                .Include(x => x.Sustitutos).ThenInclude(s => s.ProductoSust)
                .Include(x => x.Complementarios).ThenInclude(c => c.ProductoCompl)
                .Include(x => x.Stocks).ThenInclude(s => s.Bodega)
                .Include(x => x.Stocks).ThenInclude(s => s.Ubicacion)
                .FirstOrDefaultAsync(x => x.Id == id);

            if (p == null) return NotFound();

            return Json(new
            {
                p.Id,
                p.Codigo,
                p.Nombre,
                p.Imagen,
                p.Descripcion,
                p.CategoriaId,
                p.MarcaId,
                p.UnidadMedidaId,
                p.CodigoArancelario,
                p.CodigoProveedor,
                p.PaisOrigen,
                p.PesoKg,
                p.LargoCm,
                p.AnchoCm,
                p.AltoCm,
                p.TiempoReposicionDias,
                p.StockMinimo,
                p.StockMaximo,
                p.StockSeguridad,
                p.PuntoReorden,
                p.MetodoValuacion,
                p.TieneLote,
                p.TieneVencimiento,
                p.TieneSerie,
                p.TieneVariantes,
                p.RequiereDocumentoVenta,
                p.DocumentoRequerido,
                p.RequiereManejoEspecial,
                p.TipoManejoEspecial,
                p.TemperaturaAlmacenamiento,
                p.TipoIVA,
                p.EsServicio,
                p.Activo,
                codigos = p.Codigos.Select(c => new { c.Id, c.Codigo, c.TipoCodigo, c.EsPrincipal }),
                precios = p.Precios.Where(pr => pr.Activo).Select(pr => new
                {
                    pr.Id,
                    pr.ListaPrecioId,
                    listaNombre = pr.ListaPrecio?.Nombre,
                    pr.Precio,
                    pr.PrecioMinimo,
                    pr.Moneda,
                    pr.VigenciaDesde,
                    pr.VigenciaHasta
                }),
                proveedores = p.Proveedores.Select(pp => new
                {
                    pp.Id,
                    pp.ProveedorId,
                    nombre = pp.Proveedor?.NombreComercial,
                    pp.Prioridad,
                    pp.PrecioUltimaCompra,
                    pp.TiempoEntregaDias,
                    pp.CodigoEnProveedor
                }),
                variantes = p.Variantes.Where(v => v.Activo).Select(v => new
                {
                    v.Id,
                    v.Codigo,
                    v.Nombre,
                    v.Atributos,
                    v.FactorConversion
                }),
                sustitutos = p.Sustitutos.Select(s => new
                {
                    s.ProductoSustitutoId,
                    nombre = s.ProductoSust?.Nombre,
                    codigo = s.ProductoSust?.Codigo,
                    s.Nota
                }),
                complementarios = p.Complementarios.Select(c => new
                {
                    c.ProductoComplementarioId,
                    nombre = c.ProductoCompl?.Nombre,
                    codigo = c.ProductoCompl?.Codigo
                }),
                stocks = p.Stocks.Select(s => new
                {
                    bodega = s.Bodega?.Nombre,
                    ubicacion = s.Ubicacion?.CodigoCompleto,
                    s.Cantidad,
                    s.CantidadReservada,
                    disponible = s.CantidadDisponible,
                    s.CostoPromedio
                }),
                stockTotal = p.Stocks.Sum(s => s.Cantidad)
            });
        }

        // ── EDITAR ────────────────────────────────────────────
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Editar([FromBody] ProductoEditDto dto)
        {
            var p = await _db.Productos.FindAsync(dto.Id);
            if (p == null) return Json(new { ok = false, msg = "Producto no encontrado." });

            if (await _db.Productos.AnyAsync(x => x.Codigo == dto.Codigo && x.Id != dto.Id))
                return Json(new { ok = false, msg = "Ese código ya está en uso por otro producto." });

            p.Codigo = dto.Codigo.Trim().ToUpper();
            p.Nombre = dto.Nombre.Trim();
            p.Descripcion = dto.Descripcion;
            p.CategoriaId = dto.CategoriaId;
            p.MarcaId = dto.MarcaId > 0 ? dto.MarcaId : null;
            p.UnidadMedidaId = dto.UnidadMedidaId;
            p.CodigoArancelario = dto.CodigoArancelario;
            p.CodigoProveedor = dto.CodigoProveedor;
            p.PaisOrigen = dto.PaisOrigen;
            p.PesoKg = dto.PesoKg;
            p.LargoCm = dto.LargoCm;
            p.AnchoCm = dto.AnchoCm;
            p.AltoCm = dto.AltoCm;
            p.TiempoReposicionDias = dto.TiempoReposicionDias;
            p.StockMinimo = dto.StockMinimo;
            p.StockMaximo = dto.StockMaximo;
            p.StockSeguridad = dto.StockSeguridad;
            p.PuntoReorden = dto.PuntoReorden;
            p.MetodoValuacion = dto.MetodoValuacion;
            p.TieneLote = dto.TieneLote;
            p.TieneVencimiento = dto.TieneVencimiento;
            p.TieneSerie = dto.TieneSerie;
            p.TieneVariantes = dto.TieneVariantes;
            p.RequiereDocumentoVenta = dto.RequiereDocumentoVenta;
            p.DocumentoRequerido = dto.DocumentoRequerido;
            p.RequiereManejoEspecial = dto.RequiereManejoEspecial;
            p.TipoManejoEspecial = dto.TipoManejoEspecial;
            p.TemperaturaAlmacenamiento = dto.TemperaturaAlmacenamiento;
            p.TipoIVA = dto.TipoIVA;
            p.PorcentajeIVA = dto.TipoIVA == "AFECTO" ? 12 : 0;
            p.EsServicio = dto.EsServicio;

            await _db.SaveChangesAsync();
            return Json(new { ok = true, msg = "Producto actualizado correctamente." });
        }

        // ── IMAGEN DEL PRODUCTO ───────────────────────────────
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SubirImagen(int id, IFormFile? imagen)
        {
            var producto = await _db.Productos.FindAsync(id);
            if (producto == null)
                return Json(new { ok = false, msg = "Producto no encontrado." });

            if (imagen == null || imagen.Length <= 0)
                return Json(new { ok = false, msg = "Debes seleccionar una imagen." });

            if (imagen.Length > 5 * 1024 * 1024)
                return Json(new { ok = false, msg = "La imagen no puede superar 5 MB." });

            var extension = Path.GetExtension(imagen.FileName);
            var extensionesPermitidas = new[] { ".jpg", ".jpeg", ".png", ".webp", ".gif" };
            if (string.IsNullOrWhiteSpace(extension) || !extensionesPermitidas.Contains(extension, StringComparer.OrdinalIgnoreCase))
                return Json(new { ok = false, msg = "Formato no permitido. Usa JPG, PNG, WEBP o GIF." });

            var webRoot = string.IsNullOrWhiteSpace(_env.WebRootPath)
                ? Path.Combine(Directory.GetCurrentDirectory(), "wwwroot")
                : _env.WebRootPath;

            var carpetaImagenes = Path.Combine(webRoot, "uploads", "productos");
            Directory.CreateDirectory(carpetaImagenes);

            var nombreArchivo = $"{Guid.NewGuid():N}{extension.ToLowerInvariant()}";
            var rutaFisica = Path.Combine(carpetaImagenes, nombreArchivo);

            await using (var stream = new FileStream(rutaFisica, FileMode.Create))
            {
                await imagen.CopyToAsync(stream);
            }

            var imagenAnterior = producto.Imagen;
            producto.Imagen = $"/uploads/productos/{nombreArchivo}";
            await _db.SaveChangesAsync();

            EliminarImagenLocal(imagenAnterior);

            return Json(new
            {
                ok = true,
                msg = "Imagen actualizada correctamente.",
                url = producto.Imagen
            });
        }

        // ── CAMBIAR PRECIO ────────────────────────────────────
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CambiarPrecio([FromBody] CambioPrecioDto dto)
        {
            var precioActual = await _db.ProductosPrecios
                .FirstOrDefaultAsync(p => p.ProductoId == dto.ProductoId
                                       && p.ListaPrecioId == dto.ListaPrecioId && p.Activo);

            // Guardar historial
            if (precioActual != null)
            {
                _db.HistorialPrecios.Add(new HistorialPrecio
                {
                    ProductoId = dto.ProductoId,
                    ListaPrecioId = dto.ListaPrecioId,
                    PrecioAnterior = precioActual.Precio,
                    PrecioNuevo = dto.NuevoPrecio,
                    Motivo = dto.Motivo ?? "",
                    CambiadoPor = User.Identity?.Name ?? "",
                    Fecha = DateTime.Now
                });
                precioActual.Activo = false;
            }

            _db.ProductosPrecios.Add(new ProductoPrecio
            {
                ProductoId = dto.ProductoId,
                ListaPrecioId = dto.ListaPrecioId,
                Precio = dto.NuevoPrecio,
                PrecioMinimo = dto.PrecioMinimo,
                Moneda = dto.Moneda ?? "GTQ",
                VigenciaDesde = dto.VigenciaDesde,
                VigenciaHasta = dto.VigenciaHasta,
                CambiadoPor = User.Identity?.Name,
                Motivo = dto.Motivo,
                Activo = true
            });

            await _db.SaveChangesAsync();
            return Json(new { ok = true, msg = "Precio actualizado correctamente." });
        }

        // ── HISTORIAL DE PRECIOS ──────────────────────────────
        [HttpGet]
        public async Task<IActionResult> HistorialPrecios(int productoId, int? listaId)
        {
            var query = _db.HistorialPrecios
                .Where(h => h.ProductoId == productoId)
                .AsQueryable();

            if (listaId.HasValue)
                query = query.Where(h => h.ListaPrecioId == listaId.Value);

            var historial = await query
                .OrderByDescending(h => h.Fecha)
                .Take(50)
                .Select(h => new
                {
                    h.PrecioAnterior,
                    h.PrecioNuevo,
                    h.Motivo,
                    h.CambiadoPor,
                    fecha = h.Fecha.ToString("dd/MM/yyyy HH:mm"),
                    listaId = h.ListaPrecioId
                }).ToListAsync();

            return Json(historial);
        }

        // ── PRECIOS POR VOLUMEN ───────────────────────────────
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> GuardarVolumen([FromBody] List<PrecioVolumenDto> dtos)
        {
            if (!dtos.Any()) return Json(new { ok = false, msg = "Sin datos." });
            int productoId = dtos.First().ProductoId;

            var existentes = _db.PreciosVolumen.Where(p => p.ProductoId == productoId);
            _db.PreciosVolumen.RemoveRange(existentes);

            foreach (var d in dtos)
            {
                _db.PreciosVolumen.Add(new PrecioVolumen
                {
                    ProductoId = d.ProductoId,
                    ListaPrecioId = d.ListaPrecioId,
                    CantidadDesde = d.CantidadDesde,
                    CantidadHasta = d.CantidadHasta,
                    Precio = d.Precio
                });
            }
            await _db.SaveChangesAsync();
            return Json(new { ok = true, msg = "Precios por volumen guardados." });
        }

        // ── VARIANTES ─────────────────────────────────────────
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CrearVariante([FromBody] VarianteDto dto)
        {
            if (await _db.ProductosVariantes.AnyAsync(v => v.Codigo == dto.Codigo))
                return Json(new { ok = false, msg = "Ya existe una variante con ese código." });

            _db.ProductosVariantes.Add(new ProductoVariante
            {
                ProductoPadreId = dto.ProductoId,
                Codigo = dto.Codigo.Trim().ToUpper(),
                Nombre = dto.Nombre.Trim(),
                Atributos = dto.Atributos,
                FactorConversion = dto.FactorConversion,
                Activo = true
            });
            await _db.SaveChangesAsync();
            return Json(new { ok = true, msg = "Variante creada." });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EliminarVariante([FromBody] IdDto dto)
        {
            var v = await _db.ProductosVariantes.FindAsync(dto.Id);
            if (v == null) return Json(new { ok = false, msg = "No encontrada." });
            v.Activo = false;
            await _db.SaveChangesAsync();
            return Json(new { ok = true, msg = "Variante eliminada." });
        }

        // ── CÓDIGOS DE BARRA ──────────────────────────────────
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AgregarCodigo([FromBody] CodigoBarraDto dto)
        {
            if (await _db.ProductosCodigos.AnyAsync(c => c.Codigo == dto.Codigo))
                return Json(new { ok = false, msg = "Ese código ya está registrado en otro producto." });

            _db.ProductosCodigos.Add(new ProductoCodigo
            {
                ProductoId = dto.ProductoId,
                Codigo = dto.Codigo.Trim(),
                TipoCodigo = dto.TipoCodigo,
                EsPrincipal = dto.EsPrincipal
            });
            await _db.SaveChangesAsync();
            return Json(new { ok = true, msg = "Código agregado." });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EliminarCodigo([FromBody] IdDto dto)
        {
            var c = await _db.ProductosCodigos.FindAsync(dto.Id);
            if (c == null) return Json(new { ok = false, msg = "No encontrado." });
            _db.ProductosCodigos.Remove(c);
            await _db.SaveChangesAsync();
            return Json(new { ok = true, msg = "Código eliminado." });
        }

        // ── SUSTITUTOS / COMPLEMENTARIOS ─────────────────────
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AgregarSustituto([FromBody] RelacionProductoDto dto)
        {
            if (await _db.ProductosSustitutos.AnyAsync(s => s.ProductoId == dto.ProductoId && s.ProductoSustitutoId == dto.RelacionadoId))
                return Json(new { ok = false, msg = "Ya está registrado como sustituto." });

            _db.ProductosSustitutos.Add(new ProductoSustituto
            {
                ProductoId = dto.ProductoId,
                ProductoSustitutoId = dto.RelacionadoId,
                Nota = dto.Nota
            });
            await _db.SaveChangesAsync();
            return Json(new { ok = true, msg = "Sustituto agregado." });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AgregarComplementario([FromBody] RelacionProductoDto dto)
        {
            if (await _db.ProductosComplementarios.AnyAsync(c => c.ProductoId == dto.ProductoId && c.ProductoComplementarioId == dto.RelacionadoId))
                return Json(new { ok = false, msg = "Ya está registrado como complementario." });

            _db.ProductosComplementarios.Add(new ProductoComplementario
            {
                ProductoId = dto.ProductoId,
                ProductoComplementarioId = dto.RelacionadoId
            });
            await _db.SaveChangesAsync();
            return Json(new { ok = true, msg = "Complementario agregado." });
        }

        // ── TRAZABILIDAD ──────────────────────────────────────
        [HttpGet]
        public async Task<IActionResult> Trazabilidad(int productoId, string? lote)
        {
            // Hacia atrás: compras del lote
            var compras = await _db.ComprasDetalle
                .Include(d => d.Compra).ThenInclude(c => c!.Proveedor)
                .Where(d => d.ProductoId == productoId && (lote == null || d.NumeroLote == lote))
                .Select(d => new
                {
                    d.NumeroLote,
                    d.FechaVencimiento,
                    proveedor = d.Compra!.Proveedor!.NombreComercial,
                    orden = d.Compra.NumeroOrden,
                    fecha = d.Compra.FechaOrden.ToString("dd/MM/yyyy"),
                    d.Cantidad,
                    d.PrecioUnitario
                }).ToListAsync();

            // Hacia adelante: ventas del lote
            var loteObj = lote != null
                ? await _db.LotesProductos.FirstOrDefaultAsync(l => l.ProductoId == productoId && l.NumeroLote == lote)
                : null;

            var ventas = loteObj != null
                ? await _db.VentasDetalle
                    .Include(d => d.Venta).ThenInclude(v => v!.Cliente)
                    .Where(d => d.LoteId == loteObj.Id)
                    .Select(d => new
                    {
                        factura = d.Venta!.NumeroVenta,
                        cliente = d.Venta.Cliente != null ? d.Venta.Cliente.NombreComercial : "CF",
                        fecha = d.Venta.Fecha.ToString("dd/MM/yyyy"),
                        d.Cantidad,
                        d.Total
                    }).ToListAsync<object>()
                : new List<object>();

            return Json(new { compras, ventas });
        }

        // ── TOGGLE ACTIVO ─────────────────────────────────────
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ToggleActivo([FromBody] IdDto dto)
        {
            var p = await _db.Productos.FindAsync(dto.Id);
            if (p == null) return Json(new { ok = false, msg = "No encontrado." });
            p.Activo = !p.Activo;
            await _db.SaveChangesAsync();
            return Json(new { ok = true, activo = p.Activo, msg = p.Activo ? "Producto activado." : "Producto desactivado." });
        }

        // ── ELIMINAR ──────────────────────────────────────────
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Eliminar([FromBody] IdDto dto)
        {
            var producto = await _db.Productos.FindAsync(dto.Id);
            if (producto == null)
                return Json(new { ok = false, msg = "Producto no encontrado." });

            var imagenActual = producto.Imagen;

            _db.ProductosCodigos.RemoveRange(_db.ProductosCodigos.Where(x => x.ProductoId == dto.Id));
            _db.ProductosPrecios.RemoveRange(_db.ProductosPrecios.Where(x => x.ProductoId == dto.Id));
            _db.HistorialPrecios.RemoveRange(_db.HistorialPrecios.Where(x => x.ProductoId == dto.Id));
            _db.PreciosVolumen.RemoveRange(_db.PreciosVolumen.Where(x => x.ProductoId == dto.Id));
            _db.ProductosProveedores.RemoveRange(_db.ProductosProveedores.Where(x => x.ProductoId == dto.Id));
            _db.ProductosVariantes.RemoveRange(_db.ProductosVariantes.Where(x => x.ProductoPadreId == dto.Id));
            _db.ProductosSustitutos.RemoveRange(_db.ProductosSustitutos.Where(x => x.ProductoId == dto.Id || x.ProductoSustitutoId == dto.Id));
            _db.ProductosComplementarios.RemoveRange(_db.ProductosComplementarios.Where(x => x.ProductoId == dto.Id || x.ProductoComplementarioId == dto.Id));
            _db.Promociones.RemoveRange(_db.Promociones.Where(x => x.ProductoId == dto.Id || x.ProductoObjetivoId == dto.Id));
            _db.Productos.Remove(producto);

            try
            {
                await _db.SaveChangesAsync();
                EliminarImagenLocal(imagenActual);
                return Json(new { ok = true, msg = "Producto eliminado correctamente." });
            }
            catch (DbUpdateException)
            {
                return Json(new
                {
                    ok = false,
                    msg = "No se puede eliminar el producto porque ya tiene movimientos o está relacionado con otros documentos del sistema."
                });
            }
        }

        // ── BUSCAR (para selects en modales) ──────────────────
        [HttpGet]
        public async Task<IActionResult> Buscar(string q)
        {
            var lista = await _db.Productos
                .Where(p => p.Activo && (p.Nombre.Contains(q) || p.Codigo.Contains(q)))
                .Take(10)
                .Select(p => new { p.Id, p.Codigo, p.Nombre, um = p.UnidadMedida!.Abreviatura })
                .ToListAsync();
            return Json(lista);
        }

    
        [HttpGet]
        public async Task<IActionResult> CalcularPuntoReorden(int id)
        {
            var valor = await _svc.CalcularPuntoReordenAsync(id);
            return Json(new { puntoReorden = valor });
        }
        // ── PROVEEDORES DEL PRODUCTO ──────────────────────────
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AgregarProveedor([FromBody] ProductoProveedorDto dto)
        {
            if (await _db.ProductosProveedores.AnyAsync(p => p.ProductoId == dto.ProductoId && p.ProveedorId == dto.ProveedorId))
                return Json(new { ok = false, msg = "El proveedor ya está asociado." });

            _db.ProductosProveedores.Add(new ProductoProveedor
            {
                ProductoId = dto.ProductoId,
                ProveedorId = dto.ProveedorId,
                CodigoEnProveedor = dto.CodigoEnProveedor,
                Prioridad = dto.Prioridad,
                PrecioUltimaCompra = dto.Precio,
                TiempoEntregaDias = dto.DiasEntrega
            });
            await _db.SaveChangesAsync();
            return Json(new { ok = true, msg = "Proveedor agregado al producto." });
        }

        private static string NormalizarTipoCatalogo(string? tipo)
        {
            return tipo?.Trim().ToLower() switch
            {
                "marcas" => "marcas",
                "unidades" => "unidades",
                _ => "categorias"
            };
        }

        private async Task<bool> CategoriaGeneraCicloAsync(int categoriaId, int categoriaPadreId)
        {
            var actualId = categoriaPadreId;

            while (true)
            {
                if (actualId == categoriaId)
                    return true;

                var siguiente = await _db.CategoriasProducto
                    .Where(c => c.Id == actualId)
                    .Select(c => c.CategoriaPadreId)
                    .FirstOrDefaultAsync();

                if (!siguiente.HasValue)
                    return false;

                actualId = siguiente.Value;
            }
        }

        private void EliminarImagenLocal(string? rutaImagen)
        {
            if (string.IsNullOrWhiteSpace(rutaImagen) ||
                !rutaImagen.StartsWith("/uploads/productos/", StringComparison.OrdinalIgnoreCase))
                return;

            var webRoot = string.IsNullOrWhiteSpace(_env.WebRootPath)
                ? Path.Combine(Directory.GetCurrentDirectory(), "wwwroot")
                : _env.WebRootPath;

            var nombreArchivo = Path.GetFileName(rutaImagen);
            if (string.IsNullOrWhiteSpace(nombreArchivo))
                return;

            var rutaFisica = Path.Combine(webRoot, "uploads", "productos", nombreArchivo);
            if (System.IO.File.Exists(rutaFisica))
                System.IO.File.Delete(rutaFisica);
        }
    }

    // ---- DTOs ----
    public record ProductoCreateDto(
        string Codigo, string Nombre, string? Descripcion,
        int CategoriaId, int MarcaId, int UnidadMedidaId,
        string? CodigoArancelario, string? CodigoProveedor, string? PaisOrigen,
        decimal PesoKg, decimal LargoCm, decimal AnchoCm, decimal AltoCm,
        int TiempoReposicionDias, decimal StockMinimo, decimal StockMaximo,
        decimal StockSeguridad, decimal PuntoReorden,
        string MetodoValuacion, bool TieneLote, bool TieneVencimiento,
        bool TieneSerie, bool TieneVariantes,
        bool RequiereDocumentoVenta, string? DocumentoRequerido,
        bool RequiereManejoEspecial, string? TipoManejoEspecial,
        string? TemperaturaAlmacenamiento, string TipoIVA, bool EsServicio,
        int ProveedorId, decimal PrecioUltimaCompra,
        List<CodigoBarraInputDto>? Codigos, List<PrecioInputDto>? Precios
    );

    public record ProductoEditDto(
        int Id, string Codigo, string Nombre, string? Descripcion,
        int CategoriaId, int MarcaId, int UnidadMedidaId,
        string? CodigoArancelario, string? CodigoProveedor, string? PaisOrigen,
        decimal PesoKg, decimal LargoCm, decimal AnchoCm, decimal AltoCm,
        int TiempoReposicionDias, decimal StockMinimo, decimal StockMaximo,
        decimal StockSeguridad, decimal PuntoReorden,
        string MetodoValuacion, bool TieneLote, bool TieneVencimiento,
        bool TieneSerie, bool TieneVariantes,
        bool RequiereDocumentoVenta, string? DocumentoRequerido,
        bool RequiereManejoEspecial, string? TipoManejoEspecial,
        string? TemperaturaAlmacenamiento, string TipoIVA, bool EsServicio
    );

    public record CambioPrecioDto(
        int ProductoId, int ListaPrecioId,
        decimal NuevoPrecio, decimal? PrecioMinimo,
        string? Moneda, string? Motivo,
        DateTime? VigenciaDesde, DateTime? VigenciaHasta
    );

    public record PrecioVolumenDto(int ProductoId, int ListaPrecioId, decimal CantidadDesde, decimal CantidadHasta, decimal Precio);
    public record VarianteDto(int ProductoId, string Codigo, string Nombre, string? Atributos, decimal FactorConversion);
    public record CodigoBarraDto(int ProductoId, string Codigo, string TipoCodigo, bool EsPrincipal);
    public record CodigoBarraInputDto(string Codigo, string TipoCodigo, bool EsPrincipal);
    public record PrecioInputDto(int ListaPrecioId, decimal Precio, decimal? PrecioMinimo, string? Moneda);
    public record CategoriaCatalogoDto(int Id, int? CategoriaPadreId, string Nombre, string? Descripcion, string? CodigoArancelario, bool Activo);
    public record MarcaCatalogoDto(int Id, string Nombre, bool Activo);
    public record UnidadCatalogoDto(int Id, string Nombre, string Abreviatura, bool Activo);
    public record RelacionProductoDto(int ProductoId, int RelacionadoId, string? Nota);
    public record ProductoProveedorDto(int ProductoId, int ProveedorId, string? CodigoEnProveedor, int Prioridad, decimal Precio, decimal DiasEntrega);
    // Eliminado IdDto duplicado - usar el definido en FacturacionController
}
