using System.ComponentModel.DataAnnotations;

namespace SistemaSolicitudesApplication.Solicitudes
{
    // Lo que muestra el modal "Ver solicitud" de la vista Solicitudes
    public class SolicitudDetalleDto
    {
        public string Folio { get; set; } = string.Empty;
        public string TipoServicio { get; set; } = string.Empty;
        public string Descripcion { get; set; } = string.Empty;
        public string Solicitante { get; set; } = string.Empty;
        public string CorreoSolicitante { get; set; } = string.Empty;
        public string Area { get; set; } = string.Empty;
        public string? Edificio { get; set; }                     // dónde está la falla (null en las anteriores)
        public string? LugarFalla { get; set; }
        public string? Ejecucion { get; set; }                    // Interno / Externo (null en las anteriores)
        public DateTime Fecha { get; set; }
        public DateTime? FechaRespuesta { get; set; }
        public string Estado { get; set; } = string.Empty;
        public string? MotivoRechazo { get; set; }
        public OrdenResumenDto? Orden { get; set; }
    }

    // Resumen de la orden de trabajo de una solicitud (modal "Ver orden de trabajo")
    public class OrdenResumenDto
    {
        public int NumControl { get; set; }
        public string Estado { get; set; } = string.Empty;
        public string TipoServicio { get; set; } = string.Empty;
        public string? Tecnico { get; set; }
        public DateTime Fecha { get; set; }
        public string TrabajoARealizar { get; set; } = string.Empty;
        public string? TrabajoRealizado { get; set; }
        public int? DiasEstimados { get; set; }                   // lo fija el dictamen: cuánto estará fuera de servicio el equipo
    }

    // Tarjetas de la vista Solicitudes
    public class SolicitudesResumenDto
    {
        public int SolicitudesHoy { get; set; }
        public int PorAtender { get; set; }                       // pendientes de aceptar o rechazar
        public double? TiempoRespuestaMinutos { get; set; }       // promedio de los últimos 30 días; null si no hay
    }

    // Lo que manda el modal "Nueva solicitud" (basado en el formato ITC-AD-PO-01-002).
    // El folio, la fecha de elaboración, el estado y el solicitante (quien inició sesión) los pone la API.
    public class CrearSolicitudDto
    {
        // El área del solicitante sale de su usuario. Solo SUPER_ADMIN la manda, cuando registra para un área distinta de la suya
        // (la solicitud queda a su nombre: no hay campo para guardar a la persona que realmente reportó)
        public int? AreaId { get; set; }

        // Dónde está la falla (el área de arriba decide quién aprueba; esto, adónde ir)
        [Range(1, int.MaxValue, ErrorMessage = "Selecciona el edificio donde está la falla.")]
        public int EdificioId { get; set; }

        // Lugar del catálogo (aula, laboratorio...) elegido de la lista del edificio. Sin él ("Otro" o clientes anteriores),
        // LugarFalla es obligatorio; con él, LugarFalla se ignora y se guarda el nombre del catálogo. Sin [Required] en LugarFalla:
        // [ApiController] respondería 400 antes de llegar al servicio, que es quien decide cuál de los dos hace falta.
        // Tampoco lleva [StringLength]: con LugarId el texto se ignora; sin él, SolicitudService.CrearAsync revisa los 100 caracteres
        public int? LugarId { get; set; }

        public string? LugarFalla { get; set; }

        [Required(ErrorMessage = "Describe el servicio solicitado o la falla a reparar.")]
        [StringLength(500, ErrorMessage = "La descripción no puede pasar de 500 caracteres.")]
        public string Descripcion { get; set; } = string.Empty;

        // Nombre de TipoEjecucion: "Interno" o "Externo"
        [Required(ErrorMessage = "Selecciona el tipo de servicio.")]
        public string Ejecucion { get; set; } = string.Empty;
    }

    public class SolicitudCreadaDto
    {
        public string Folio { get; set; } = string.Empty;
    }

    public class RechazarSolicitudDto
    {
        [Required(ErrorMessage = "El motivo del rechazo es obligatorio.")]
        [StringLength(250, ErrorMessage = "El motivo no puede pasar de 250 caracteres.")]
        public string Motivo { get; set; } = string.Empty;
    }

    public class SolicitudRecienteDto
    {
        public string Folio { get; set; } = string.Empty;
        public string TipoServicio { get; set; } = string.Empty;
        public string Descripcion { get; set; } = string.Empty;
        public string Solicitante { get; set; } = string.Empty;
        public string Area { get; set; } = string.Empty;
        public DateTime Fecha { get; set; }
        public string Estado { get; set; } = string.Empty;
        public string? EstadoOrden { get; set; }   // estado de su orden de trabajo más reciente (null si no tiene)
    }
}
