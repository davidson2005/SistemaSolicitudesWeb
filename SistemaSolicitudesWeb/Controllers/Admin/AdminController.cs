using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SistemaSolicitudesWeb.Services.Api;

namespace SistemaSolicitudesWeb.Controllers.Admin
{
    [Authorize(Roles = "ADMINISTRADOR")]
    public class AdminController : Controller
    {
        private readonly IApiService _apiService;

        public AdminController(IApiService apiService)
        {
            _apiService = apiService;
        }

        // ?folio= llega desde el buscador de la barra superior; la vista lo pasa a Solicitudes.js
        [HttpGet]
        public IActionResult Solicitudes(string? folio)
        {
            ViewData["Folio"] = folio;
            return VistaAdmin();
        }

        [HttpGet]
        public IActionResult DashBoardPrincipal()
        {
            return VistaAdmin();
        }

        // Datos de las tarjetas, alertas y eficiencia del dashboard (los pide la vista con fetch)
        [HttpGet]
        public async Task<IActionResult> ObtenerResumenDashboard()
        {
            return await ReenviarGetApi("api/Dashboard/Resumen");
        }

        // Tabla de solicitudes recientes, paginada
        [HttpGet]
        public async Task<IActionResult> ObtenerSolicitudesRecientes(int pagina = 1, int tamanoPagina = 5)
        {
            return await ReenviarGetApi($"api/Dashboard/SolicitudesRecientes?pagina={pagina}&tamanoPagina={tamanoPagina}");
        }

        // Tabla de la vista Solicitudes: paginada y con filtros opcionales (estado, folio, orden)
        [HttpGet]
        public async Task<IActionResult> ObtenerSolicitudes(int pagina = 1, int tamanoPagina = 10, string? estado = null, string? folio = null, string? orden = null)
        {
            var ruta = $"api/Solicitudes?pagina={pagina}&tamanoPagina={tamanoPagina}"
                     + $"&estado={Uri.EscapeDataString(estado ?? string.Empty)}"
                     + $"&folio={Uri.EscapeDataString(folio ?? string.Empty)}"
                     + $"&orden={Uri.EscapeDataString(orden ?? string.Empty)}";
            return await ReenviarGetApi(ruta);
        }

        // Buscador de la barra superior (folio, técnico o recurso)
        [HttpGet]
        public async Task<IActionResult> Buscar(string? termino)
        {
            return await ReenviarGetApi($"api/Busqueda?termino={Uri.EscapeDataString(termino ?? string.Empty)}");
        }

        // Llama a la API (ApiService agrega el JWT) y devuelve el JSON tal cual a la vista
        private async Task<IActionResult> ReenviarGetApi(string ruta)
        {
            var resultado = await _apiService.GetAsync(ruta, HttpContext.RequestAborted);

            if (resultado.SinConexion)
            {
                return StatusCode(StatusCodes.Status503ServiceUnavailable, new { mensaje = "No se pudo conectar con la API." });
            }

            if (resultado.NoAutorizado)
            {
                // El JWT expiró (dura menos que la cookie): cerramos sesión para que vuelva a entrar
                await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
                return Unauthorized();
            }

            if (!resultado.Exito)
            {
                return StatusCode((int)resultado.CodigoEstado!, new { mensaje = "La API devolvió un error." });
            }

            return Content(resultado.Contenido, "application/json");
        }

       

        // Navegacion.js pide las vistas con fetch y el encabezado X-Requested-With: fetch.
        // En ese caso se devuelve solo el contenido (sin layout) para inyectarlo en la zona blanca;
        // si se entra por la URL directa, se devuelve la vista completa con el menú.
        private IActionResult VistaAdmin(string? nombreVista = null, object? modelo = null)
        {
            var esFetch = Request.Headers["X-Requested-With"] == "fetch";
            return esFetch ? PartialView(nombreVista, modelo) : View(nombreVista, modelo);
        }
    }
}
