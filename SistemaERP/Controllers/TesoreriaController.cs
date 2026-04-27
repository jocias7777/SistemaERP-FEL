using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SistemaERP.Data;
using SistemaERP.Models;

namespace SistemaERP.Controllers
{
    [Authorize]
    public class TesoreriaController : Controller
    {
        private readonly ApplicationDbContext _db;
        public TesoreriaController(ApplicationDbContext db) { _db = db; }

        public async Task<IActionResult> Index()
        {
            ViewData["Title"] = "Tesorería";
            ViewData["Breadcrumb"] = "Finanzas";

            var cuentas = await _db.CuentasBancarias.Where(c => c.Activo).ToListAsync();
            var cheques = await _db.ChequesEmitidos.Where(c => c.Estado == "EMITIDO").Include(c => c.Cuenta).Take(50).ToListAsync();
            var chPosfech = await _db.AbonosCuentas
                .Include(a => a.Cuenta).ThenInclude(cx => cx!.Cliente)
                .Where(a => a.EsPosfechado && a.Estado == "APLICADO")
                .OrderBy(a => a.FechaCheque)
                .Take(30).ToListAsync();

            // Proyección 30 días
            var proyeccion = await GenerarProyeccionAsync();

            // KPIs
            var totalSaldoContable = cuentas.Sum(c => c.SaldoContable);
            var totalSaldoBancario = cuentas.Sum(c => c.SaldoBancario);
            var chequesEnTransito = await _db.ChequesEmitidos.Where(c => c.Estado == "EMITIDO").SumAsync(c => (decimal?)c.Monto) ?? 0;

            ViewBag.Cuentas = cuentas;
            ViewBag.ChequesEmitidos = cheques;
            ViewBag.ChequesPosfechados = chPosfech;
            ViewBag.Proyeccion = proyeccion;
            ViewBag.TotalContable = totalSaldoContable;
            ViewBag.TotalBancario = totalSaldoBancario;
            ViewBag.ChequesTransito = chequesEnTransito;
            return View();
        }

        // ── CUENTA BANCARIA CRUD ──────────────────────────────
        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> CrearCuenta([FromBody] CuentaBancariaDto dto)
        {
            var c = new CuentaBancaria
            {
                EmpresaId = 1,
                NombreBanco = dto.NombreBanco,
                NumeroCuenta = dto.NumeroCuenta,
                TipoCuenta = dto.TipoCuenta,
                Moneda = dto.Moneda,
                SaldoContable = dto.SaldoInicial,
                SaldoBancario = dto.SaldoInicial,
                Activo = true
            };
            _db.CuentasBancarias.Add(c);
            await _db.SaveChangesAsync();
            return Json(new { ok = true, msg = "Cuenta bancaria creada.", id = c.Id });
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> ActualizarSaldoBancario([FromBody] SaldoBancarioDto dto)
        {
            var c = await _db.CuentasBancarias.FindAsync(dto.CuentaId);
            if (c == null) return Json(new { ok = false });
            c.SaldoBancario = dto.SaldoBancario;
            await _db.SaveChangesAsync();
            return Json(new { ok = true, diferencia = c.SaldoBancario - c.SaldoContable });
        }

        // ── CONCILIACIÓN BANCARIA ─────────────────────────────
        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> CrearConciliacion([FromBody] ConciliacionDto dto)
        {
            var conc = new ConciliacionBancaria
            {
                CuentaId = dto.CuentaId,
                Mes = dto.Mes,
                Anio = dto.Anio,
                SaldoEstadoCuenta = dto.SaldoEstadoCuenta,
                SaldoLibros = dto.SaldoLibros,
                Diferencia = dto.SaldoEstadoCuenta - dto.SaldoLibros,
                Estado = "EN_PROCESO",
                Fecha = DateTime.Now
            };
            _db.ConciliacionesBancarias.Add(conc);
            await _db.SaveChangesAsync();
            return Json(new { ok = true, id = conc.Id, diferencia = conc.Diferencia });
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> FirmarConciliacion([FromBody] TesoreriaIdDto dto)
        {
            var c = await _db.ConciliacionesBancarias.FindAsync(dto.Id);
            if (c == null) return Json(new { ok = false });
            c.Estado = "FIRMADA";
            c.AprobadoPor = User.Identity?.Name;
            await _db.SaveChangesAsync();
            return Json(new { ok = true, msg = "Conciliación firmada y archivada." });
        }

        [HttpGet]
        public async Task<IActionResult> Conciliaciones(int cuentaId)
        {
            var lista = await _db.ConciliacionesBancarias
                .Where(c => c.CuentaId == cuentaId)
                .OrderByDescending(c => c.Anio).ThenByDescending(c => c.Mes)
                .Take(24)
                .Select(c => new {
                    c.Id,
                    c.Mes,
                    c.Anio,
                    c.Estado,
                    c.SaldoEstadoCuenta,
                    c.SaldoLibros,
                    c.Diferencia,
                    c.AprobadoPor,
                    fecha = c.Fecha.ToString("dd/MM/yyyy")
                }).ToListAsync();
            return Json(lista);
        }

        // ── CHEQUES POSFECHADOS ───────────────────────────────
        [HttpGet]
        public async Task<IActionResult> ChequesProximos(int dias = 7)
        {
            var hasta = DateTime.Today.AddDays(dias);
            var cheques = await _db.AbonosCuentas
                .Include(a => a.Cuenta).ThenInclude(c => c!.Cliente)
                .Where(a => a.EsPosfechado && a.Estado == "APLICADO" &&
                            a.FechaCheque.HasValue && a.FechaCheque.Value.Date <= hasta)
                .OrderBy(a => a.FechaCheque)
                .Select(a => new {
                    a.Id,
                    cliente = a.Cuenta!.Cliente!.NombreComercial,
                    a.NumeroCheque,
                    a.Monto,
                    fechaCheque = a.FechaCheque!.Value.ToString("dd/MM/yyyy"),
                    diasRestantes = (a.FechaCheque.Value.Date - DateTime.Today).Days
                }).ToListAsync();
            return Json(cheques);
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> MarcarChequeDepositado([FromBody] TesoreriaIdDto dto)
        {
            var a = await _db.AbonosCuentas.FindAsync(dto.Id);
            if (a == null) return Json(new { ok = false });
            a.NumeroCheque = "DEPOSITADO"; // marcador
            await _db.SaveChangesAsync();
            return Json(new { ok = true, msg = "Cheque marcado como depositado." });
        }

        // ── PROYECCIÓN DE SALDO ───────────────────────────────
        private async Task<List<ProyeccionDia>> GenerarProyeccionAsync()
        {
            var proyeccion = new List<ProyeccionDia>();
            var saldoBase = await _db.CuentasBancarias.SumAsync(c => (decimal?)c.SaldoContable) ?? 0;

            for (int i = 0; i <= 30; i++)
            {
                var fecha = DateTime.Today.AddDays(i);
                // Cobros esperados del día
                var cobrosEsperados = await _db.CuentasPorCobrar
                    .Where(c => c.FechaVencimiento.Date == fecha.Date && c.Estado == "VIGENTE")
                    .SumAsync(c => (decimal?)c.SaldoPendiente) ?? 0;
                // Cheques por depositar
                var chequesDepositar = await _db.AbonosCuentas
                    .Where(a => a.EsPosfechado && a.FechaCheque.HasValue &&
                                a.FechaCheque.Value.Date == fecha.Date && a.Estado == "APLICADO")
                    .SumAsync(a => (decimal?)a.Monto) ?? 0;
                // Pagos programados
                var pagosProgramados = await _db.CuentasPorPagar
                    .Where(c => c.FechaVencimiento.Date == fecha.Date && c.Estado == "VIGENTE")
                    .SumAsync(c => (decimal?)c.SaldoPendiente) ?? 0;

                saldoBase += cobrosEsperados + chequesDepositar - pagosProgramados;
                proyeccion.Add(new ProyeccionDia
                {
                    Fecha = fecha,
                    CobrosEsperados = cobrosEsperados + chequesDepositar,
                    PagosProgramados = pagosProgramados,
                    SaldoProyectado = saldoBase
                });
            }
            return proyeccion;
        }
    }

    public class ProyeccionDia
    {
        public DateTime Fecha { get; set; }
        public decimal CobrosEsperados { get; set; }
        public decimal PagosProgramados { get; set; }
        public decimal SaldoProyectado { get; set; }
    }

    public class CuentaBancariaDto { public string NombreBanco { get; set; } = ""; public string NumeroCuenta { get; set; } = ""; public string TipoCuenta { get; set; } = "MONETARIA"; public string Moneda { get; set; } = "GTQ"; public decimal SaldoInicial { get; set; } }
    public class SaldoBancarioDto { public int CuentaId { get; set; } public decimal SaldoBancario { get; set; } }
    public class ConciliacionDto { public int CuentaId { get; set; } public int Mes { get; set; } public int Anio { get; set; } public decimal SaldoEstadoCuenta { get; set; } public decimal SaldoLibros { get; set; } }
    public class TesoreriaIdDto { public int Id { get; set; } }
}