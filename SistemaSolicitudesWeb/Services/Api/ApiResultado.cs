using System.Net;
using System.Text.Json;

namespace SistemaSolicitudesWeb.Services.Api
{
    // Resultado de una llamada a la API: nunca lanza excepción por errores HTTP o de conexión
    public class ApiResultado
    {
        // Mismas opciones que usa ASP.NET (camelCase e insensible a mayúsculas/minúsculas)
        internal static readonly JsonSerializerOptions OpcionesJson = new(JsonSerializerDefaults.Web);

        // null cuando no se pudo conectar con la API (caída, timeout, certificado, etc.)
        public HttpStatusCode? CodigoEstado { get; }

        // Cuerpo de la respuesta tal cual lo mandó la API (normalmente JSON)
        public string Contenido { get; }

        public bool SinConexion => CodigoEstado is null;
        public bool Exito => CodigoEstado is not null && (int)CodigoEstado >= 200 && (int)CodigoEstado < 300;
        public bool NoAutorizado => CodigoEstado == HttpStatusCode.Unauthorized;

        private ApiResultado(HttpStatusCode? codigoEstado, string contenido)
        {
            CodigoEstado = codigoEstado;
            Contenido = contenido;
        }

        public static ApiResultado Respuesta(HttpStatusCode codigoEstado, string contenido) => new(codigoEstado, contenido);
        public static ApiResultado ErrorConexion() => new(null, string.Empty);

        // Convierte el JSON de la respuesta al tipo indicado (null si viene vacío)
        public T? Leer<T>()
        {
            if (string.IsNullOrWhiteSpace(Contenido)) return default;
            return JsonSerializer.Deserialize<T>(Contenido, OpcionesJson);
        }
    }
}
