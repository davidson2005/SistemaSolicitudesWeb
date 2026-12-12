namespace SistemaSolicitudesWeb.Services.Api.Dtos
{
    // Lo que devuelve POST api/Authenthi/Login
    public class LoginRespuestaDto
    {
        public bool Exito { get; set; }
        public string? Mensaje { get; set; }
        public string? Token { get; set; }
        // La contraseña es temporal: solo puede cambiarla
        public bool DebeCambiarContrasena { get; set; }
        public UsuarioLoginDto? User { get; set; }
    }

    public class UsuarioLoginDto
    {
        public int Id { get; set; }
        public string? Nombre { get; set; }
        public string? Correo { get; set; }
        public string? Rol { get; set; }
    }
}
