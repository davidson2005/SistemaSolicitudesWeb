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
    }
}
