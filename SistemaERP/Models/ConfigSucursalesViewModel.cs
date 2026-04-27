namespace SistemaERP.Models
{
    public class ConfigSucursalesViewModel
    {
        public string? Q { get; set; }
        public string? Estado { get; set; }
        public int? EmpresaId { get; set; }

        public int TotalSucursales { get; set; }
        public int SucursalesActivas { get; set; }
        public int TotalEmpresas { get; set; }

        public List<EmpresaOptionVm> Empresas { get; set; } = new();
        public List<SucursalListadoVm> Sucursales { get; set; } = new();
    }

    public class EmpresaOptionVm
    {
        public int Id { get; set; }
        public string Nombre { get; set; } = "";
    }

    public class SucursalListadoVm
    {
        public int Id { get; set; }
        public int EmpresaId { get; set; }
        public string EmpresaNombre { get; set; } = "";
        public string Nombre { get; set; } = "";
        public string Codigo { get; set; } = "";
        public string Direccion { get; set; } = "";
        public string? Telefono { get; set; }
        public bool Activo { get; set; }
        public int TotalCajas { get; set; }
        public int TotalBodegas { get; set; }
    }
}
