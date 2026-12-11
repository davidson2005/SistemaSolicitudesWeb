using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SistemaSolicitudesWeb.Constantes;

namespace SistemaSolicitudesWeb.Controllers.Encargado
{
    // Pantallas del jefe ejecutor (el Encargado de Mantenimiento). Solo devuelve vistas. Las suyas leen por ahora datos de ejemplo
    // (wwwroot\js\Encargado\fuenteEncargado.js). Las tres compartidas renderizan la vista de otro rol que la API también le permite,
    // sin ampliar el [Authorize] de ese otro controlador (receta de pantallas-web-por-rol)
    [Authorize(Roles = Roles.JefeEjecutor)]
    public class EncargadoController : ControladorPantalla
    {
        [HttpGet]
        public IActionResult PorAceptar() => VistaPantalla();

        [HttpGet]
        public IActionResult Autorizaciones() => VistaPantalla();

        [HttpGet]
        public IActionResult PorCerrar() => VistaPantalla();

        [HttpGet]
        public IActionResult Prestamos() => VistaPantalla();

        // Conectada: la API deja asignar técnico al jefe ejecutor (Rol.AsignanTecnico)
        [HttpGet]
        public IActionResult AsignarTecnico() => VistaPantalla("~/Views/JefeOficina/AsignarTecnico.cshtml");

        // Sin conectar, como en el administrador (la API deja al jefe ejecutor registrar compras y generar reportes)
        [HttpGet]
        public IActionResult Compras() => VistaPantalla("~/Views/Admin/Compras.cshtml");

        [HttpGet]
        public IActionResult Reportes() => VistaPantalla("~/Views/Admin/Reportes.cshtml");

        // Todos piden servicios: las mismas pantallas del solicitante (ver ControladorPantalla)
        [HttpGet]
        public IActionResult MisSolicitudes() => PantallaMisSolicitudes();

        [HttpGet]
        public IActionResult NuevaSolicitud() => PantallaNuevaSolicitud();
    }
}
