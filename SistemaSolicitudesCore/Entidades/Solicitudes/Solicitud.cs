using SistemaSolicitudesCore.Entidades.Catalogos;
using SistemaSolicitudesCore.Entidades.Ordenes;
using SistemaSolicitudesCore.Entidades.Usuarios;
namespace SistemaSolicitudesCore.Entidades.Solicitudes
{
    public class Solicitud
    {
        // EF Core la usa al leer de la base; el código crea solicitudes con Crear
        private Solicitud() { }

        // Folio de 10 caracteres: SOL-AA-NNN (AA = año a dos dígitos, NNN = consecutivo del año)
        public const int MaximoFoliosPorAnio = 999;

        public static string PrefijoFolio(int anio) => $"SOL-{anio % 100:D2}-";

        // Siguiente folio del año a partir del último registrado (null si todavía no hay ninguno).
        // Devuelve null si ya se usaron los 999 folios del año
        public static string? SiguienteFolio(int anio, string? ultimoFolioDelAnio)
        {
            var prefijo = PrefijoFolio(anio);
            var consecutivo = ultimoFolioDelAnio is not null
                && ultimoFolioDelAnio.StartsWith(prefijo)
                && int.TryParse(ultimoFolioDelAnio[prefijo.Length..], out var n)
                ? n + 1
                : 1;

            return consecutivo > MaximoFoliosPorAnio ? null : $"{prefijo}{consecutivo:D3}";
        }

        public static bool EsFolioValido(string? folio) =>
            folio is { Length: 10 }
            && folio.StartsWith("SOL-")
            && char.IsAsciiDigit(folio[4]) && char.IsAsciiDigit(folio[5])
            && folio[6] == '-'
            && folio[7..].All(char.IsAsciiDigit)
            && folio[7..] != "000";

        // Toda solicitud nueva nace Pendiente
        public static Solicitud Crear(string folio, string descripcion, int areaId, int solicitanteId,
            TipoEjecucion ejecucion, DateTime fechaElaboracion)
        {
            if (!EsFolioValido(folio))
                throw new ArgumentException($"El folio '{folio}' no tiene el formato SOL-AA-NNN.", nameof(folio));
            if (string.IsNullOrWhiteSpace(descripcion))
                throw new ArgumentException("La descripción es requerida.", nameof(descripcion));

            return new Solicitud
            {
                Folio = folio,
                Descripcion_Servicio = descripcion.Trim(),
                AreaID_Solicitante = areaId,
                UsuarioId_Solicitante = solicitanteId,
                Ejecucion = ejecucion,
                Fecha_Elaboracion = fechaElaboracion,
                Estado = EstadoSolicitud.Pendiente
            };
        }

        public string Folio { get; private set; } = string.Empty;

        // "Descripción del servicio solicitado o falla a reparar" del formato en papel
        public string Descripcion_Servicio { get; private set; } = string.Empty;

        // "Tipo de servicio: Interna / Externa" del formato. Null en las solicitudes anteriores a este campo
        public TipoEjecucion? Ejecucion { get; private set; }

        public int AreaID_Solicitante { get; private set; }
        public Area Area { get; set; } = null!;// Navigation property to the related Area entity

        public int UsuarioId_Solicitante { get; private set; } // Foreign key to Usuario

        public Usuario Usuario_Solicitante { get; set; } = null!; // Navigation property to the related Usuario entity

        public DateTime Fecha_Elaboracion { get; private set; }

        public EstadoSolicitud Estado { get; private set; }

        // Solo se llena cuando un administrador rechaza la solicitud (Estado = Rechazada)
        public string? MotivoRechazo { get; private set; }

        // Cuándo la aceptó o rechazó el administrador (para el tiempo de respuesta)
        public DateTime? FechaRespuesta { get; private set; }

        public ICollection<OrdenDeTrabajo> OrdenesDeTrabajo { get; set; } = new List<OrdenDeTrabajo>();

        // Solo las pendientes se pueden aceptar o rechazar
        public bool EstaPendiente => Estado == EstadoSolicitud.Pendiente;

        // Queda lista para generar su orden de trabajo
        public void Aceptar(DateTime fecha) => Responder(EstadoSolicitud.Aceptada, null, fecha);

        public void Rechazar(string motivo, DateTime fecha)
        {
            if (string.IsNullOrWhiteSpace(motivo))
                throw new ArgumentException("El motivo del rechazo es obligatorio.", nameof(motivo));

            Responder(EstadoSolicitud.Rechazada, motivo.Trim(), fecha);
        }

        private void Responder(EstadoSolicitud nuevoEstado, string? motivo, DateTime fecha)
        {
            if (!EstaPendiente)
                throw new InvalidOperationException($"La solicitud {Folio} ya no está pendiente ({Estado}).");

            Estado = nuevoEstado;
            MotivoRechazo = motivo;
            FechaRespuesta = fecha;
        }
    }

    // La solicitud solo registra si se aceptó o no; el avance del trabajo vive en su OrdenDeTrabajo
    public enum EstadoSolicitud
    {
        Pendiente = 1,
        Cancelada = 4,
        Aceptada = 5,   // El administrador la aceptó; falta generar su orden de trabajo
        Rechazada = 6   // El administrador la rechazó (ver MotivoRechazo)
    }
}
