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

        // Una solicitud nueva nace Pendiente (espera al departamento ejecutor), o PorAprobar si antes la tiene que
        // aprobar el jefe del área de quien la crea (no aplica cuando quien la crea ya es jefe)
        public static Solicitud Crear(string folio, string descripcion, int areaId, int solicitanteId,
            TipoEjecucion ejecucion, DateTime fechaElaboracion, bool requiereAprobacion,
            int? edificioId = null, string? lugarFalla = null, int? lugarId = null)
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
                EdificioId = edificioId,
                LugarFalla = string.IsNullOrWhiteSpace(lugarFalla) ? null : lugarFalla.Trim(),
                LugarId = lugarId,
                Estado = requiereAprobacion ? EstadoSolicitud.PorAprobar : EstadoSolicitud.Pendiente
            };
        }

        public string Folio { get; private set; } = string.Empty;

        // "Descripción del servicio solicitado o falla a reparar" del formato en papel
        public string Descripcion_Servicio { get; private set; } = string.Empty;

        // "Tipo de servicio: Interna / Externa" del formato. Null en las solicitudes anteriores a este campo
        public TipoEjecucion? Ejecucion { get; private set; }

        // El área de quien hace la solicitud (sale de su usuario): decide qué jefe la aprueba
        public int AreaID_Solicitante { get; private set; }
        public Area Area { get; set; } = null!;// Navigation property to the related Area entity

        // Dónde está la falla, aparte del área de quien reporta: a qué espacio físico acude el personal.
        // Null en las solicitudes anteriores a estos campos
        public int? EdificioId { get; private set; }
        public Edificio? Edificio { get; set; }
        public string? LugarFalla { get; private set; }  // aula, laboratorio, pasillo...

        // El lugar del catálogo, si se eligió de la lista; null si se escribió en "Otro" o la solicitud es anterior al catálogo.
        // LugarFalla guarda su nombre de ese momento: renombrar el lugar después no cambia la solicitud
        public int? LugarId { get; private set; }
        public Lugar? Lugar { get; set; }

        public int UsuarioId_Solicitante { get; private set; } // Foreign key to Usuario

        public Usuario Usuario_Solicitante { get; set; } = null!; // Navigation property to the related Usuario entity

        public DateTime Fecha_Elaboracion { get; private set; }

        public EstadoSolicitud Estado { get; private set; }

        // Solo se llena cuando un administrador rechaza la solicitud (Estado = Rechazada)
        public string? MotivoRechazo { get; private set; }

        // Cuándo la aceptó o rechazó el administrador (para el tiempo de respuesta)
        public DateTime? FechaRespuesta { get; private set; }

        public ICollection<OrdenDeTrabajo> OrdenesDeTrabajo { get; set; } = new List<OrdenDeTrabajo>();

        // Espera al departamento ejecutor: solo estas se pueden aceptar
        public bool EstaPendiente => Estado == EstadoSolicitud.Pendiente;

        // Espera la aprobación del jefe del área del solicitante
        public bool EstaPorAprobar => Estado == EstadoSolicitud.PorAprobar;

        // El jefe del área la aprueba y pasa al departamento ejecutor
        public void Aprobar()
        {
            if (!EstaPorAprobar)
                throw new InvalidOperationException($"La solicitud {Folio} no está por aprobar ({Estado}).");

            Estado = EstadoSolicitud.Pendiente;
        }

        // Queda lista para generar su orden de trabajo
        public void Aceptar(DateTime fecha)
        {
            if (!EstaPendiente)
                throw new InvalidOperationException($"La solicitud {Folio} ya no está pendiente ({Estado}).");

            Responder(EstadoSolicitud.Aceptada, null, fecha);
        }

        // Se rechaza por aprobar (el jefe del área) o pendiente (el departamento ejecutor)
        public void Rechazar(string motivo, DateTime fecha)
        {
            if (string.IsNullOrWhiteSpace(motivo))
                throw new ArgumentException("El motivo del rechazo es obligatorio.", nameof(motivo));
            if (!EstaPorAprobar && !EstaPendiente)
                throw new InvalidOperationException($"La solicitud {Folio} ya no se puede rechazar ({Estado}).");

            Responder(EstadoSolicitud.Rechazada, motivo.Trim(), fecha);
        }

        // El solicitante la cancela mientras nadie la haya aceptado
        public void Cancelar()
        {
            if (!EstaPorAprobar && !EstaPendiente)
                throw new InvalidOperationException($"La solicitud {Folio} ya no se puede cancelar ({Estado}).");

            Estado = EstadoSolicitud.Cancelada;
        }

        private void Responder(EstadoSolicitud nuevoEstado, string? motivo, DateTime fecha)
        {
            Estado = nuevoEstado;
            MotivoRechazo = motivo;
            FechaRespuesta = fecha;
        }
    }

    // La solicitud solo registra si se aprobó, aceptó o no; el avance del trabajo vive en su OrdenDeTrabajo
    public enum EstadoSolicitud
    {
        PorAprobar = 2, // Espera al jefe del área del solicitante
        Pendiente = 1,  // Aprobada (o no lo necesitaba): espera al departamento ejecutor
        Cancelada = 4,
        Aceptada = 5,   // El administrador la aceptó; falta generar su orden de trabajo
        Rechazada = 6   // El administrador la rechazó (ver MotivoRechazo)
    }
}
