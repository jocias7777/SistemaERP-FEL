namespace SistemaERP.Models
{
    public class CatalogosProductosViewModel
    {
        public string Tipo { get; set; } = "categorias";
        public string? Q { get; set; }
        public string? Estado { get; set; }

        public int TotalCategorias { get; set; }
        public int CategoriasActivas { get; set; }
        public int TotalMarcas { get; set; }
        public int MarcasActivas { get; set; }
        public int TotalUnidades { get; set; }
        public int UnidadesActivas { get; set; }

        public List<CategoriaCatalogoItem> Categorias { get; set; } = new();
        public List<MarcaCatalogoItem> Marcas { get; set; } = new();
        public List<UnidadCatalogoItem> Unidades { get; set; } = new();
        public List<CategoriaPadreOption> CategoriasPadre { get; set; } = new();
    }

    public class CategoriaCatalogoItem
    {
        public int Id { get; set; }
        public string Nombre { get; set; } = "";
        public string? Descripcion { get; set; }
        public string? CodigoArancelario { get; set; }
        public int? CategoriaPadreId { get; set; }
        public string? CategoriaPadreNombre { get; set; }
        public bool Activo { get; set; }
        public int ProductosAsociados { get; set; }
    }

    public class MarcaCatalogoItem
    {
        public int Id { get; set; }
        public string Nombre { get; set; } = "";
        public bool Activo { get; set; }
        public int ProductosAsociados { get; set; }
    }

    public class UnidadCatalogoItem
    {
        public int Id { get; set; }
        public string Nombre { get; set; } = "";
        public string Abreviatura { get; set; } = "";
        public bool Activo { get; set; }
        public int ProductosAsociados { get; set; }
    }

    public class CategoriaPadreOption
    {
        public int Id { get; set; }
        public string Nombre { get; set; } = "";
    }
}
