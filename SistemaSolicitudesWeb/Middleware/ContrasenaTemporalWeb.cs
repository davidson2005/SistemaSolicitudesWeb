using SistemaSolicitudesWeb.Services.Login;

namespace SistemaSolicitudesWeb.Middleware
{
    // Quien entró con contraseña temporal solo puede cambiarla. La API ya lo impone con su propio middleware;
    // este lleva al usuario a la pantalla correcta en lugar de dejarlo ver errores 403 en cada vista.
    public sealed class ContrasenaTemporalWeb
    {
        private const string RutaCambio = "/Cuenta/CambiarContraseña";

        // Rutas que siguen disponibles: cambiar la contraseña, salir y los archivos que usan esas páginas
        private static readonly string[] RutasPermitidas =
        {
            RutaCambio, "/Login/CerrarSesion", "/Login/Index", "/favicon.ico"
        };

        private static readonly string[] PrefijosEstaticos = { "/css/", "/js/", "/lib/", "/img/" };

        private readonly RequestDelegate _siguiente;

        public ContrasenaTemporalWeb(RequestDelegate siguiente)
        {
            _siguiente = siguiente;
        }

        public async Task InvokeAsync(HttpContext contexto)
        {
            var temporal = contexto.User.Identity?.IsAuthenticated == true
                && contexto.User.HasClaim(c => c.Type == LoginService.ClaimCambiarContrasena);

            if (!temporal || EstaPermitida(contexto.Request.Path.Value ?? string.Empty))
            {
                await _siguiente(contexto);
                return;
            }

            if (EsPeticionDeJavaScript(contexto.Request))
            {
                contexto.Response.StatusCode = StatusCodes.Status403Forbidden;
                await contexto.Response.WriteAsJsonAsync(new
                {
                    mensaje = "Tu contraseña es temporal. Cámbiala para continuar.",
                    cambiarContrasena = true
                });
                return;
            }

            // Kestrel no acepta la "ñ" sin codificar en el encabezado Location (responde 500)
            contexto.Response.Redirect(new PathString(RutaCambio).ToUriComponent());
        }

        private static bool EstaPermitida(string ruta)
        {
            // Request.Path ya viene decodificado: "/js/..%2FAdmin" llega como "/js/../Admin" y no debe pasar por su prefijo
            if (ruta.Contains("..", StringComparison.Ordinal)) return false;

            var limpia = ruta.TrimEnd('/');
            return RutasPermitidas.Any(r => r.Equals(limpia, StringComparison.OrdinalIgnoreCase))
                // Solo archivos (con extensión): un controlador futuro llamado Js, Css, Lib o Img no se salta el bloqueo
                || (Path.HasExtension(ruta) && PrefijosEstaticos.Any(p => ruta.StartsWith(p, StringComparison.OrdinalIgnoreCase)));
        }

        // Navegacion.js y apiClient.js piden con fetch: una redirección a una página las confundiría con sesión vencida
        private static bool EsPeticionDeJavaScript(HttpRequest peticion) =>
            peticion.Headers["X-Requested-With"] == "fetch"
            || peticion.Headers.Accept.ToString().Contains("application/json", StringComparison.OrdinalIgnoreCase);
    }
}
