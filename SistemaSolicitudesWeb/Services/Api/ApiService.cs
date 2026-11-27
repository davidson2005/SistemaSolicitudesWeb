using System.Net.Http.Headers;
using System.Net.Http.Json;

namespace SistemaSolicitudesWeb.Services.Api
{
    // Typed Client: el HttpClient llega configurado desde Program.cs (URL base, encabezados y timeout)
    public class ApiService : IApiService
    {
        private readonly HttpClient _httpClient;
        private readonly IHttpContextAccessor _httpContextAccessor;
        private readonly ILogger<ApiService> _logger;

        public ApiService(HttpClient httpClient, IHttpContextAccessor httpContextAccessor, ILogger<ApiService> logger)
        {
            _httpClient = httpClient;
            _httpContextAccessor = httpContextAccessor;
            _logger = logger;
        }

        public Task<ApiResultado> GetAsync(string ruta, CancellationToken cancellationToken = default)
            => EnviarAsync(HttpMethod.Get, ruta, null, cancellationToken);

        public Task<ApiResultado> PostAsync(string ruta, object? cuerpo, CancellationToken cancellationToken = default)
            => EnviarAsync(HttpMethod.Post, ruta, cuerpo, cancellationToken);

        public Task<ApiResultado> PutAsync(string ruta, object? cuerpo, CancellationToken cancellationToken = default)
            => EnviarAsync(HttpMethod.Put, ruta, cuerpo, cancellationToken);

        public Task<ApiResultado> DeleteAsync(string ruta, CancellationToken cancellationToken = default)
            => EnviarAsync(HttpMethod.Delete, ruta, null, cancellationToken);

        private async Task<ApiResultado> EnviarAsync(HttpMethod metodo, string ruta, object? cuerpo, CancellationToken cancellationToken)
        {
            // La ruta es relativa a ApiSettings:BaseUrl, por ejemplo "api/Dashboard/Resumen"
            using var peticion = new HttpRequestMessage(metodo, ruta.TrimStart('/'));

            if (cuerpo is not null)
            {
                peticion.Content = JsonContent.Create(cuerpo, options: ApiResultado.OpcionesJson);
            }

            // La API ve la IP de este servidor, no la del visitante: se la pasa para sus límites por IP (la API solo la acepta de los
            // proxies de ForwardedHeaders:ProxiesConocidos, así que nadie puede inventarla desde fuera)
            var ip = _httpContextAccessor.HttpContext?.Connection.RemoteIpAddress?.ToString();
            if (!string.IsNullOrEmpty(ip))
            {
                peticion.Headers.TryAddWithoutValidation("X-Forwarded-For", ip);
            }

            // Si el usuario ya inició sesión, mandamos el JWT que guardamos en la cookie al hacer login
            var token = _httpContextAccessor.HttpContext?.User.FindFirst("JWToken")?.Value;
            if (!string.IsNullOrEmpty(token))
            {
                peticion.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            }

            try
            {
                using var respuesta = await _httpClient.SendAsync(peticion, cancellationToken);
                var contenido = await respuesta.Content.ReadAsStringAsync(cancellationToken);

                if (!respuesta.IsSuccessStatusCode)
                {
                    _logger.LogWarning("La API respondió {Codigo} en {Metodo} {Ruta}", (int)respuesta.StatusCode, metodo, ruta);
                }

                return ApiResultado.Respuesta(respuesta.StatusCode, contenido);
            }
            catch (HttpRequestException ex)
            {
                _logger.LogError(ex, "No se pudo conectar con la API en {Metodo} {Ruta}", metodo, ruta);
                return ApiResultado.ErrorConexion();
            }
            catch (TaskCanceledException ex) when (!cancellationToken.IsCancellationRequested)
            {
                // Se agotó el tiempo de espera configurado en Program.cs
                _logger.LogError(ex, "Tiempo de espera agotado llamando a la API en {Metodo} {Ruta}", metodo, ruta);
                return ApiResultado.ErrorConexion();
            }
        }
    }
}
