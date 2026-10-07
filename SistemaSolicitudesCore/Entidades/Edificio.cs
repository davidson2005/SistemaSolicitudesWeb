using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Text;

namespace SistemaSolicitudesCore.Entidades
{
     public class Edificio
    {
        [Key]
        public int Id { get; set; }

        [Required(ErrorMessage = "El nombre del edificio es obligatorio")]
        [StringLength(50)]
        [Column(TypeName = "nvarchar(50)")]
        public string Nombre { get; set; } = string.Empty; // Ej. "Edificio A", "Unidad Docente 1", "Laboratorios"

        [StringLength(100)]
        [Column(TypeName = "nvarchar(100)")]
        public string? Ubicacion { get; set; } // Ej. "Campus Principal - Lado Norte" / Opcional

        [StringLength(100)]
        [Column(TypeName = "nvarchar(100)")]
        public string? Descripcion { get; set; } // Ej. "Aulas de Sistemas y Cómputo" / Opcional
        public ICollection<Area> Areas { get; set; } = new List<Area>();
    }
}
