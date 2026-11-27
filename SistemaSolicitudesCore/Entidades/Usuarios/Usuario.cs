using SistemaSolicitudesCore.Entidades.Catalogos;
using SistemaSolicitudesCore.Entidades.Inventario;
using SistemaSolicitudesCore.Entidades.Ordenes;
using SistemaSolicitudesCore.Entidades.Solicitudes;

namespace SistemaSolicitudesCore.Entidades.Usuarios
{
    // El rol, el área, el estado (activo) y la contraseña solo cambian con los métodos de la entidad: ningún servicio puede asignarse un
    // rol de más ni dejar una cuenta a medias. Los setters son internal (los usa EF y las pruebas, nadie más)
    public class Usuario
    {
        // EF Core la usa al leer de la base; el código crea usuarios con Crear
        internal Usuario() { }

        // Alta: la contraseña llega ya como hash y es temporal, así que el usuario debe cambiarla en su primer inicio de sesión (RF-025)
        public static Usuario Crear(string nombre, string apellido, string correo, string hashContrasena, int rolId, int? areaId, DateTime fecha)
        {
            if (string.IsNullOrWhiteSpace(nombre)) throw new ArgumentException("El nombre es requerido.", nameof(nombre));
            if (string.IsNullOrWhiteSpace(apellido)) throw new ArgumentException("El apellido es requerido.", nameof(apellido));
            if (string.IsNullOrWhiteSpace(correo)) throw new ArgumentException("El correo es requerido.", nameof(correo));
            if (string.IsNullOrWhiteSpace(hashContrasena)) throw new ArgumentException("La contraseña es requerida.", nameof(hashContrasena));
            if (rolId <= 0) throw new ArgumentOutOfRangeException(nameof(rolId), "El rol es requerido.");

            return new Usuario
            {
                Nombre = nombre.Trim(),
                Apellido = apellido.Trim(),
                Correo = correo.Trim(),
                Contrasena = hashContrasena,
                DebeCambiarContrasena = true,
                activo = true,
                FechaCreacion = fecha,
                RolId = rolId,
                AreaId = areaId
            };
        }

        public int Id { get; internal set; }
        public string Nombre { get; internal set; } = string.Empty;
        public string Apellido { get; internal set; } = string.Empty;
        public string Correo { get; internal set; } = string.Empty;
        public string Contrasena { get; internal set; } = string.Empty;
        public bool activo { get; internal set; } = true;

        // La contraseña es temporal (alta o restablecida por el administrador): hasta que el usuario la cambie, la API solo le deja cambiarla
        public bool DebeCambiarContrasena { get; internal set; }

        // Cuándo (UTC) se fijó la contraseña actual con CambiarContrasena o RestablecerContrasena. Los tokens emitidos antes ya no sirven:
        // quien robó un token no conserva el acceso después de que el usuario cambia su clave
        public DateTime? ContrasenaCambiadaEn { get; internal set; }

        // La fija quien da de alta al usuario (con TimeProvider, no DateTime.Now)
        public DateTime FechaCreacion { get; internal set; }
        public int RolId { get; internal set; }
        public Rol? Rol { get; internal set; }

        // Área a la que pertenece el usuario (opcional)
        public int? AreaId { get; internal set; }
        public Area? Area { get; internal set; }

        public ICollection<Solicitud> SolicitudesCreadas { get; internal set; } = new List<Solicitud>();
        public ICollection<OrdenDeTrabajo> OrdenesComoTecnico { get; internal set; } = new List<OrdenDeTrabajo>();
        public ICollection<OrdenDeTrabajo> OrdenesComoVerificador { get; internal set; } = new List<OrdenDeTrabajo>();
        public ICollection<OrdenDeTrabajo> OrdenesComoAprobador { get; internal set; } = new List<OrdenDeTrabajo>();
        public ICollection<OrdenHerramienta> HerramientasPrestadas { get; internal set; } = new List<OrdenHerramienta>();
        public ICollection<MovimientoInventario> MovimientosInventario { get; internal set; } = new List<MovimientoInventario>();

        public void ActualizarDatos(string nombre, string apellido, string correo, int rolId, int? areaId)
        {
            if (string.IsNullOrWhiteSpace(nombre)) throw new ArgumentException("El nombre es requerido.", nameof(nombre));
            if (string.IsNullOrWhiteSpace(apellido)) throw new ArgumentException("El apellido es requerido.", nameof(apellido));
            if (string.IsNullOrWhiteSpace(correo)) throw new ArgumentException("El correo es requerido.", nameof(correo));
            if (rolId <= 0) throw new ArgumentOutOfRangeException(nameof(rolId), "El rol es requerido.");

            Nombre = nombre.Trim();
            Apellido = apellido.Trim();
            Correo = correo.Trim();
            // El rol y el área nuevos se leen de nuevo de la base: la navegación vieja ya no es la del usuario
            if (RolId != rolId) Rol = null;
            if (AreaId != areaId) Area = null;
            RolId = rolId;
            AreaId = areaId;
        }

        public void Desactivar()
        {
            if (!activo) throw new InvalidOperationException("El usuario ya está desactivado.");
            activo = false;
        }

        public void Reactivar()
        {
            if (activo) throw new InvalidOperationException("El usuario ya está activo.");
            activo = true;
        }

        // El usuario eligió su contraseña: deja de ser temporal
        public void CambiarContrasena(string hash, DateTime fechaUtc)
        {
            if (string.IsNullOrWhiteSpace(hash)) throw new ArgumentException("La contraseña es requerida.", nameof(hash));
            Contrasena = hash;
            DebeCambiarContrasena = false;
            ContrasenaCambiadaEn = fechaUtc;
        }

        // El administrador fijó una contraseña temporal: el usuario tiene que cambiarla al entrar
        public void RestablecerContrasena(string hashTemporal, DateTime fechaUtc)
        {
            if (string.IsNullOrWhiteSpace(hashTemporal)) throw new ArgumentException("La contraseña es requerida.", nameof(hashTemporal));
            Contrasena = hashTemporal;
            DebeCambiarContrasena = true;
            ContrasenaCambiadaEn = fechaUtc;
        }

        // El algoritmo de hash cambió: es la misma contraseña con otro formato, así que no cambia si es temporal o no
        public void ActualizarHash(string hash)
        {
            if (string.IsNullOrWhiteSpace(hash)) throw new ArgumentException("La contraseña es requerida.", nameof(hash));
            Contrasena = hash;
        }
    }
}
