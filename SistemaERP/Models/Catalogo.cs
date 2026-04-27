namespace SistemaERP.Models
{
    public class UnidadMedida
    {
        public int Id { get; set; }
        public string Nombre { get; set; } = "";
        public string Abreviatura { get; set; } = "";
        public bool Activo { get; set; } = true;
    }

    public class CategoriaProducto
    {
        public int Id { get; set; }
        public int? CategoriaPadreId { get; set; }
        public string Nombre { get; set; } = "";
        public string? Descripcion { get; set; }
        public string? CodigoArancelario { get; set; }
        public bool Activo { get; set; } = true;
        public virtual CategoriaProducto? CategoriaPadre { get; set; }
        public virtual ICollection<CategoriaProducto> Subcategorias { get; set; } = new List<CategoriaProducto>();
        public virtual ICollection<Producto> Productos { get; set; } = new List<Producto>();
    }

    public class MarcaProducto
    {
        public int Id { get; set; }
        public string Nombre { get; set; } = "";
        public bool Activo { get; set; } = true;
    }

    public class ZonaGeografica
    {
        public int Id { get; set; }
        public string Nombre { get; set; } = "";
        public string? Descripcion { get; set; }
        public bool Activo { get; set; } = true;
    }

    public class Departamento
    {
        public int Id { get; set; }
        public string Nombre { get; set; } = "";
        public string Pais { get; set; } = "GT";
    }

    public class Municipio
    {
        public int Id { get; set; }
        public int DepartamentoId { get; set; }
        public string Nombre { get; set; } = "";
        public virtual Departamento? Departamento { get; set; }
    }
}