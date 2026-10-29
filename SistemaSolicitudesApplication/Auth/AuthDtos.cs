namespace SistemaSolicitudesApplication.Auth
{
    public class LoginRequest
    {
        public string Correo { get; set; } = string.Empty;
        public string Contrasena { get; set; } = string.Empty;
        public string Rol { get; set; } = string.Empty;

    }

    // Respuesta de api/Authenthi/Login (la Web la lee con su propio LoginRespuestaDto)
    public class LoginRespuestaDto
    {
        public bool Exito { get; set; }
        public string Mensaje { get; set; } = string.Empty;
        public string Token { get; set; } = string.Empty;
        public UsuarioLoginDto User { get; set; } = new();
    }

    public class UsuarioLoginDto
    {
        public int Id { get; set; }
        public string Nombre { get; set; } = string.Empty;
        public string Correo { get; set; } = string.Empty;
        public string Rol { get; set; } = string.Empty;
    }
}
