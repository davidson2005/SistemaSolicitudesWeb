using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SistemaSolicitudesWeb.Constantes;

namespace SistemaSolicitudesWeb.Controllers.Tecnico
{
    // Pantallas del técnico. Solo devuelve vistas: los datos los piden sus scripts a la API por /Proxy/...
    [Authorize(Roles = Roles.Tecnico)]
    public class TecnicoController : ControladorPantalla
    {
        [HttpGet]
        public IActionResult MisOrdenes() => VistaPantalla();

        [HttpGet]
        public IActionResult MisHerramientas() => VistaPantalla();

        // Misma vista que Terminadas del jefe de oficina (la API ya devuelve solo las órdenes de este técnico); solo cambia el subtítulo
        [HttpGet]
        public IActionResult Terminadas()
        {
            ViewData["Subtitulo"] = "Tus órdenes cerradas, de la más reciente a la más antigua.";
            return VistaPantalla("~/Views/JefeOficina/Terminadas.cshtml");
        }

        // Todos piden servicios: las mismas pantallas del solicitante (ver ControladorPantalla)
        [HttpGet]
        public IActionResult MisSolicitudes() => PantallaMisSolicitudes();

        [HttpGet]
        public IActionResult NuevaSolicitud() => PantallaNuevaSolicitud();
    }
}
