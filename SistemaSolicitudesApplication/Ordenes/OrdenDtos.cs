using System.ComponentModel.DataAnnotations;

namespace SistemaSolicitudesApplication.Ordenes
{
    // Una fila de la tabla de la vista Órdenes
    public class OrdenListaDto
    {
        public int NumControl { get; set; }
        public string TipoGestion { get; set; } = string.Empty;       // Preventivo, Correctivo, Solicitud o Programada
        public string TipoServicio { get; set; } = string.Empty;
        public string? Tecnico { get; set; }                         // null si la orden es externa o aún no tiene técnico
        public string? ProveedorExterno { get; set; }                // solo en las órdenes externas
        public DateTime FechaRealizacion { get; set; }
        public string? TrabajoRealizado { get; set; }
        public string? Programa { get; set; }                        // Anual, Trimestral... (null si no es programada)
        public string Estado { get; set; } = string.Empty;           // nombre de EstadoOrden
        public string Prioridad { get; set; } = string.Empty;        // Normal o Urgente
        public DateTime? FechaVerificacion { get; set; }
        public int CantidadMateriales { get; set; }                  // cuántos materiales usó (para mostrar o no el botón)
    }

    // El detalle de una orden con los datos de su solicitud (lo que la lista no trae). No incluye lo que otros endpoints protegen con más
    // cuidado: contacto del proveedor, partida, monto, cotización ni decisiones de autorización
    public class OrdenDetalleDto
    {
        public int NumControl { get; set; }
        public string FolioSolicitud { get; set; } = string.Empty;
        public string Estado { get; set; } = string.Empty;           // nombre de EstadoOrden
        public string TipoGestion { get; set; } = string.Empty;
        public string? Programa { get; set; }                        // null si no es programada
        public string Prioridad { get; set; } = string.Empty;        // Normal o Urgente
        public string Ejecucion { get; set; } = string.Empty;        // Interno / Externo
        public string TipoServicio { get; set; } = string.Empty;
        public string TrabajoARealizar { get; set; } = string.Empty;
        public string? TrabajoRealizado { get; set; }
        public int? TecnicoId { get; set; }                          // null si es externa o aún no tiene técnico
        public string? Tecnico { get; set; }
        public string? ProveedorExterno { get; set; }
        public DateTime FechaRealizacion { get; set; }
        public int? DiasEstimados { get; set; }
        public string Solicitante { get; set; } = string.Empty;      // de la solicitud
        public string Area { get; set; } = string.Empty;             // el área de la solicitud
        public string? Edificio { get; set; }                        // null en las solicitudes anteriores a ese campo
        public string? LugarFalla { get; set; }
        public string DescripcionSolicitud { get; set; } = string.Empty;
    }

    // Cuánto trabajo tiene un técnico: sus órdenes en Asignada, EnDiagnostico, EnProceso o EnPausa (lo que ayuda a elegir a quién asignar)
    public class CargaTecnicoDto
    {
        public int TecnicoId { get; set; }
        public string Nombre { get; set; } = string.Empty;
        public int OrdenesAbiertas { get; set; }
    }

    // Una línea del detalle de material de una orden
    public class OrdenMaterialDto
    {
        public string Nombre { get; set; } = string.Empty;
        public int Cantidad { get; set; }
        public string UnidadMedida { get; set; } = string.Empty;
    }

    // Solicitud aceptada que todavía no tiene orden de trabajo (lista del modal "Nueva orden")
    public class SolicitudParaOrdenDto
    {
        public string Folio { get; set; } = string.Empty;
        public string Descripcion { get; set; } = string.Empty;
        public string Area { get; set; } = string.Empty;
        public string? Ejecucion { get; set; }                       // Interno / Externo (null en las anteriores)
    }

    // Lo que manda el modal "Nueva orden". El número de control, la fecha, el área (la de la solicitud)
    // y el estado (Asignada) los pone la API.
    public class CrearOrdenDto
    {
        [Required(ErrorMessage = "Selecciona la solicitud de la orden.")]
        public string FolioSolicitud { get; set; } = string.Empty;

        [Range(1, int.MaxValue, ErrorMessage = "Selecciona el tipo de servicio.")]
        public int TipoServicioId { get; set; }

        [Required(ErrorMessage = "Describe el trabajo a realizar.")]
        [StringLength(200, ErrorMessage = "El trabajo a realizar no puede pasar de 200 caracteres.")]
        public string TrabajoARealizar { get; set; } = string.Empty;

        // Nombres de los enums de OrdenDeTrabajo
        [Required(ErrorMessage = "Selecciona el tipo de mantenimiento.")]
        public string TipoGestion { get; set; } = string.Empty;

        public string? Programa { get; set; }                        // solo si TipoGestion = Programada

        public string? Prioridad { get; set; }                       // Normal (por defecto) o Urgente

        [Required(ErrorMessage = "Selecciona si la orden es interna o externa.")]
        public string Ejecucion { get; set; } = string.Empty;

        // Opcional en las internas: sin técnico la orden nace PorAsignar y lo asigna el jefe de oficina;
        // con técnico (el jefe ejecutor puede asignarlo directo) nace Asignada
        public int? TecnicoId { get; set; }

        [StringLength(100, ErrorMessage = "El proveedor no puede pasar de 100 caracteres.")]
        public string? ProveedorExterno { get; set; }                // obligatorio si es externa

        [StringLength(100, ErrorMessage = "El contacto del proveedor no puede pasar de 100 caracteres.")]
        public string? ContactoProveedor { get; set; }               // teléfono o correo; obligatorio si es externa
    }

    public class AsignarTecnicoDto
    {
        [Range(1, int.MaxValue, ErrorMessage = "Selecciona el técnico.")]
        public int TecnicoId { get; set; }
    }

    // El servicio recorta y valida el texto (obligatorio, máximo 500)
    public class PausarOrdenDto
    {
        public string Motivo { get; set; } = string.Empty;
    }

    // El servicio recorta y valida el texto (obligatorio, máximo 1000) y los materiales (opcionales)
    public class FinalizarOrdenDto
    {
        public string TrabajoRealizado { get; set; } = string.Empty;

        // Material del almacén que se gastó; al finalizar se descuenta del inventario
        public List<MaterialUsadoDto> Materiales { get; set; } = new();
    }

    // El cierre de la orden: se pide la contraseña otra vez para que una sesión abierta ajena no pueda cerrar
    public class CerrarOrdenDto
    {
        public string Contrasena { get; set; } = string.Empty;
    }

    public class MaterialUsadoDto
    {
        public int MaterialId { get; set; }
        public int Cantidad { get; set; }
    }

    public class OrdenCreadaDto
    {
        public int NumControl { get; set; }
    }
}
