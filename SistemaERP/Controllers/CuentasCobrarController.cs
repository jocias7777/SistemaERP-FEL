using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SistemaERP.Data;
using SistemaERP.Models;
using SistemaERP.Services;

namespace SistemaERP.Controllers
{
    [Authorize]
    public class CuentasCobrarController : Controller
    {
        private readonly ApplicationDbContext _db;
        private readonly CobrosService _svc;
        public CuentasCobrarController(ApplicationDbContext db, CobrosService svc)
        { _db = db; _svc = svc; }

        // ── LISTADO ───────────────────────────────────────────
        public async Task<IActionResult> Index(string? estado, int? clienteId, int? cobradorId, int page = 1)
        {
            ViewData["Title"] = "Cuentas por Cobrar";
            ViewData["Breadcrumb"] = "Clientes";

            var query = _db.CuentasPorCobrar
                .Include(c => c.Cliente)
                .Include(c => c.Venta)
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(estado)) query = query.Where(c => c.Estado == estado);
            if (clienteId.HasValue) query = query.Where(c => c.ClienteId == clienteId.Value);

            int total = await query.CountAsync();
            int pageSize = 25;
            var cxc = await query.OrderByDescending(c => c.FechaVencimiento)
                .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();

            // KPIs
            var hoy = DateTime.Today;
            var kpis = new
            {
                total = await _db.CuentasPorCobrar.Where(c => c.SaldoPendiente > 0).SumAsync(c => (decimal?)c.SaldoPendiente) ?? 0,
                vencida = await _db.CuentasPorCobrar.Where(c => c.Estado == "VENCIDA").SumAsync(c => (decimal?)c.SaldoPendiente) ?? 0,
                corriente = await _db.CuentasPorCobrar.Where(c => c.Estado == "VIGENTE").SumAsync(c => (decimal?)c.SaldoPendiente) ?? 0,
                judicial = await _db.CuentasPorCobrar.CountAsync(c => c.Estado == "JUDICIAL"),
                chequesPendientes = await _db.AbonosCuentas
                    .Where(a => a.EsPosfechado && a.Estado == "APLICADO" && !a.NumeroCheque.Equals("DEPOSITADO"))
                    .CountAsync()
            };

            var antigüedad = await _svc.ObtenerAntiguedadAsync();
            var clientes = await _db.Clientes.Where(c => c.Activo).Take(200).ToListAsync();
            var vendedores = await _db.Users.Where(u => u.Activo).ToListAsync();
            var acuerdosPago = await _db.AcuerdosPago.Where(a => a.Estado == "VIGENTE")
                .Include(a => a.Cliente).ToListAsync();

            ViewBag.CXC = cxc;
            ViewBag.Total = total;
            ViewBag.Page = page;
            ViewBag.PageSize = pageSize;
            ViewBag.Estado = estado;
            ViewBag.ClienteId = clienteId;
            ViewBag.Kpis = kpis;
            ViewBag.Antiguedad = antigüedad;
            ViewBag.Clientes = clientes;
            ViewBag.Vendedores = vendedores;
            ViewBag.AcuerdosPago = acuerdosPago;
            return View();
        }

        // ── REGISTRAR ABONO ───────────────────────────────────
        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> RegistrarAbono([FromBody] AbonoDto dto)
        {
            var cxc = await _db.CuentasPorCobrar
                .Include(c => c.Cliente)
                .FirstOrDefaultAsync(c => c.Id == dto.CuentaId);
            if (cxc == null) return Json(new { ok = false, msg = "Cuenta no encontrada." });
            if (dto.Monto <= 0 || dto.Monto > cxc.SaldoPendiente)
                return Json(new { ok = false, msg = $"Monto inválido. Saldo pendiente: Q {cxc.SaldoPendiente:N2}" });

            var abono = new AbonoCuenta
            {
                CuentaId = dto.CuentaId,
                Monto = dto.Monto,
                FormaPago = dto.FormaPago,
                Referencia = dto.Referencia,
                NumeroCheque = dto.NumeroCheque,
                FechaCheque = dto.FechaCheque,
                EsPosfechado = dto.EsPosfechado,
                Estado = "APLICADO",
                CreadoPor = User.Identity?.Name ?? "",
                Fecha = DateTime.Now
            };
            _db.AbonosCuentas.Add(abono);

            cxc.MontoPagado += dto.Monto;
            cxc.SaldoPendiente -= dto.Monto;

            if (cxc.SaldoPendiente <= 0.01m)
            {
                cxc.Estado = "PAGADA";
                // Actualizar saldo cliente
                if (cxc.Cliente != null) cxc.Cliente.SaldoPendiente -= dto.Monto;
            }

            await _db.SaveChangesAsync();
            return Json(new { ok = true, msg = "Abono registrado correctamente.", saldoNuevo = cxc.SaldoPendiente });
        }

        // ── CHEQUE DEVUELTO ───────────────────────────────────
        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> ChequeDevuelto([FromBody] ChequeDevueltoDto dto)
        {
            var abono = await _db.AbonosCuentas
                .Include(a => a.Cuenta).ThenInclude(c => c!.Cliente)
                .FirstOrDefaultAsync(a => a.Id == dto.AbonoId);
            if (abono == null) return Json(new { ok = false, msg = "Abono no encontrado." });

            // Revertir el abono
            abono.Estado = "REVERTIDO";
            var cxc = abono.Cuenta;
            if (cxc != null)
            {
                cxc.MontoPagado -= abono.Monto;
                cxc.SaldoPendiente += abono.Monto;
                cxc.Estado = "VENCIDA";

                // Cargo por cheque devuelto
                if (dto.CargoDevolucion > 0)
                {
                    // Crear nueva CxC por el cargo
                    _db.CuentasPorCobrar.Add(new CuentaPorCobrar
                    {
                        ClienteId = cxc.ClienteId,
                        VentaId = cxc.VentaId,
                        MontoOriginal = dto.CargoDevolucion,
                        MontoPagado = 0,
                        SaldoPendiente = dto.CargoDevolucion,
                        FechaVencimiento = DateTime.Today,
                        Estado = "VENCIDA"
                    });
                }

                // Bloqueo preventivo del cliente
                if (cxc.Cliente != null)
                {
                    cxc.Cliente.SaldoPendiente += abono.Monto;
                    cxc.Cliente.EstadoCredito = "BLOQUEADO_PARCIAL";
                    cxc.Cliente.MotivoBloqueo = $"Cheque #{abono.NumeroCheque} devuelto el {DateTime.Today:dd/MM/yyyy}";
                }
            }
            await _db.SaveChangesAsync();
            return Json(new { ok = true, msg = "Cheque devuelto procesado. Cliente bloqueado preventivamente." });
        }

        // ── ACUERDO DE PAGO ───────────────────────────────────
        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> CrearAcuerdoPago([FromBody] AcuerdoPagoDto dto)
        {
            var acuerdo = new AcuerdoPago
            {
                ClienteId = dto.ClienteId,
                MontoTotal = dto.MontoTotal,
                NumeroCuotas = dto.NumeroCuotas,
                Estado = "VIGENTE",
                Observaciones = dto.Observaciones,
                FechaAcuerdo = DateTime.Now,
                AprobadoPor = User.Identity?.Name
            };
            _db.AcuerdosPago.Add(acuerdo);
            await _db.SaveChangesAsync();

            // Generar cuotas
            var montoCuota = Math.Round(dto.MontoTotal / dto.NumeroCuotas, 2);
            var fechaInicio = DateTime.Today.AddDays(dto.DiasEntresCuotas);
            for (int i = 1; i <= dto.NumeroCuotas; i++)
            {
                _db.CuotasAcuerdoPago.Add(new CuotaAcuerdoPago
                {
                    AcuerdoId = acuerdo.Id,
                    NumeroCuota = i,
                    Monto = i == dto.NumeroCuotas
                        ? dto.MontoTotal - (montoCuota * (dto.NumeroCuotas - 1))
                        : montoCuota,
                    FechaVencimiento = fechaInicio.AddDays(dto.DiasEntresCuotas * (i - 1)),
                    Estado = "PENDIENTE"
                });
            }
            await _db.SaveChangesAsync();

            // Marcar CxC relacionadas en acuerdo
            if (dto.CuentasIds?.Any() == true)
            {
                await _db.CuentasPorCobrar
                    .Where(c => dto.CuentasIds.Contains(c.Id))
                    .ExecuteUpdateAsync(s => s.SetProperty(c => c.EnAcuerdoPago, true));
            }
            return Json(new { ok = true, msg = "Acuerdo de pago creado.", id = acuerdo.Id });
        }

        // ── CASTIGO DE CARTERA ────────────────────────────────
        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> CastigarCartera([FromBody] CastigoDto dto)
        {
            var cxc = await _db.CuentasPorCobrar
                .Include(c => c.Cliente)
                .FirstOrDefaultAsync(c => c.Id == dto.CuentaId);
            if (cxc == null) return Json(new { ok = false, msg = "No encontrada." });

            cxc.Estado = "CASTIGADA";
            if (cxc.Cliente != null)
            {
                cxc.Cliente.SaldoPendiente -= cxc.SaldoPendiente;
                cxc.Cliente.SaldoPendiente = Math.Max(0, cxc.Cliente.SaldoPendiente);
            }

            await _db.SaveChangesAsync();
            return Json(new { ok = true, msg = "Cartera castigada. Requiere aprobación de gerencia." });
        }

        // ── COBRO JUDICIAL ────────────────────────────────────
        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> PasarJudicial([FromBody] JudicialDto dto)
        {
            var cxc = await _db.CuentasPorCobrar.FindAsync(dto.CuentaId);
            if (cxc == null) return Json(new { ok = false });
            cxc.Estado = "JUDICIAL";
            await _db.SaveChangesAsync();
            return Json(new { ok = true, msg = "Cuenta marcada para cobro judicial." });
        }

        // ── CARTA DE COBRO ────────────────────────────────────
        [HttpGet]
        public async Task<IActionResult> CartaCobro(int clienteId)
        {
            var cliente = await _db.Clientes.FindAsync(clienteId);
            if (cliente == null) return NotFound();

            var cxcVencidas = await _db.CuentasPorCobrar
                .Where(c => c.ClienteId == clienteId && c.Estado == "VENCIDA")
                .ToListAsync();

            if (!cxcVencidas.Any()) return Json(new { ok = false, msg = "Sin cuentas vencidas." });

            var saldo = cxcVencidas.Sum(c => c.SaldoPendiente);
            var maxDias = cxcVencidas.Max(c => c.DiasVencida);
            var carta = _svc.GenerarCartaCobro(cliente, saldo, maxDias);

            return Json(new { ok = true, carta, saldo, diasMora = maxDias, clienteNombre = cliente.NombreComercial });
        }

        // ── ANTIGÜEDAD DE SALDOS ──────────────────────────────
        [HttpGet]
        public async Task<IActionResult> Antiguedad()
        {
            var data = await _svc.ObtenerAntiguedadAsync();
            return Json(data);
        }

        // ── ACTUALIZAR DÍAS VENCIDA (job) ─────────────────────
        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> ActualizarMora()
        {
            var hoy = DateTime.Today;
            var cxcs = await _db.CuentasPorCobrar.Where(c => c.Estado == "VIGENTE" || c.Estado == "VENCIDA").ToListAsync();
            foreach (var c in cxcs)
            {
                c.DiasVencida = c.FechaVencimiento < hoy ? (hoy - c.FechaVencimiento.Date).Days : 0;
                c.Estado = c.DiasVencida > 0 ? "VENCIDA" : "VIGENTE";
            }
            await _db.SaveChangesAsync();
            return Json(new { ok = true, actualizadas = cxcs.Count });
        }
    }

    // DTOs CxC
    public class AbonoDto
    {
        public int CuentaId { get; set; }
        public decimal Monto { get; set; }
        public string FormaPago { get; set; } = "EFECTIVO";
        public string? Referencia { get; set; }
        public string? NumeroCheque { get; set; }
        public DateTime? FechaCheque { get; set; }
        public bool EsPosfechado { get; set; }
    }
    public class ChequeDevueltoDto { public int AbonoId { get; set; } public decimal CargoDevolucion { get; set; } }
    public class AcuerdoPagoDto { public int ClienteId { get; set; } public decimal MontoTotal { get; set; } public int NumeroCuotas { get; set; } public int DiasEntresCuotas { get; set; } = 30; public string? Observaciones { get; set; } public List<int>? CuentasIds { get; set; } }
    public class CastigoDto { public int CuentaId { get; set; } public string? Motivo { get; set; } }
    public class JudicialDto { public int CuentaId { get; set; } public string? Abogado { get; set; } }
}