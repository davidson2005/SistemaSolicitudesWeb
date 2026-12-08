using System.Text.RegularExpressions;

namespace SistemaSolicitudesWeb.Services.Api
{
    // Decide qué rutas puede pedir el navegador por /Proxy/{ruta}. La API sigue decidiendo por rol con el JWT;
    // esto solo evita que el proxy llegue a lugares que no son de las pantallas (login, recuperación, cuenta) o fuera de /api.
    public static partial class RutaProxy
    {
        // Primer segmento = nombre del controlador de la API. Fuera a propósito: Authenthi, Recuperacion y Cuenta,
        // que tienen su propio flujo en la Web.
        private static readonly string[] Permitidos =
        {
            "Solicitudes", "Ordenes", "Dashboard", "Catalogos", "CatalogosAdmin", "Busqueda", "Reportes",
            "Usuarios", "Areas", "Bitacora", "Herramientas", "Materiales", "Prestamos", "Compras"
        };

        [GeneratedRegex(@"^[A-Za-z0-9_-]+\z")]
        private static partial Regex SegmentoValido();

        // ruta llega ya decodificada por ASP.NET, así que "%2e%2e" aquí es ".." y se rechaza por no cumplir el patrón
        public static bool TryNormalizar(string? ruta, out string rutaApi)
        {
            rutaApi = string.Empty;
            if (string.IsNullOrEmpty(ruta)) return false;

            var segmentos = ruta.Split('/');
            if (!segmentos.All(s => SegmentoValido().IsMatch(s))) return false;

            var controlador = Permitidos.FirstOrDefault(p => p.Equals(segmentos[0], StringComparison.OrdinalIgnoreCase));
            if (controlador is null) return false;

            segmentos[0] = controlador;
            rutaApi = "api/" + string.Join('/', segmentos);
            return true;
        }
    }
}
