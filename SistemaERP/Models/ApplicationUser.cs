using Microsoft.AspNetCore.Identity;

namespace SistemaERP.Models
{
    public class ApplicationUser : IdentityUser
    {
        public string NombreCompleto { get; set; } = "";
        public string? Foto { get; set; }
        public bool Activo { get; set; } = true;
        public DateTime FechaCreacion { get; set; } = DateTime.Now;
        public string? RefreshToken { get; set; }
        public DateTime? RefreshTokenExpiry { get; set; }
        // Navegación
        public virtual ICollection<AuditLog> AuditLogs { get; set; } = new List<AuditLog>();
    }
}