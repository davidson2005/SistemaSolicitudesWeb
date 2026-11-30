using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SistemaSolicitudesWeb.Services.Api;
using SistemaSolicitudesWeb.Services.Login;

namespace SistemaSolicitudesWeb.Controllers.Proxy
{
    // Un solo lugar para que las pantallas hablen con la API (JSON, subida de archivos, descarga de PDF).
    // No da acceso a nada nuevo: la API sigue decidiendo por rol con el JWT de la sesión, que nunca sale de la cookie.
    [Authorize]
    // POST, PUT y DELETE exigen el token antiforgery en el encabezado RequestVerificationToken (apiClient.js lo manda)
    [AutoValidateAntiforgeryToken]
    // Igual que el mayor de los límites de la API (el dictamen con fotos): 32 MB
    [RequestSizeLimit(LimiteBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = LimiteBytes)]
    // El cuerpo se reenvía como flujo: MVC no debe leer el formulario antes
    [SinLecturaDelFormulario]
    public class ProxyController : Controller
    {
        private const long LimiteBytes = 32 * 1024 * 1024;
        private static readonly TimeSpan TiempoMaximoCopiaPorOmision = TimeSpan.FromMinutes(5);

        // Lo único que la API devuelve a las pantallas. Cualquier otro tipo (por ejemplo text/html de un archivo subido por un usuario)
        // se entrega como descarga opaca: de lo contrario el navegador lo ejecutaría con el origen de la aplicación
        private static readonly string[] TiposPermitidos = { "application/json", "application/pdf", "image/jpeg", "image/png" };

        private readonly IApiService _apiService;
        private readonly ILoginService _loginService;
        private readonly TimeSpan _tiempoMaximoCopia;

        public ProxyController(IApiService apiService, ILoginService loginService, TimeSpan? tiempoMaximoCopia = null)
        {
            _apiService = apiService;
            _loginService = loginService;
            _tiempoMaximoCopia = tiempoMaximoCopia ?? TiempoMaximoCopiaPorOmision;
        }

        [AcceptVerbs("GET", "POST", "PUT", "DELETE")]
        [Route("Proxy/{**ruta}")]
        public async Task<IActionResult> Reenviar(string? ruta, CancellationToken cancellationToken)
        {
            if (!RutaProxy.TryNormalizar(ruta, out var rutaApi))
                return BadRequest(new { mensaje = "Ruta no válida." });

            var metodo = new HttpMethod(Request.Method);
            var conCuerpo = HttpMethods.IsPost(Request.Method) || HttpMethods.IsPut(Request.Method);

            using var respuesta = await _apiService.ReenviarAsync(
                metodo, rutaApi + Request.QueryString.Value,
                conCuerpo ? Request.Body : null, conCuerpo ? Request.ContentType : null, cancellationToken);

            if (respuesta is null)
                return StatusCode(StatusCodes.Status503ServiceUnavailable, new { mensaje = "Sin conexión con el servidor, intenta más tarde." });

            if (respuesta.StatusCode == System.Net.HttpStatusCode.Unauthorized)
            {
                // El JWT venció (dura menos que la cookie): se cierra la sesión para que vuelva a entrar
                await _loginService.CerrarSesionAsync();
                return Unauthorized();
            }

            // Solo se copian el código, el tipo y el nombre de descarga: ni cookies ni encabezados propios de la conexión
            Response.StatusCode = (int)respuesta.StatusCode;
            var tipo = respuesta.Content.Headers.ContentType;
            if (tipo is not null && TiposPermitidos.Contains(tipo.MediaType, StringComparer.OrdinalIgnoreCase))
            {
                Response.ContentType = tipo.ToString();
                if (respuesta.Content.Headers.ContentDisposition is { } disposicion)
                    Response.Headers.ContentDisposition = disposicion.ToString();
            }
            else
            {
                Response.ContentType = "application/octet-stream";
                Response.Headers.ContentDisposition = "attachment";
            }
            // Son datos de una cuenta: no se guardan en cachés, y el navegador no adivina otro tipo (evidencias subidas por usuarios)
            Response.Headers.CacheControl = "no-store";
            Response.Headers["X-Content-Type-Options"] = "nosniff";
            // Igual que la API en sus archivos: nada de lo que llegue aquí puede ejecutar scripts ni cargar recursos con el origen de la aplicación.
            // Un PDF es la excepción: no ejecuta nada en el origen de la página y "sandbox" rompe el visor de PDF del navegador
            if (!string.Equals(Response.ContentType?.Split(';')[0].Trim(), "application/pdf", StringComparison.OrdinalIgnoreCase))
                Response.Headers.ContentSecurityPolicy = "default-src 'none'; sandbox";

            // Los 120 s de ReenviarAsync llegan hasta los encabezados; la copia del cuerpo tiene su propio tope para que
            // una descarga colgada no deje la conexión abierta sin límite
            using var copia = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            copia.CancelAfter(_tiempoMaximoCopia);
            try
            {
                await respuesta.Content.CopyToAsync(Response.Body, copia.Token);
            }
            catch (OperationCanceledException)
            {
                // Ya se enviaron los encabezados: solo queda cortar la respuesta
                HttpContext.Abort();
            }
            return new EmptyResult();
        }
    }
}
