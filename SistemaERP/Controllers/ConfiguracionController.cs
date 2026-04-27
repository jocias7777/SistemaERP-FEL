using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SistemaERP.Data;
using SistemaERP.Models;

namespace SistemaERP.Controllers
{
    [Authorize]
    public class ConfiguracionController : Controller
    {
        private readonly ApplicationDbContext _db;

        public ConfiguracionController(ApplicationDbContext db)
        {
            _db = db;
        }

        [HttpGet]
        public async Task<IActionResult> Sucursales(string? q, string? estado, int? empresaId)
        {
            ViewData["Title"] = "Sucursales";
            ViewData["Breadcrumb"] = "Sistema › Configuración";

            await EnsureEmpresaBaseAsync();

            var model = new ConfigSucursalesViewModel
            {
                Q = q,
                Estado = estado,
                EmpresaId = empresaId,
                TotalSucursales = await _db.Sucursales.CountAsync(),
                SucursalesActivas = await _db.Sucursales.CountAsync(s => s.Activo),
                TotalEmpresas = await _db.Empresas.CountAsync(),
                Empresas = await _db.Empresas
                    .Where(e => e.Activo)
                    .OrderBy(e => e.Nombre)
                    .Select(e => new EmpresaOptionVm
                    {
                        Id = e.Id,
                        Nombre = e.Nombre
                    })
                    .ToListAsync()
            };

            var sucursalesQuery = _db.Sucursales
                .Include(s => s.Empresa)
                .Include(s => s.Cajas)
                .Include(s => s.Bodegas)
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(q))
            {
                sucursalesQuery = sucursalesQuery.Where(s =>
                    s.Nombre.Contains(q) ||
                    s.Codigo.Contains(q) ||
                    s.Direccion.Contains(q) ||
                    (s.Telefono != null && s.Telefono.Contains(q)) ||
                    s.Empresa!.Nombre.Contains(q));
            }

            if (estado == "activo") sucursalesQuery = sucursalesQuery.Where(s => s.Activo);
            if (estado == "inactivo") sucursalesQuery = sucursalesQuery.Where(s => !s.Activo);
            if (empresaId.HasValue) sucursalesQuery = sucursalesQuery.Where(s => s.EmpresaId == empresaId.Value);

            model.Sucursales = await sucursalesQuery
                .OrderBy(s => s.Empresa!.Nombre)
                .ThenBy(s => s.Nombre)
                .Select(s => new SucursalListadoVm
                {
                    Id = s.Id,
                    EmpresaId = s.EmpresaId,
                    EmpresaNombre = s.Empresa != null ? s.Empresa.Nombre : "",
                    Nombre = s.Nombre,
                    Codigo = s.Codigo,
                    Direccion = s.Direccion,
                    Telefono = s.Telefono,
                    Activo = s.Activo,
                    TotalCajas = s.Cajas.Count(),
                    TotalBodegas = s.Bodegas.Count()
                })
                .ToListAsync();

            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> GuardarSucursal([FromBody] SucursalCatalogoDto dto)
        {
            await EnsureEmpresaBaseAsync();

            if (string.IsNullOrWhiteSpace(dto.Nombre))
                return Json(new { ok = false, msg = "El nombre de la sucursal es obligatorio." });
            if (string.IsNullOrWhiteSpace(dto.Codigo))
                return Json(new { ok = false, msg = "El código de la sucursal es obligatorio." });
            if (string.IsNullOrWhiteSpace(dto.Direccion))
                return Json(new { ok = false, msg = "La dirección de la sucursal es obligatoria." });

            var empresaId = dto.EmpresaId;
            if (empresaId <= 0)
            {
                empresaId = await _db.Empresas
                    .Where(e => e.Activo)
                    .OrderBy(e => e.Id)
                    .Select(e => e.Id)
                    .FirstOrDefaultAsync();
            }

            if (empresaId <= 0 || !await _db.Empresas.AnyAsync(e => e.Id == empresaId && e.Activo))
                return Json(new { ok = false, msg = "La empresa seleccionada no es válida." });

            var nombre = dto.Nombre.Trim();
            var codigo = dto.Codigo.Trim().ToUpper();
            var direccion = dto.Direccion.Trim();
            var telefono = string.IsNullOrWhiteSpace(dto.Telefono) ? null : dto.Telefono.Trim();

            if (await _db.Sucursales.AnyAsync(s => s.Codigo == codigo && s.Id != dto.Id))
                return Json(new { ok = false, msg = "Ya existe una sucursal con ese código." });

            if (await _db.Sucursales.AnyAsync(s => s.EmpresaId == empresaId && s.Nombre == nombre && s.Id != dto.Id))
                return Json(new { ok = false, msg = "Ya existe una sucursal con ese nombre en la empresa seleccionada." });

            Sucursal sucursal;
            if (dto.Id > 0)
            {
                sucursal = await _db.Sucursales.FindAsync(dto.Id) ?? new Sucursal();
                if (sucursal.Id == 0)
                    return Json(new { ok = false, msg = "Sucursal no encontrada." });
            }
            else
            {
                sucursal = new Sucursal();
                _db.Sucursales.Add(sucursal);
            }

            sucursal.EmpresaId = empresaId;
            sucursal.Nombre = nombre;
            sucursal.Codigo = codigo;
            sucursal.Direccion = direccion;
            sucursal.Telefono = telefono;
            sucursal.Activo = dto.Activo;

            await _db.SaveChangesAsync();
            return Json(new { ok = true, msg = dto.Id > 0 ? "Sucursal actualizada correctamente." : "Sucursal creada correctamente." });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ToggleSucursal([FromBody] ConfigIdDto dto)
        {
            var sucursal = await _db.Sucursales
                .Include(s => s.Cajas)
                .FirstOrDefaultAsync(s => s.Id == dto.Id);

            if (sucursal == null)
                return Json(new { ok = false, msg = "Sucursal no encontrada." });

            if (sucursal.Activo)
            {
                var cajasAbiertas = await _db.SesionesCaja.AnyAsync(se =>
                    se.Estado == "ABIERTA" &&
                    sucursal.Cajas.Select(c => c.Id).Contains(se.CajaId));

                if (cajasAbiertas)
                    return Json(new { ok = false, msg = "No puedes desactivar una sucursal que tiene cajas con sesión abierta." });
            }

            sucursal.Activo = !sucursal.Activo;
            await _db.SaveChangesAsync();

            return Json(new
            {
                ok = true,
                activo = sucursal.Activo,
                msg = sucursal.Activo ? "Sucursal activada correctamente." : "Sucursal desactivada correctamente."
            });
        }

        private async Task EnsureEmpresaBaseAsync()
        {
            var existeEmpresa = await _db.Empresas.AnyAsync();
            if (existeEmpresa) return;

            _db.Empresas.Add(new Empresa
            {
                Nombre = "Empresa principal",
                NIT = "CF",
                Direccion = "Pendiente de configurar",
                MonedaBase = "GTQ",
                TipoCambioBase = 1,
                RegimenFiscal = "GENERAL",
                UsaFEL = true,
                Activo = true
            });

            await _db.SaveChangesAsync();
        }
    }

    public record SucursalCatalogoDto(int Id, int EmpresaId, string Nombre, string Codigo, string Direccion, string? Telefono, bool Activo);
    public record ConfigIdDto(int Id);
}
