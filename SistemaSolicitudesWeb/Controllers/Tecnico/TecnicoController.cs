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
    }
}
