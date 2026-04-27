using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SistemaERP.Data;
using SistemaERP.Models;
using SistemaERP.Services;

namespace SistemaERP.Controllers
{
    [Authorize]
    public class CuentasPagarController : Controller
    {
        private readonly ApplicationDbContext _db;
        private readonly CobrosService _svc;
        public CuentasPagarController(ApplicationDbContext db, CobrosService svc)
        { _db = db; _svc = svc; }

        public async Task<IActionResult> Index(string? estado, int? proveedorId, int page = 1)
        {
            ViewData["Title"] = "Cuentas por Pagar";
            ViewData["Breadcrumb"] = "Compras";

            var query = _db.CuentasPorPagar
                .Include(c => c.Proveedor)
                .Include(c => c.Compra)
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(estado)) query = query.Where(c => c.Estado == estado);
            if (proveedorId.HasValue) query = query.Where(c => c.ProveedorId == proveedorId.Value);

            int total = await query.CountAsync();
            int pageSize = 25;
            var cxp = await query.OrderBy(c => c.FechaVencimiento)
                .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();

            var hoy = DateTime.Today;
            var en7Dias = hoy.AddDays(7);
            var en10Dias = hoy.AddDays(10);

            var kpis = new
            {
                total = await _db.CuentasPorPagar.Where(c => c.SaldoPendiente > 0).SumAsync(c => (decimal?)c.SaldoPendiente) ?? 0,
                vencida = await _db.CuentasPorPagar.Where(c => c.Estado == "VENCIDA").SumAsync(c => (decimal?)c.SaldoPendiente) ?? 0,
                semana = await _db.CuentasPorPagar.Where(c => c.Estado == "VIGENTE" && c.FechaVencimiento <= en7Dias).SumAsync(c => (decimal?)c.SaldoPendiente) ?? 0,
                prontoPago = await _db.CuentasPorPagar
                    .Include(c => c.Proveedor)
                    .Where(c => c.Estado == "VIGENTE" && c.FechaVencimiento > hoy && c.Proveedor!.PorcentajeDescuentoProntoPago > 0 && c.FechaVencimiento <= en10Dias.AddDays(20))
                    .CountAsync()
            };

            var proveedores = await _db.Proveedores.Where(p => p.Activo).ToListAsync();
            var cuentasBancarias = await _db.CuentasBancarias.Where(c => c.Activo).ToListAsync();

            ViewBag.CXP = cxp;
            ViewBag.Total = total;
            ViewBag.Page = page;
            ViewBag.PageSize = pageSize;
            ViewBag.Estado = estado;
            ViewBag.ProveedorId = proveedorId;
            ViewBag.Kpis = kpis;
            ViewBag.Proveedores = proveedores;
            ViewBag.CuentasBancarias = cuentasBancarias;
            return View();
        }

        // ── PROGRAMACIÓN DE PAGOS ─────────────────────────────
        [HttpGet]
        public async Task<IActionResult> Programacion(int semanas = 2)
        {
            var hasta = DateTime.Today.AddDays(semanas * 7);
            var pagos = await _db.CuentasPorPagar
                .Include(c => c.Proveedor)
                .Where(c => c.Estado == "VIGENTE" && c.FechaVencimiento <= hasta)
                .OrderBy(c => c.FechaVencimiento)
                .Select(c => new {
                    c.Id,
                    c.ProveedorId,
                    proveedor = c.Proveedor!.NombreComercial,
                    regimenProveedor = c.Proveedor.RegimenFiscal,
                    c.SaldoPendiente,
                    c.FechaVencimiento,
                    diasRestantes = (c.FechaVencimiento - DateTime.Today).Days,
                    pctDescProntoPago = c.Proveedor.PorcentajeDescuentoProntoPago,
                    diasDescPP = c.Proveedor.DiasDescuentoProntoPago,
                    tieneRetencion = c.Proveedor.RegimenFiscal == "PEQUEÑO",
                    montoRetencion = c.Proveedor.RegimenFiscal == "PEQUEÑO" ? Math.Round(c.SaldoPendiente * 0.05m, 2) : 0
                }).ToListAsync();

            return Json(pagos);
        }

        // ── REGISTRAR PAGO ────────────────────────────────────
        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> RegistrarPago([FromBody] PagoProveedorRegistroDto dto)
        {
            var cxp = await _db.CuentasPorPagar
                .Include(c => c.Proveedor)
                .FirstOrDefaultAsync(c => c.Id == dto.CuentaId);
            if (cxp == null) return Json(new { ok = false, msg = "Cuenta no encontrada." });

            decimal montoNeto = dto.Monto;

            // Aplicar retención si el proveedor es pequeño contribuyente
            decimal montoRetencion = 0;
            if (cxp.Proveedor?.RegimenFiscal == "PEQUEÑO")
            {
                montoRetencion = Math.Round(dto.Monto * 0.05m, 2);
                montoNeto = dto.Monto - montoRetencion;

                cxp.RetencionIVAAplicada = true;
                cxp.MontoRetencionIVA = montoRetencion;

                // Registrar retención
                _db.Retenciones.Add(new Retencion
                {
                    CompraId = cxp.CompraId,
                    TipoRetencion = "IVA",
                    NitRetenedor = cxp.Proveedor.NIT,
                    NombreRetenedor = cxp.Proveedor.NombreComercial,
                    BaseRetencion = dto.Monto,
                    PorcentajeRetencion = 5,
                    MontoRetencion = montoRetencion,
                    NumeroConstancia = $"RET-{DateTime.Now:yyyyMM}-{Guid.NewGuid().ToString("N")[..6].ToUpper()}",
                    Fecha = DateTime.Now,
                    Estado = "EMITIDA"
                });
            }

            // Aplicar descuento pronto pago
            decimal descuentoPP = 0;
            if (dto.AplicarDescuentoProntoPago && cxp.Proveedor != null)
            {
                descuentoPP = Math.Round(montoNeto * (cxp.Proveedor.PorcentajeDescuentoProntoPago / 100), 2);
                montoNeto -= descuentoPP;
            }

            _db.PagosProveedor.Add(new PagoProveedor
            {
                CuentaId = dto.CuentaId,
                Monto = dto.Monto,
                FormaPago = dto.FormaPago,
                NumeroCheque = dto.NumeroCheque,
                NumeroReferencia = dto.NumeroReferencia,
                CuentaBancariaId = dto.CuentaBancariaId,
                Estado = "EMITIDO",
                AprobadoPor = dto.Aprobado ? User.Identity?.Name : null,
                CreadoPor = User.Identity?.Name ?? "",
                Fecha = DateTime.Now
            });

            cxp.MontoPagado += dto.Monto;
            cxp.SaldoPendiente -= dto.Monto;
            if (cxp.SaldoPendiente <= 0.01m) cxp.Estado = "PAGADA";

            // Actualizar saldo cuenta bancaria
            if (dto.CuentaBancariaId > 0)
            {
                var cuenta = await _db.CuentasBancarias.FindAsync(dto.CuentaBancariaId);
                if (cuenta != null)
                {
                    cuenta.SaldoContable -= dto.Monto;
                    if (dto.FormaPago == "CHEQUE")
                    {
                        _db.ChequesEmitidos.Add(new ChequeEmitido
                        {
                            CuentaId = dto.CuentaBancariaId,
                            NumeroCheque = dto.NumeroCheque ?? "",
                            Beneficiario = cxp.Proveedor?.NombreComercial ?? "",
                            Monto = dto.Monto,
                            FechaEmision = DateTime.Now,
                            Estado = "EMITIDO"
                        });
                    }
                }
            }

            await _db.SaveChangesAsync();
            return Json(new
            {
                ok = true,
                msg = "Pago registrado.",
                montoRetencion,
                descuentoPP,
                montoNeto,
                saldoNuevo = cxp.SaldoPendiente
            });
        }

        // ── EVALUAR PRONTO PAGO ───────────────────────────────
        [HttpGet]
        public async Task<IActionResult> EvaluarProntoPago(int cuentaId)
        {
            var (conviene, ahorro, costoFin) = await _svc.EvaluarProntoPagoAsync(cuentaId);
            return Json(new { conviene, ahorro, costoFinanciero = costoFin });
        }
    }

    public class PagoProveedorRegistroDto
    {
        public int CuentaId { get; set; }
        public decimal Monto { get; set; }
        public string FormaPago { get; set; } = "TRANSFERENCIA";
        public string? NumeroCheque { get; set; }
        public string? NumeroReferencia { get; set; }
        public int CuentaBancariaId { get; set; }
        public bool AplicarDescuentoProntoPago { get; set; }
        public bool Aprobado { get; set; }
    }
}