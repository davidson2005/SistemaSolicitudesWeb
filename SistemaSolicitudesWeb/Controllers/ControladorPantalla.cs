using Microsoft.AspNetCore.Mvc;

namespace SistemaSolicitudesWeb.Controllers
{
    // Base de los controladores que devuelven pantallas dentro del layout con menú.
    // Navegacion.js pide las vistas con fetch y el encabezado X-Requested-With: fetch: en ese caso se devuelve solo el
    // contenido (sin layout) para inyectarlo en la zona blanca; si se entra por la URL directa, la vista completa con el menú.
    public abstract class ControladorPantalla : Controller
    {
        protected IActionResult VistaPantalla(string? nombreVista = null, object? modelo = null)
        {
            var esFetch = Request.Headers["X-Requested-With"] == "fetch";
            return esFetch ? PartialView(nombreVista, modelo) : View(nombreVista, modelo);
        }
    }
}
