using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SistemaERP.Services;

namespace SistemaERP.Controllers
{
    [Authorize]
    public class DashboardController : Controller
    {
        private readonly DashboardService _svc;
        public DashboardController(DashboardService svc) { _svc = svc; }

        public async Task<IActionResult> Index()
        {
            ViewData["Title"] = "Dashboard";
            var vm = await _svc.ObtenerDashboardAsync();
            return View(vm);
        }
    }
}