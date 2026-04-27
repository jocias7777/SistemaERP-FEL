namespace SistemaERP.Models
{
    public class Cliente
    {
        public int Id { get; set; }
        public string TipoPersona { get; set; } = "JURIDICA"; // JURIDICA, NATURAL
        public string NIT { get; set; } = "";
        public string? DPI { get; set; }
        public string NombreComercial { get; set; } = "";
        public string RazonSocial { get; set; } = "";
        public string? Direccion { get; set; }
        public int? MunicipioId { get; set; }
        public string? Telefono { get; set; }
        public string? TelefonoAlterno { get; set; }
        public string? Email { get; set; }
        public string? EmailFacturacion { get; set; }
        public int? ListaPrecioId { get; set; }
        public int? ZonaId { get; set; }
        public int? VendedorId { get; set; }
        public string RegimenFiscal { get; set; } = "GENERAL"; // GENERAL, PEQUEÑO, EXENTO
        public bool EsAgenteRetenedorIVA { get; set; }
        public bool EsAgenteRetenedorISR { get; set; }
        public string? ContactoComercial { get; set; }
        public string? TelefonoContactoComercial { get; set; }
        public string? ContactoCobros { get; set; }
        public string? TelefonoContactoCobros { get; set; }
        public string? ContactoFacturacion { get; set; }
        public string ClasificacionABC { get; set; } = "C"; // A, B, C
        public bool TieneCredito { get; set; }
        public decimal LimiteCredito { get; set; }
        public int DiasCredito { get; set; } = 30;
        public string EstadoCredito { get; set; } = "ACTIVO"; // ACTIVO, BLOQUEADO_PARCIAL, BLOQUEADO_TOTAL
        public string? MotivoBloqueo { get; set; }
        public decimal SaldoPendiente { get; set; }
        public decimal PuntosAcumulados { get; set; }
        public DateTime? FechaUltimaCompra { get; set; }
        public bool Activo { get; set; } = true;
        public DateTime FechaCreacion { get; set; } = DateTime.Now;
        public string? CreadoPor { get; set; }
        public virtual ListaPrecio? ListaPrecio { get; set; }
        public virtual ZonaGeografica? Zona { get; set; }
        public virtual ICollection<ClienteContacto> Contactos { get; set; } = new List<ClienteContacto>();
        public virtual ICollection<ClienteReferencia> Referencias { get; set; } = new List<ClienteReferencia>();
        public virtual ICollection<SolicitudCredito> SolicitudesCredito { get; set; } = new List<SolicitudCredito>();
        public virtual ICollection<VentaEncabezado> Ventas { get; set; } = new List<VentaEncabezado>();
        public virtual ICollection<CuentaPorCobrar> CuentasCobrar { get; set; } = new List<CuentaPorCobrar>();
    }

    public class ClienteContacto
    {
        public int Id { get; set; }
        public int ClienteId { get; set; }
        public string Nombre { get; set; } = "";
        public string Tipo { get; set; } = "GENERAL"; // GENERAL, COMPRAS, COBROS, FACTURACION
        public string? Telefono { get; set; }
        public string? Email { get; set; }
        public bool Activo { get; set; } = true;
        public virtual Cliente? Cliente { get; set; }
    }

    public class ClienteReferencia
    {
        public int Id { get; set; }
        public int ClienteId { get; set; }
        public string NombreProveedor { get; set; } = "";
        public string? Telefono { get; set; }
        public string? Contacto { get; set; }
        public decimal? MontoCredito { get; set; }
        public virtual Cliente? Cliente { get; set; }
    }

    public class SolicitudCredito
    {
        public int Id { get; set; }
        public int ClienteId { get; set; }
        public decimal MontoSolicitado { get; set; }
        public int DiasSolicitados { get; set; }
        public string Estado { get; set; } = "PENDIENTE"; // PENDIENTE, APROBADO, RECHAZADO
        public string? Justificacion { get; set; }
        public string? AprobadoPor { get; set; }
        public string? MotivoRechazo { get; set; }
        public DateTime Fecha { get; set; } = DateTime.Now;
        public DateTime? FechaResolucion { get; set; }
        public DateTime? FechaExpiracion { get; set; }
        public bool EsTemporal { get; set; }
        public virtual Cliente? Cliente { get; set; }
    }

    public class ProgramaFidelizacion
    {
        public int Id { get; set; }
        public int ClienteId { get; set; }
        public string NivelMembresia { get; set; } = "BRONCE"; // BRONCE, PLATA, ORO, PLATINO
        public decimal PuntosActuales { get; set; }
        public decimal PuntosTotalesGanados { get; set; }
        public decimal PuntosTotalesRedimidos { get; set; }
        public DateTime FechaInscripcion { get; set; } = DateTime.Now;
        public virtual Cliente? Cliente { get; set; }
        public virtual ICollection<TransaccionPuntos> Transacciones { get; set; } = new List<TransaccionPuntos>();
    }

    public class TransaccionPuntos
    {
        public int Id { get; set; }
        public int ProgramaId { get; set; }
        public string Tipo { get; set; } = "GANADO"; // GANADO, REDIMIDO, VENCIDO
        public decimal Puntos { get; set; }
        public string? Referencia { get; set; }
        public DateTime Fecha { get; set; } = DateTime.Now;
        public virtual ProgramaFidelizacion? Programa { get; set; }
    }
}