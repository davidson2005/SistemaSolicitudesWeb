using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SistemaSolicitudesWeb.Constantes;

namespace SistemaSolicitudesWeb.Controllers.Subdirector
{
    // Pantallas del subdirector administrativo (visto bueno del gasto). Solo devuelve vistas. Por ahora sus scripts leen datos
    // de ejemplo (wwwroot\js\Subdirector\fuenteSubdirector.js); al conectar los pedirán a la API por /Proxy/Ordenes/...
    [Authorize(Roles = Roles.SubdirAdmin)]
    public class SubdirectorController : ControladorPantalla
    {
        [HttpGet]
        public IActionResult PorVistoBueno() => VistaPantalla();

        [HttpGet]
        public IActionResult Historial() => VistaPantalla();
    }
}
