using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SistemaSolicitudesWeb.Constantes;

namespace SistemaSolicitudesWeb.Controllers.Finanzas
{
    // Pantallas de Finanzas (último paso de la autorización del gasto: partida, monto y cotización). Solo devuelve vistas.
    // Por ahora sus scripts leen datos de ejemplo (wwwroot\js\Finanzas\fuenteFinanzas.js); al conectar los pedirán a la API
    // por /Proxy/Ordenes/...
    [Authorize(Roles = Roles.Finanzas)]
    public class FinanzasController : ControladorPantalla
    {
        [HttpGet]
        public IActionResult PorAutorizar() => VistaPantalla();

        [HttpGet]
        public IActionResult Historial() => VistaPantalla();

        // Todos piden servicios: las mismas pantallas del solicitante (ver ControladorPantalla)
        [HttpGet]
        public IActionResult MisSolicitudes() => PantallaMisSolicitudes();

        [HttpGet]
        public IActionResult NuevaSolicitud() => PantallaNuevaSolicitud();
    }
}
