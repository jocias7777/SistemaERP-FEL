namespace SistemaERP.Models
{
    public class Empresa
    {
        public int Id { get; set; }
        public string Nombre { get; set; } = "";
        public string NIT { get; set; } = "";
        public string Direccion { get; set; } = "";
        public string? Telefono { get; set; }
        public string? Email { get; set; }
        public string? Logo { get; set; }
        public string MonedaBase { get; set; } = "GTQ";
        public decimal TipoCambioBase { get; set; } = 1;
        public string RegimenFiscal { get; set; } = "GENERAL"; // GENERAL, PEQUEÑO
        public bool UsaFEL { get; set; } = true;
        public string? CertificadorFEL { get; set; }
        public bool Activo { get; set; } = true;
    }

    public class Sucursal
    {
        public int Id { get; set; }
        public int EmpresaId { get; set; }
        public string Nombre { get; set; } = "";
        public string Codigo { get; set; } = "";
        public string Direccion { get; set; } = "";
        public string? Telefono { get; set; }
        public bool Activo { get; set; } = true;
        public virtual Empresa? Empresa { get; set; }
        public virtual ICollection<Bodega> Bodegas { get; set; } = new List<Bodega>();
        public virtual ICollection<Caja> Cajas { get; set; } = new List<Caja>();
    }

    public class ConfiguracionFEL
    {
        public int Id { get; set; }
        public int EmpresaId { get; set; }
        public string Certificador { get; set; } = ""; // INFILE, DIGIFACT, G4S, FEL_GT
        public string UrlApi { get; set; } = "";
        public string Usuario { get; set; } = "";
        public string Llave { get; set; } = "";
        public string Ambiente { get; set; } = "certificacion"; // certificacion, produccion
        public bool Activo { get; set; } = true;
        public virtual Empresa? Empresa { get; set; }
    }

    public class TipoCambio
    {
        public int Id { get; set; }
        public string Moneda { get; set; } = "USD";
        public decimal Valor { get; set; }
        public DateTime Fecha { get; set; } = DateTime.Now;
        public string? Fuente { get; set; }
    }
}