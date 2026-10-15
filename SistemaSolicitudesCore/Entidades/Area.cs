using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Text;

namespace SistemaSolicitudesCore.Entidades
{
    public class Area
    {
        [Key]
        public int Id { get; set; }

        [Required]
        [Column(TypeName = "varchar(50)")]
        public string Nombre { get; set; } = string.Empty;

        // Clave Foránea apuntando al Edificio (Opcional si hay áreas que no están en un edificio fijo)
        public int? EdificioId { get; set; }

        [ForeignKey(nameof(EdificioId))]
        public Edificio? Edificio { get; set; }

        public ICollection<Usuario>? Usuarios { get; set; } = new List<Usuario>();
        public ICollection<OrdenDeTrabajo> OrdenesDeTrabajo { get; set; } = new List<OrdenDeTrabajo>();
        public ICollection<Herramienta> Herramientas { get; set; } = new List<Herramienta>();
    }
}
