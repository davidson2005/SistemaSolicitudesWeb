using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SistemaSolicitudesWeb.Constantes;

namespace SistemaSolicitudesWeb.Controllers.Solicitante
{
    // Pantallas del solicitante. Solo devuelve vistas: los datos los piden sus scripts a la API por /Proxy/...
    // El valor por defecto es el cerrado (solo SOLICITANTE): los demás roles abren las mismas pantallas desde su
    // propio controlador (ver ControladorPantalla.PantallaMisSolicitudes), no por aquí
    [Authorize(Roles = Roles.Solicitante)]
    public class SolicitanteController : ControladorPantalla
    {
        [HttpGet]
        public IActionResult MisSolicitudes() => PantallaMisSolicitudes();

        [HttpGet]
        public IActionResult NuevaSolicitud() => PantallaNuevaSolicitud();
    }
}
