namespace SolicitudesApiWeb
{
    // El JWT dice quién es el usuario, pero no si su contraseña es temporal: eso lo revisa la API en la base en cada petición (Program.cs,
    // OnTokenValidated) y lo deja en HttpContext.Items. Mientras sea temporal, solo se permite cambiarla
    public class ContrasenaTemporal
    {
        public const string ClaveEnLaPeticion = "ContrasenaTemporal";
        private const string RutaCambio = "/api/Cuenta/Contrasena";

        private readonly RequestDelegate _siguiente;

        public ContrasenaTemporal(RequestDelegate siguiente)
        {
            _siguiente = siguiente;
        }

        public async Task InvokeAsync(HttpContext contexto)
        {
            var esCambio = HttpMethods.IsPut(contexto.Request.Method)
                && contexto.Request.Path.Value?.TrimEnd('/').Equals(RutaCambio, StringComparison.OrdinalIgnoreCase) == true;

            if (contexto.Items.ContainsKey(ClaveEnLaPeticion) && !esCambio)
            {
                contexto.Response.StatusCode = StatusCodes.Status403Forbidden;
                await contexto.Response.WriteAsJsonAsync(new
                {
                    mensaje = "Tu contraseña es temporal. Cámbiala para continuar.",
                    cambiarContrasena = true
                });
                return;
            }

            await _siguiente(contexto);
        }
    }
}
