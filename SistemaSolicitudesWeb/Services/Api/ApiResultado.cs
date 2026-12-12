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

        // Convierte el JSON de la respuesta al tipo indicado (null si viene vacío o no es JSON)
        public T? Leer<T>()
        {
            if (string.IsNullOrWhiteSpace(Contenido)) return default;
            try
            {
                return JsonSerializer.Deserialize<T>(Contenido, OpcionesJson);
            }
            catch (JsonException)
            {
                // Una respuesta que no es JSON (por ejemplo una página de error de un proxy) se trata como vacía
                return default;
            }
        }

        // El "mensaje" con que la API explica un error ({ mensaje: "..." }), o null si no lo trae o el cuerpo no es JSON
        public string? LeerMensaje()
        {
            if (string.IsNullOrWhiteSpace(Contenido)) return null;
            try
            {
                using var documento = JsonDocument.Parse(Contenido);
                return documento.RootElement.ValueKind == JsonValueKind.Object
                    && documento.RootElement.TryGetProperty("mensaje", out var mensaje)
                    && mensaje.ValueKind == JsonValueKind.String
                        ? mensaje.GetString()
                        : null;
            }
            catch (JsonException)
            {
                return null;
            }
        }
    }
}
