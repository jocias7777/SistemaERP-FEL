namespace SistemaERP.Models
{
    public class DocumentoFEL
    {
        public int Id { get; set; }
        public int? VentaId { get; set; }
        public int? DevolucionId { get; set; }
        public string TipoDTE { get; set; } = "FACT";
        // FACT, FCAM, FPEQ, FCCA, FCEA, NABN, RDON, RECI, NDEB, NCRE, FESP
        public string Serie { get; set; } = "";
        public string Numero { get; set; } = "";
        public string? NumeroAutorizacion { get; set; }
        public DateTime? FechaAutorizacion { get; set; }
        public string Estado { get; set; } = "PENDIENTE"; // PENDIENTE, CERTIFICADO, ANULADO, RECHAZADO, CONTINGENCIA
        public string? ErrorDescripcion { get; set; }
        public string? XMLGenerado { get; set; }
        public string? XMLCertificado { get; set; }
        public string? Certificador { get; set; }
        public int? DocumentoAnuladoId { get; set; } // Para notas de crédito de anulación
        public bool EsAnulacion { get; set; }
        public DateTime Fecha { get; set; } = DateTime.Now;
        public virtual VentaEncabezado? Venta { get; set; }
        public virtual DocumentoFEL? DocumentoAnulado { get; set; }
    }

    public class Retencion
    {
        public int Id { get; set; }
        public int? VentaId { get; set; }
        public int? CompraId { get; set; }
        public string TipoRetencion { get; set; } = "IVA"; // IVA, ISR
        public string? NitRetenedor { get; set; }
        public string? NombreRetenedor { get; set; }
        public decimal BaseRetencion { get; set; }
        public decimal PorcentajeRetencion { get; set; }
        public decimal MontoRetencion { get; set; }
        public string? NumeroConstancia { get; set; }
        public string? NumeroAutorizacion { get; set; }
        public DateTime Fecha { get; set; } = DateTime.Now;
        public string Estado { get; set; } = "EMITIDA";
    }
}