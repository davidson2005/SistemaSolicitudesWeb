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

        // Quien dirige el área también crea solicitudes (quedan directo para mantenimiento). Son las mismas pantallas del
        // solicitante (ver ControladorPantalla); "Mis solicitudes" muestra solo las que él creó, no las de su área
        [HttpGet]
        public IActionResult MisSolicitudes() => PantallaMisSolicitudes();

        [HttpGet]
        public IActionResult NuevaSolicitud() => PantallaNuevaSolicitud();
    }
}
