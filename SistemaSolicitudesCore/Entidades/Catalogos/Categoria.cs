using SistemaSolicitudesCore.Entidades.Inventario;

namespace SistemaSolicitudesCore.Entidades.Catalogos
{
    // Clasifica materiales y herramientas del almacén (Limpieza, Jardinería, Químicos...)
    public class Categoria
    {
        public int Id { get; set; }

        public string Nombre { get; set; } = string.Empty;

        public bool Activo { get; set; } = true;

        public ICollection<Material> Materiales { get; set; } = new List<Material>();
        public ICollection<Herramienta> Herramientas { get; set; } = new List<Herramienta>();
    }
}
