namespace SistemaSolicitudesWeb.Services.Login
{
    // Lo que el controlador necesita saber del intento de inicio de sesión
    public class ResultadoLogin
    {
        public bool Exito { get; private init; }
        public string? Error { get; private init; }
        public string Rol { get; private init; } = string.Empty;

        public static ResultadoLogin Correcto(string rol) => new() { Exito = true, Rol = rol };
        public static ResultadoLogin Fallido(string error) => new() { Exito = false, Error = error };
    }
}
