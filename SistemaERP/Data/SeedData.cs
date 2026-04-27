using Microsoft.AspNetCore.Identity;
using SistemaERP.Models;

namespace SistemaERP.Data
{
    public static class SeedData
    {
        public static async Task InicializarAsync(RoleManager<IdentityRole> roleManager, UserManager<ApplicationUser> userManager)
        {
            string[] roles = {
                "SuperAdmin", "GerenteGeneral", "GerenteVentas", "GerenteCompras",
                "GerenteFinanciero", "JefeBodega", "Vendedor", "Cajero",
                "Bodeguero", "Cobrador", "Contador", "RRHH"
            };

            foreach (var rol in roles)
            {
                if (!await roleManager.RoleExistsAsync(rol))
                    await roleManager.CreateAsync(new IdentityRole(rol));
            }

            var adminEmail = "admin@sistemaerp.gt";
            if (await userManager.FindByEmailAsync(adminEmail) == null)
            {
                var admin = new ApplicationUser
                {
                    UserName = adminEmail,
                    Email = adminEmail,
                    NombreCompleto = "Administrador del Sistema",
                    Activo = true,
                    EmailConfirmed = true
                };
                var result = await userManager.CreateAsync(admin, "Admin@12345");
                if (result.Succeeded)
                    await userManager.AddToRoleAsync(admin, "SuperAdmin");
            }
        }
    }
}