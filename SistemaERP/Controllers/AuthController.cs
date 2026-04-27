using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using SistemaERP.Models;

namespace SistemaERP.Controllers
{
    public class AuthController : Controller
    {
        private readonly SignInManager<ApplicationUser> _signInManager;
        private readonly UserManager<ApplicationUser> _userManager;

        public AuthController(SignInManager<ApplicationUser> signInManager, UserManager<ApplicationUser> userManager)
        {
            _signInManager = signInManager;
            _userManager = userManager;
        }

        [HttpGet]
        public IActionResult Login(string? returnUrl = null)
        {
            if (User.Identity?.IsAuthenticated == true) return RedirectToAction("Index", "Dashboard");
            ViewBag.ReturnUrl = returnUrl;
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Login(string email, string password, bool recordar, string? returnUrl = null)
        {
            ViewBag.ReturnUrl = returnUrl;
            var result = await _signInManager.PasswordSignInAsync(email, password, recordar, lockoutOnFailure: true);

            if (result.Succeeded)
                return string.IsNullOrWhiteSpace(returnUrl)
                    ? RedirectToAction("Index", "Dashboard")
                    : LocalRedirect(returnUrl);

            if (result.IsLockedOut)
                ViewBag.Error = "Cuenta bloqueada por múltiples intentos fallidos. Intente en 15 minutos.";
            else
                ViewBag.Error = "Correo o contraseña incorrectos.";

            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Logout()
        {
            await _signInManager.SignOutAsync();
            return RedirectToAction("Login");
        }

        public IActionResult AccesoDenegado() => View();
    }
}
