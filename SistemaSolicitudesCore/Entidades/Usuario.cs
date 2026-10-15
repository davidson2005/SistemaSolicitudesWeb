using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Text;

namespace SistemaSolicitudesCore.Entidades
{
    public class Usuario
    {
        [Key]
        public int Id { get; set; }
        [StringLength(25)]
        public string Nombre { get; set; } = string.Empty;
        public string Apellido { get; set; } = string.Empty;
        [Required]
        [StringLength(50)]
        [EmailAddress]
        public string Correo { get; set; } = string.Empty;
        [Required]
        [StringLength(255)]
        public string Contrasena { get; set; } = string.Empty;
        public bool activo { get; set; } = true;
        public DateTime FechaCreacion { get; set; } = DateTime.Now;
        [Required]
        public int RolId { get; set; }
        [ForeignKey("RolId")]
        public Rol? Rol { get; set; }

        public ICollection<Solicitud> SolicitudesCreadas { get; set; } = new List<Solicitud>();
        public ICollection<OrdenDeTrabajo> OrdenesComoTecnico { get; set; } = new List<OrdenDeTrabajo>();
        public ICollection<OrdenDeTrabajo> OrdenesComoVerificador { get; set; } = new List<OrdenDeTrabajo>();
        public ICollection<OrdenDeTrabajo> OrdenesComoAprobador { get; set; } = new List<OrdenDeTrabajo>();
        public ICollection<OrdenHerramienta> HerramientasPrestadas { get; set; } = new List<OrdenHerramienta>();
    }
}
