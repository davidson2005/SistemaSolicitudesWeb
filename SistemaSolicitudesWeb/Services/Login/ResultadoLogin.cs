namespace SistemaSolicitudesWeb.Services.Login
{
    // Lo que el controlador necesita saber del intento de inicio de sesión
    public class ResultadoLogin
    {
        public bool Exito { get; private init; }
        public string? Error { get; private init; }
        public string Rol { get; private init; } = string.Empty;
        public bool DebeCambiarContrasena { get; private init; }

        public static ResultadoLogin Correcto(string rol, bool debeCambiarContrasena = false) =>
            new() { Exito = true, Rol = rol, DebeCambiarContrasena = debeCambiarContrasena };
        public static ResultadoLogin Fallido(string error) => new() { Exito = false, Error = error };
    }
}
