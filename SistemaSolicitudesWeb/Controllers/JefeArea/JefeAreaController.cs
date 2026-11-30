using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SistemaSolicitudesWeb.Constantes;

namespace SistemaSolicitudesWeb.Controllers.JefeArea
{
    // Pantallas del jefe de área. Solo devuelve vistas: los datos los piden sus scripts a la API por /Proxy/...
    [Authorize(Roles = Roles.JefeAreaSolicitante)]
    public class JefeAreaController : ControladorPantalla
    {
        [HttpGet]
        public IActionResult PorAprobar() => VistaPantalla();

        [HttpGet]
        public IActionResult Historial() => VistaPantalla();

        // Quien dirige el área también crea solicitudes (quedan directo para mantenimiento). Es la misma pantalla del solicitante;
        // al enviar vuelve a su Historial
        [HttpGet]
        public IActionResult NuevaSolicitud()
        {
            ViewData["UrlVolver"] = Url.Action("Historial", "JefeArea");
            return VistaPantalla("~/Views/Solicitante/NuevaSolicitud.cshtml");
        }
    }
}
