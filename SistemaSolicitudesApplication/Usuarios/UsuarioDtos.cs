using System.ComponentModel.DataAnnotations;

namespace SistemaSolicitudesApplication.Usuarios
{
    // Una fila de la lista de usuarios. Nunca lleva la contraseña ni su hash
    public class UsuarioDto
    {
        public int Id { get; set; }
        public string Nombre { get; set; } = string.Empty;
        public string Apellido { get; set; } = string.Empty;
        public string Correo { get; set; } = string.Empty;
        public bool Activo { get; set; }
        public DateTime FechaCreacion { get; set; }
        public int RolId { get; set; }
        public string Rol { get; set; } = string.Empty;
        public int? AreaId { get; set; }
        public string? Area { get; set; }
    }

    // Alta de un usuario. Los largos máximos y el formato del correo los valida UsuarioService después de quitar espacios
    public class CrearUsuarioDto
    {
        [Required(ErrorMessage = "Escribe el nombre.")]
        public string Nombre { get; set; } = string.Empty;

        [Required(ErrorMessage = "Escribe el apellido.")]
        public string Apellido { get; set; } = string.Empty;

        [Required(ErrorMessage = "Escribe el correo.")]
        public string Correo { get; set; } = string.Empty;

        [Required(ErrorMessage = "Escribe la contraseña inicial.")]
        public string Contrasena { get; set; } = string.Empty;

        public int RolId { get; set; }

        public int? AreaId { get; set; }
    }

    // Edición de los datos del usuario. La contraseña y el estado (activo) se cambian con sus propias acciones
    public class ActualizarUsuarioDto
    {
        [Required(ErrorMessage = "Escribe el nombre.")]
        public string Nombre { get; set; } = string.Empty;

        [Required(ErrorMessage = "Escribe el apellido.")]
        public string Apellido { get; set; } = string.Empty;

        [Required(ErrorMessage = "Escribe el correo.")]
        public string Correo { get; set; } = string.Empty;

        public int RolId { get; set; }

        public int? AreaId { get; set; }
    }

    public class MotivoUsuarioDto
    {
        public string? Motivo { get; set; }
    }

    // El administrador fija una contraseña nueva (olvido o primer acceso)
    public class RestablecerContrasenaDto
    {
        [Required(ErrorMessage = "Escribe la contraseña nueva.")]
        public string ContrasenaNueva { get; set; } = string.Empty;
    }

    // Cada usuario cambia la suya: tiene que conocer la actual
    public class CambiarContrasenaDto
    {
        [Required(ErrorMessage = "Escribe tu contraseña actual.")]
        public string ContrasenaActual { get; set; } = string.Empty;

        [Required(ErrorMessage = "Escribe la contraseña nueva.")]
        public string ContrasenaNueva { get; set; } = string.Empty;
    }
}
