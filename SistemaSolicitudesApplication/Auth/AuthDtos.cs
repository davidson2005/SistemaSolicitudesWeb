namespace SistemaSolicitudesApplication.Auth
{
    public class LoginRequest
    {
        public string Correo { get; set; } = string.Empty;
        public string Contrasena { get; set; } = string.Empty;
        // Opcional: el rol de cada usuario es único y lo da la base de datos. Si se manda, debe coincidir con el registrado
        public string? Rol { get; set; }
    }

    // Respuesta de api/Authenthi/Login (la Web la lee con su propio LoginRespuestaDto)
    public class LoginRespuestaDto
    {
        public bool Exito { get; set; }
        public string Mensaje { get; set; } = string.Empty;
        public string Token { get; set; } = string.Empty;
        // La contraseña es temporal: el cliente debe llevar al usuario a cambiarla (la API no le deja hacer otra cosa)
        public bool DebeCambiarContrasena { get; set; }
        public UsuarioLoginDto User { get; set; } = new();
    }

    public class UsuarioLoginDto
    {
        public int Id { get; set; }
        public string Nombre { get; set; } = string.Empty;
        public string Correo { get; set; } = string.Empty;
        public string Rol { get; set; } = string.Empty;
    }

    public class SolicitarRecuperacionDto
    {
        public string? Correo { get; set; }
    }

    public class RestablecerConTokenDto
    {
        public string? Token { get; set; }
        public string? ContrasenaNueva { get; set; }
    }
}
