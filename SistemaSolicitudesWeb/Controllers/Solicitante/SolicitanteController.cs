using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SistemaSolicitudesWeb.Constantes;

namespace SistemaSolicitudesWeb.Controllers.Solicitante
{
    // Pantallas del solicitante. Solo devuelve vistas: los datos los piden sus scripts a la API por /Proxy/...
    [Authorize(Roles = Roles.Solicitante)]
    public class SolicitanteController : ControladorPantalla
    {
        [HttpGet]
        public IActionResult MisSolicitudes() => VistaPantalla();

        [HttpGet]
        public IActionResult NuevaSolicitud() => VistaPantalla();
    }
}
