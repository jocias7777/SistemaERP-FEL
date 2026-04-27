using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SistemaERP.Data;

namespace SistemaERP.Controllers.Api
{
    [Authorize]
    [Route("api/dashboard")]
    [ApiController]
    public class DashboardApiController : ControllerBase
    {
        private readonly ApplicationDbContext _db;
        public DashboardApiController(ApplicationDbContext db) { _db = db; }

        [HttpGet("badge")]
        public async Task<IActionResult> Badge()
        {
            var cxcVencidas = await _db.CuentasPorCobrar.CountAsync(c => c.Estado == "VENCIDA");
            var aprobaciones = await _db.Requisiciones.CountAsync(r => r.Estado == "PENDIENTE")
                             + await _db.ComprasEncabezado.CountAsync(c => c.Estado == "PENDIENTE_APROBACION");
            return Ok(new { cxcVencidas, aprobaciones });
        }
    }
}