using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SistemaSolicitudesWeb.Constantes;

namespace SistemaSolicitudesWeb.Controllers.JefeOficina
{
    // Pantallas del jefe de oficina. Solo devuelve vistas: los datos los piden sus scripts a la API por /Proxy/...
    [Authorize(Roles = Roles.JefeOficina)]
    public class JefeOficinaController : ControladorPantalla
    {
        [HttpGet]
        public IActionResult AsignarTecnico() => VistaPantalla();

        [HttpGet]
        public IActionResult MiEquipo() => VistaPantalla();

        [HttpGet]
        public IActionResult Terminadas() => VistaPantalla();

        // Todos piden servicios: las mismas pantallas del solicitante (ver ControladorPantalla)
        [HttpGet]
        public IActionResult MisSolicitudes() => PantallaMisSolicitudes();

        [HttpGet]
        public IActionResult NuevaSolicitud() => PantallaNuevaSolicitud();
    }
}
