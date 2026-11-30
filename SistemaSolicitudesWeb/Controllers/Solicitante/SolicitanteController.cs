using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SistemaSolicitudesWeb.Constantes;

namespace SistemaSolicitudesWeb.Controllers.Solicitante
{
    // Pantallas del solicitante. Solo devuelve vistas: los datos los piden sus scripts a la API por /Proxy/...
    // MVC suma el [Authorize] de clase y el de acción (hay que cumplir ambos): la clase deja el grupo más amplio
    // (quien dirige el área también crea solicitudes) y MisSolicitudes lo reduce al solicitante
    [Authorize(Roles = Roles.Solicitante + "," + Roles.JefeAreaSolicitante)]
    public class SolicitanteController : ControladorPantalla
    {
        [HttpGet]
        [Authorize(Roles = Roles.Solicitante)]
        public IActionResult MisSolicitudes() => VistaPantalla();

        [HttpGet]
        public IActionResult NuevaSolicitud()
        {
            // Al enviar, cada rol vuelve a su propia lista
            ViewData["UrlVolver"] = User.IsInRole(Roles.JefeAreaSolicitante)
                ? Url.Action("Historial", "JefeArea")
                : Url.Action("MisSolicitudes", "Solicitante");
            return VistaPantalla();
        }
    }
}
