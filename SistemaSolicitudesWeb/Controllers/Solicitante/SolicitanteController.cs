using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SistemaSolicitudesWeb.Constantes;

namespace SistemaSolicitudesWeb.Controllers.Solicitante
{
    // Pantallas del solicitante. Solo devuelve vistas: los datos los piden sus scripts a la API por /Proxy/...
    // El valor por defecto es el cerrado (solo SOLICITANTE): el jefe de área abre la misma pantalla de "Nueva solicitud"
    // por JefeAreaController, no por aquí
    [Authorize(Roles = Roles.Solicitante)]
    public class SolicitanteController : ControladorPantalla
    {
        [HttpGet]
        public IActionResult MisSolicitudes() => VistaPantalla();

        [HttpGet]
        public IActionResult NuevaSolicitud()
        {
            // Al enviar, vuelve a su lista
            ViewData["UrlVolver"] = Url.Action("MisSolicitudes", "Solicitante");
            return VistaPantalla();
        }
    }
}
