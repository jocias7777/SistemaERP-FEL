using DocumentFormat.OpenXml.Spreadsheet;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using SistemaERP.Data;
using SistemaERP.Models;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));

builder.Services.AddIdentity<ApplicationUser, IdentityRole>(options =>
{
    options.SignIn.RequireConfirmedAccount = false;
    options.Password.RequireDigit = true;
    options.Password.RequiredLength = 8;
    options.Password.RequireUppercase = false;
    options.Password.RequireNonAlphanumeric = false;
    options.Lockout.MaxFailedAccessAttempts = 5;
    options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
})
.AddEntityFrameworkStores<ApplicationDbContext>()
.AddDefaultTokenProviders();

builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/Auth/Login";
    options.LogoutPath = "/Auth/Logout";
    options.AccessDeniedPath = "/Auth/AccesoDenegado";
    options.ExpireTimeSpan = TimeSpan.FromHours(8);
    options.SlidingExpiration = true;
});

builder.Services.AddControllersWithViews();
builder.Services.AddSession();
builder.Services.AddHttpContextAccessor();

builder.Services.AddScoped<SistemaERP.Services.DashboardService>();
builder.Services.AddScoped<SistemaERP.Services.ProductosService>();
builder.Services.AddHttpClient();
builder.Services.AddScoped<SistemaERP.Services.CertificadorFactory>();
builder.Services.AddScoped<SistemaERP.Services.FELService>();
builder.Services.AddScoped<SistemaERP.Services.ClientesService>();
builder.Services.AddScoped<SistemaERP.Services.ComprasService>();
builder.Services.AddScoped<SistemaERP.Services.CobrosService>();

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseRouting();
app.UseSession();
app.UseAuthentication();
app.UseAuthorization();

app.MapControllerRoute(
    name: "dashboard",
    pattern: "Dashboard/{action=Index}/{id?}",
    defaults: new { controller = "Dashboard", action = "Index" });
app.MapControllerRoute(
    name: "productos",
    pattern: "Productos/{action=Index}/{id?}",
    defaults: new { controller = "Productos", action = "Index" });
app.MapControllerRoute(
    name: "clientes",
    pattern: "Clientes/{action=Index}/{id?}",
    defaults: new { controller = "Clientes", action = "Index" });
app.MapControllerRoute(
    name: "facturacion",
    pattern: "Facturacion/{action=Index}/{id?}",
    defaults: new { controller = "Facturacion", action = "Index" });
app.MapControllerRoute(
    name: "proveedores",
    pattern: "Proveedores/{action=Index}/{id?}",
    defaults: new { controller = "Proveedores", action = "Index" });
app.MapControllerRoute(
    name: "compras",
    pattern: "Compras/{action=Index}/{id?}",
    defaults: new { controller = "Compras", action = "Index" });
app.MapControllerRoute(
    name: "requisiciones",
    pattern: "Requisiciones/{action=Index}/{id?}",
    defaults: new { controller = "Requisiciones", action = "Index" });
app.MapControllerRoute(
    name: "importaciones",
    pattern: "Importaciones/{action=Index}/{id?}",
    defaults: new { controller = "Importaciones", action = "Index" });
app.MapControllerRoute(
    name: "cuentasCobrar",
    pattern: "CuentasCobrar/{action=Index}/{id?}",
    defaults: new { controller = "CuentasCobrar", action = "Index" });
app.MapControllerRoute(
    name: "cuentasPagar",
    pattern: "CuentasPagar/{action=Index}/{id?}",
    defaults: new { controller = "CuentasPagar", action = "Index" });
app.MapControllerRoute(
    name: "tesoreria",
    pattern: "Tesoreria/{action=Index}/{id?}",
    defaults: new { controller = "Tesoreria", action = "Index" });

app.MapControllers();
app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Auth}/{action=Login}/{id?}");

// Ya existen los DbSets, solo mapear las rutas
app.MapControllerRoute("despacho", "Despacho/{action=Pedidos}/{id?}", new { controller = "Despacho" });
app.MapControllerRoute("bodegas", "Bodegas/{action=Index}/{id?}", new { controller = "Bodegas" });
app.MapControllerRoute("librotributario", "LibroTributario/{action=Index}/{id?}", new { controller = "LibroTributario" });
app.MapControllerRoute("garantias", "Garantias/{action=Index}/{id?}", new { controller = "Garantias" });
app.MapControllerRoute("comisiones", "Comisiones/{action=Index}/{id?}", new { controller = "Comisiones" });
app.MapControllerRoute("reportes", "Reportes/{action=Financiero}/{id?}", new { controller = "Reportes" });
app.MapControllerRoute("cuentasPagar", "CuentasPagar/{action=Index}/{id?}", new { controller = "CuentasPagar" });
app.MapControllerRoute("tesoreria", "Tesoreria/{action=Index}/{id?}", new { controller = "Tesoreria" });

// Seed inicial
using (var scope = app.Services.CreateScope())
{
    var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
    var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
    await SeedData.InicializarAsync(roleManager, userManager);
}

app.Run();
