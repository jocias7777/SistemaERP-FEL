namespace SistemaERP.Models
{
    public class POSCajasViewModel
    {
        public string? Q { get; set; }
        public string? Estado { get; set; }
        public int? SucursalId { get; set; }

        public int TotalCajas { get; set; }
        public int CajasActivas { get; set; }
        public int CajasConSesionAbierta { get; set; }

        public List<SucursalOptionVm> Sucursales { get; set; } = new();
        public List<CajaListadoVm> Cajas { get; set; } = new();
    }

    public class SucursalOptionVm
    {
        public int Id { get; set; }
        public string Nombre { get; set; } = "";
    }

    public class CajaListadoVm
    {
        public int Id { get; set; }
        public string Nombre { get; set; } = "";
        public string Codigo { get; set; } = "";
        public int SucursalId { get; set; }
        public string SucursalNombre { get; set; } = "";
        public bool Activo { get; set; }
        public bool TieneSesionAbierta { get; set; }
        public string? UsuarioSesion { get; set; }
    }
}
