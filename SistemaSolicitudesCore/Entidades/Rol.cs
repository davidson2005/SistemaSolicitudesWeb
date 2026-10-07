using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Text;

namespace SistemaSolicitudesCore.Entidades
{
    public class Rol
    {
        [Key]
        public int Id { get; set; }
        [Required(ErrorMessage = "El nombre del rol es obligatorio")]
        [StringLength(50)]
        public string RolNombre { get; set; } = string.Empty;

        public ICollection<Usuario>? Usuarios { get; set; } = new List<Usuario>();
    }
}
