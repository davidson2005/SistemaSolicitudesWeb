using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Globalization;
using System.Text;

namespace SistemaSolicitudesCore.Entidades
{
    public class Solicitud
    {
        [Key]
        //[DatabaseGenerated(DatabaseGeneratedOption.Identity)]// Genera automáticamente el valor del Id al insertar un nuevo registro
        [Column(TypeName = "nvarchar(10)")]
        public string Folio { get; set; } = string.Empty;

        [Column(TypeName = "nvarchar(20)")]
        [Required(ErrorMessage = "El tipo de servicio es requerido")]
        public string Tipo_Servicio { get; set; } = string.Empty;

        [Column(TypeName = "nvarchar(50)")]
        [Required(ErrorMessage = "La descripción es requerida")]
        public string Descripcion_Servicio { get; set; } = string.Empty;

        public int AreaID_Solicitante { get; set; }
        [ForeignKey(nameof(AreaID_Solicitante))] // Specify the foreign key relationship
        public Area Area { get; set; } = null!;// Navigation property to the related Area entity

        public int UsuarioId_Solicitante { get; set; } // Foreign key to Usuario

        [ForeignKey(nameof(UsuarioId_Solicitante))]// Specify the foreign key relationship
        public Usuario Usuario_Solicitante { get; set; } = null!; // Navigation property to the related Usuario entity

        public DateTime Fecha_Elaboracion { get; set; } = DateTime.Now;

        public EstadoSolicitud Estado { get; set; }

        public ICollection<OrdenDeTrabajo> OrdenesDeTrabajo { get; set; } = new List<OrdenDeTrabajo>();

    }

    public enum EstadoSolicitud
    {
        Pendiente = 1,
        EnProceso = 2,
        Completada = 3,
        Cancelada = 4
    }
}
