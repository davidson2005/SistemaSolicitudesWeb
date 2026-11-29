namespace SistemaSolicitudesWeb.Middleware
{
    // A dónde vuelve quien pasó el límite de peticiones por IP (Program.cs): el formulario de recuperación a sí mismo y los demás al login.
    // Las "ñ" van codificadas: Kestrel no las acepta en el encabezado Location (responde 500).
    public static class LimiteDePeticiones
    {
        public const string DestinoLogin = "/Login/Index?demasiadosIntentos=true";
        public const string DestinoRecuperacion = "/Recuperacion/RecuperarContrase%C3%B1a?demasiadosIntentos=true";

        public static string DestinoDeRechazo(PathString ruta) =>
            ruta.StartsWithSegments("/Recuperacion", StringComparison.OrdinalIgnoreCase) ? DestinoRecuperacion : DestinoLogin;
    }
}
