namespace SistemaERP.Models
{
    public class AuditLog
    {
        public int Id { get; set; }
        public string UserId { get; set; } = "";
        public string Accion { get; set; } = "";
        public string Entidad { get; set; } = "";
        public string? EntidadId { get; set; }
        public string? ValoresAnteriores { get; set; }
        public string? ValoresNuevos { get; set; }
        public string? Ip { get; set; }
        public DateTime Fecha { get; set; } = DateTime.Now;
        public virtual ApplicationUser? User { get; set; }
    }
}