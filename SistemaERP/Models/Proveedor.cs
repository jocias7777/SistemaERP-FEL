namespace SistemaERP.Models
{
    public class Proveedor
    {
        public int Id { get; set; }
        public string TipoPersona { get; set; } = "JURIDICA";
        public string NIT { get; set; } = "";
        public string NombreComercial { get; set; } = "";
        public string RazonSocial { get; set; } = "";
        public string? Direccion { get; set; }
        public string? Pais { get; set; } = "GT";
        public string? Telefono { get; set; }
        public string? Email { get; set; }
        public string? EmailOrdenes { get; set; }
        public string RegimenFiscal { get; set; } = "GENERAL";
        public bool EsExtranjero { get; set; }
        public string? Moneda { get; set; } = "GTQ";
        public int? AgentAduanalId { get; set; }
        public int DiasCredito { get; set; } = 30;
        public decimal LimiteCredito { get; set; }
        public string? CondicionesComerciales { get; set; }
        public decimal PorcentajeDescuentoVolumen { get; set; }
        public decimal PorcentajeDescuentoProntoPago { get; set; }
        public int DiasDescuentoProntoPago { get; set; }
        public string? PoliticaDevoluciones { get; set; }
        public decimal CalificacionPromedio { get; set; }
        public string EstadoHomologacion { get; set; } = "APROBADO"; // PENDIENTE, APROBADO, SUSPENDIDO
        public bool Activo { get; set; } = true;
        public DateTime FechaCreacion { get; set; } = DateTime.Now;
        public virtual ICollection<ProductoProveedor> Productos { get; set; } = new List<ProductoProveedor>();
        public virtual ICollection<CompraEncabezado> Compras { get; set; } = new List<CompraEncabezado>();
        public virtual ICollection<EvaluacionProveedor> Evaluaciones { get; set; } = new List<EvaluacionProveedor>();
    }

    public class EvaluacionProveedor
    {
        public int Id { get; set; }
        public int ProveedorId { get; set; }
        public int? CompraId { get; set; }
        public decimal CalificacionEntrega { get; set; } // 1-5
        public decimal CalificacionCalidad { get; set; }
        public decimal CalificacionCompletitud { get; set; }
        public decimal CalificacionGeneral { get; set; }
        public string? Comentarios { get; set; }
        public string CreadoPor { get; set; } = "";
        public DateTime Fecha { get; set; } = DateTime.Now;
        public virtual Proveedor? Proveedor { get; set; }
    }
}