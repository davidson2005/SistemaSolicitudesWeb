namespace SistemaSolicitudesWeb.Services.Api
{
    // Cliente único para hablar con SolicitudesApiWeb.
    // La URL base, el JWT, el JSON y el manejo de errores viven en ApiService.
    public interface IApiService
    {
        Task<ApiResultado> GetAsync(string ruta, CancellationToken cancellationToken = default);
        Task<ApiResultado> PostAsync(string ruta, object? cuerpo, CancellationToken cancellationToken = default);
        Task<ApiResultado> PutAsync(string ruta, object? cuerpo, CancellationToken cancellationToken = default);
        Task<ApiResultado> DeleteAsync(string ruta, CancellationToken cancellationToken = default);

        // Reenvía la petición tal cual (JSON, multipart, descargas) y devuelve la respuesta sin leerla, para copiarla como flujo.
        // null si no hay conexión o se agotó el tiempo. Quien la recibe la libera (Dispose).
        Task<HttpResponseMessage?> ReenviarAsync(HttpMethod metodo, string rutaApi, Stream? cuerpo, string? contentType, CancellationToken cancellationToken = default);
    }
}
