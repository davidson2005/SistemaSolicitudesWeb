using System.ComponentModel.DataAnnotations;

namespace SistemaSolicitudesApplication.Areas
{
    // Una fila de la lista de áreas. La lista es plana: el árbol se arma con AreaPadreId
    public class AreaDto
    {
        public int Id { get; set; }
        public string Nombre { get; set; } = string.Empty;
        public int? EdificioId { get; set; }
        public string? Edificio { get; set; }
        public int? AreaPadreId { get; set; }                 // null = área raíz
        public int? JefeId { get; set; }
        public string? Jefe { get; set; }
        public int Personas { get; set; }                     // usuarios que pertenecen directamente al área
    }

    // Lo que se manda para crear o editar un área. El jefe se asigna aparte (AsignarJefeAsync)
    // porque tiene que pertenecer al área, y un área nueva todavía no tiene personal
    public class GuardarAreaDto
    {
        // El largo máximo (50) lo valida AreaService después de quitar espacios
        [Required(ErrorMessage = "Escribe el nombre del área.")]
        public string Nombre { get; set; } = string.Empty;

        public int? EdificioId { get; set; }

        public int? AreaPadreId { get; set; }
    }

    public class AsignarJefeDto
    {
        public int? JefeId { get; set; }                      // null quita al jefe
    }
}
