using SistemaSolicitudesCore.Entidades.Usuarios;

namespace SistemaSolicitudesCore.Entidades.Auditoria
{
    // Quién hizo qué y cuándo con una solicitud u orden (aprobaciones, rechazos, firmas...).
    // Es la base del reporte de auditoría: solo se agregan registros, nunca se editan ni se borran
    public class RegistroBitacora
    {
        // EF Core la usa al leer de la base; el código crea registros con Crear
        private RegistroBitacora() { }

        public static RegistroBitacora Crear(string entidad, string clave, string accion, int usuarioId, DateTime fecha, string? detalle = null)
        {
            if (string.IsNullOrWhiteSpace(entidad)) throw new ArgumentException("La entidad es requerida.", nameof(entidad));
            if (string.IsNullOrWhiteSpace(clave)) throw new ArgumentException("La clave es requerida.", nameof(clave));
            if (string.IsNullOrWhiteSpace(accion)) throw new ArgumentException("La acción es requerida.", nameof(accion));

            return new RegistroBitacora
            {
                Entidad = entidad,
                Clave = clave,
                Accion = accion,
                UsuarioId = usuarioId,
                Fecha = fecha,
                Detalle = string.IsNullOrWhiteSpace(detalle) ? null : detalle.Trim()
            };
        }

        public int Id { get; private set; }

        // Qué se tocó: ver EntidadBitacora
        public string Entidad { get; private set; } = string.Empty;

        // Folio de la solicitud o número de control de la orden
        public string Clave { get; private set; } = string.Empty;

        // Qué se hizo: ver AccionBitacora
        public string Accion { get; private set; } = string.Empty;

        public int UsuarioId { get; private set; }
        public Usuario Usuario { get; set; } = null!;

        public DateTime Fecha { get; private set; }

        // Motivo del rechazo u otra nota de quien hizo la acción
        public string? Detalle { get; private set; }
    }

    public static class EntidadBitacora
    {
        public const string Solicitud = "Solicitud";
        public const string Orden = "Orden";
        public const string Usuario = "Usuario";
        public const string Herramienta = "Herramienta";
        public const string Material = "Material";
        public const string Compra = "Compra";
        public const string Catalogo = "Catalogo";
    }

    // Textos de detalle que otros servicios leen para decidir qué hacer (por ejemplo, a quién avisar)
    public static class DetalleBitacora
    {
        public const string EsperaTecnico = "Espera que le asignen técnico.";
    }

    public static class AccionBitacora
    {
        public const string Creada = "Creada";
        public const string AprobadaPorJefe = "Aprobada por el jefe de área";
        public const string Aceptada = "Aceptada";
        public const string Rechazada = "Rechazada";
        public const string Cancelada = "Cancelada";
        public const string TecnicoAsignado = "Técnico asignado";
        public const string DiagnosticoIniciado = "Diagnóstico iniciado";
        public const string DictamenEmitido = "Dictamen emitido";
        public const string ReparacionPausada = "Reparación pausada";
        public const string ReparacionReanudada = "Reparación reanudada";
        public const string TrabajoFinalizado = "Trabajo finalizado";
        public const string AutorizacionValidada = "Autorización validada";
        public const string VistoBuenoDado = "Visto bueno dado";
        public const string OrdenAutorizada = "Orden autorizada";
        public const string AutorizacionRechazada = "Autorización rechazada";
        public const string AutorizacionReabierta = "Autorización reabierta";
        public const string OrdenCanceladaPorRechazo = "Orden cancelada por rechazo";
        public const string OrdenCerrada = "Orden cerrada";
        public const string OrdenCancelada = "Orden cancelada";
        public const string CierreRechazado = "Cierre rechazado";
        public const string UsuarioCreado = "Usuario creado";
        public const string UsuarioActualizado = "Usuario actualizado";
        public const string UsuarioDesactivado = "Usuario desactivado";
        public const string UsuarioReactivado = "Usuario reactivado";
        public const string ContrasenaRestablecida = "Contraseña restablecida";
        public const string ContrasenaCambiada = "Contraseña cambiada";
        public const string ContrasenaRecuperada = "Contraseña recuperada";
        public const string CatalogoCreado = "Catálogo: elemento creado";
        public const string CatalogoActualizado = "Catálogo: elemento cambiado";
        public const string CatalogoEliminado = "Catálogo: elemento eliminado";
        public const string HerramientaCreada = "Herramienta creada";
        public const string HerramientaActualizada = "Herramienta actualizada";
        public const string PiezasAgregadas = "Piezas agregadas";
        public const string PiezasDadasDeBaja = "Piezas dadas de baja";
        public const string MaterialCreado = "Material creado";
        public const string MaterialActualizado = "Material actualizado";
        public const string EntradaDeMaterial = "Entrada de material";
        public const string CompraRegistrada = "Compra registrada";
        public const string HerramientaSolicitada = "Herramienta solicitada";
        public const string HerramientaPrestada = "Herramienta prestada";
        public const string PeticionDeHerramientaRechazada = "Petición de herramienta rechazada";
        public const string HerramientaDevuelta = "Herramienta devuelta";
        public const string HerramientaPerdida = "Herramienta perdida";
        public const string HerramientaCobrada = "Herramienta cobrada";
    }
}
