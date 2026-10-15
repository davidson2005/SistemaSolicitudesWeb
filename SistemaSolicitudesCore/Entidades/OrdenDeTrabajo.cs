using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Text;

namespace SistemaSolicitudesCore.Entidades
{
    public class OrdenDeTrabajo
    {
        [Key]
        public int Num_control { get; set; }

        [Column(TypeName = "nvarchar(10)")]
        public string Folio_Solicitud { get; set; } = string.Empty;

        [ForeignKey(nameof(Folio_Solicitud))]
        public Solicitud Solicitud { get; set; } = null!; // Navigation property to the related Solicitud entity

        // Relación con TipoServicio
        public int TipoServicioId { get; set; }

        [ForeignKey(nameof(TipoServicioId))]
        public TipoServicio TipoServicio { get; set; } = null!; // Navigation property to the related TipoServicio entity

        // Relación con Area
        public int AreaId { get; set; }

        [ForeignKey(nameof(AreaId))]
        public Area Area { get; set; } = null!; // Navigation property to the related Area entity
        // Relación con Usuario (Técnico asignado)
        public int? TecnicoIdAsignado { get; set; }

        [ForeignKey(nameof(TecnicoIdAsignado))]
        public Usuario? TecnicoAsignado { get; set; } // Navigation property to the related Usuario entity

        public DateTime FechaRealizacion { get; set; } = DateTime.Now;

        // Descripción del trabajo que se va a hacer (la llena el encargado)
        [Column(TypeName = "nvarchar(200)")]
        public string TrabajoARealizar { get; set; } = string.Empty;

        // Lo que realmente se hizo (lo llena el técnico al terminar)
        [Column(TypeName = "nvarchar(200)")]
        public string? TrabajoRealizado { get; set; }

        // Interno = lo hace un técnico de la institución / Externo = lo hace un proveedor
        public TipoEjecucion Ejecucion { get; set; } = TipoEjecucion.Interno;

        // Solo se llena si la orden es externa (en ese caso TecnicoIdAsignado puede quedar en NULL)
        [StringLength(100)]
        [Column(TypeName = "nvarchar(100)")]
        public string? ProveedorExterno { get; set; }

        // Relación con Usuario (quien aprueba la orden)
        public int? AprobadoPorId { get; set; }

        [ForeignKey(nameof(AprobadoPorId))]
        public Usuario? AprobadoPor { get; set; } // Navigation property to the related Usuario entity

        public DateTime? FechaAprobacion { get; set; }

        public DateTime? FechaVerificacion { get; set; }

        public int? UsuarioId_Verificador { get; set; }

        [ForeignKey(nameof(UsuarioId_Verificador))]
        public Usuario? Usuario_Verificador { get; set; } // Navigation property to the related Usuario entity

        public GestionMantenimiento TipoGestion { get; set; }

        public EstadoOrden Estado { get; set; } = EstadoOrden.Asignada;

        public ICollection<OrdenHerramienta> OrdenHerramientas { get; set; } = new List<OrdenHerramienta>();
        public ICollection<OrdenMaterial> OrdenMateriales { get; set; } = new List<OrdenMaterial>();
    }

    public enum EstadoOrden
    {
        Asignada = 1,          // La orden fue creada y tiene un técnico asignado
        EnProceso = 2,         // El técnico comenzó a trabajar en ella
        EnPausa = 3,           // Detenida por falta de herramientas, repuestos o permisos
        FinalizadaTecnico = 4, // El técnico terminó el trabajo físico
        Cerrada = 5,           // El verificador/supervisor revisó y aprobó el trabajo
        Cancelada = 6
    }
    public enum GestionMantenimiento
    {
        Preventivo = 1,
        Correctivo = 2,
        Solicitud = 3,
        Programada = 4
    }
    public enum TipoEjecucion
    {
        Interno = 1,
        Externo = 2
    }
}
