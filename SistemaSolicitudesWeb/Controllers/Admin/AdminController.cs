using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SistemaSolicitudesWeb.Constantes;
using SistemaSolicitudesWeb.Services.Api;
using SistemaSolicitudesWeb.Services.Login;
using SistemaSolicitudesWeb.ViewModels.OrdenViewModels;
using SistemaSolicitudesWeb.ViewModels.SolicitudViewModels;

namespace SistemaSolicitudesWeb.Controllers.Admin
{
    [Authorize(Roles = Roles.SuperAdmin)]
    public class AdminController : ControladorPantalla
    {
        private readonly IApiService _apiService;
        private readonly ILoginService _loginService;

        public AdminController(IApiService apiService, ILoginService loginService)
        {
            _apiService = apiService;
            _loginService = loginService;
        }

        // ?folio= llega desde el buscador de la barra superior; la vista lo pasa a Solicitudes.js
        [HttpGet]
        public IActionResult Solicitudes(string? folio)
        {
            ViewData["Folio"] = folio;
            return VistaPantalla();
        }

        [HttpGet]
        public IActionResult DashBoardPrincipal()
        {
            return VistaPantalla();
        }

        // Usuarios y técnicos. Vista sin conectar por ahora: los datos salen de wwwroot/js/Usuarios/fuenteEjemplo.js
        [HttpGet]
        public IActionResult Usuarios()
        {
            return VistaPantalla();
        }

        // Catálogos (edificios, lugares, tipos de servicio, categorías, condiciones y estados). Sin conectar por ahora:
        // los datos salen de wwwroot/js/Catalogos/fuenteCatalogos.js
        [HttpGet]
        public IActionResult Catalogos()
        {
            return VistaPantalla();
        }

        // Áreas y jefes. Sin conectar por ahora: los datos salen de wwwroot/js/Areas/fuenteAreas.js
        [HttpGet]
        public IActionResult Areas()
        {
            return VistaPantalla();
        }

        // Inventario: herramientas y materiales. Sin conectar por ahora: los datos salen de wwwroot/js/Inventario/fuenteInventario.js
        [HttpGet]
        public IActionResult Inventario()
        {
            return VistaPantalla();
        }

        // Compras recibidas en el almacén. Sin conectar por ahora: los datos salen de wwwroot/js/Compras/fuenteCompras.js
        [HttpGet]
        public IActionResult Compras()
        {
            return VistaPantalla();
        }

        // Reportes de órdenes, préstamos y consumo de materiales. Sin conectar por ahora: wwwroot/js/Reportes/fuenteReportes.js
        [HttpGet]
        public IActionResult Reportes()
        {
            return VistaPantalla();
        }

        // Bitácora de auditoría y su purga. Sin conectar por ahora: wwwroot/js/Bitacora/fuenteBitacora.js
        [HttpGet]
        public IActionResult Bitacora()
        {
            return VistaPantalla();
        }

        [HttpGet]
        public IActionResult Ordenes(string? folio)
        {
            ViewData["Folio"] = folio;
            return VistaPantalla();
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

        // Tarjetas de la vista Solicitudes
        [HttpGet]
        public async Task<IActionResult> ObtenerResumenSolicitudes()
        {
            return await ReenviarGetApi("api/Solicitudes/Resumen");
        }

        // Detalle para el modal "Ver solicitud"
        [HttpGet]
        public async Task<IActionResult> ObtenerSolicitud(string folio)
        {
            if (!FolioValido(folio)) return BadRequest(new { mensaje = "Folio no válido." });
            return await ReenviarGetApi($"api/Solicitudes/{Uri.EscapeDataString(folio ?? string.Empty)}");
        }

        // Tabla de la vista Órdenes: paginada, con orden y fecha opcionales (fecha en formato yyyy-MM-dd)
        [HttpGet]
        public async Task<IActionResult> ObtenerOrdenes(int pagina = 1, int tamanoPagina = 10, string? orden = null, DateTime? fecha = null)
        {
            var ruta = $"api/Ordenes?pagina={pagina}&tamanoPagina={tamanoPagina}"
                     + $"&orden={Uri.EscapeDataString(orden ?? string.Empty)}";
            if (fecha is { } dia)
                ruta += $"&fecha={dia:yyyy-MM-dd}";
            return await ReenviarGetApi(ruta);
        }

        // Material utilizado en una orden (lo pide el botón de la columna "Material Utilizado")
        [HttpGet]
        public async Task<IActionResult> ObtenerMaterialesOrden(int numControl)
        {
            return await ReenviarGetApi($"api/Ordenes/{numControl}/Materiales");
        }

        // Listas del modal "Nueva orden"
        [HttpGet]
        public async Task<IActionResult> ObtenerSolicitudesParaOrden()
        {
            return await ReenviarGetApi("api/Ordenes/SolicitudesDisponibles");
        }

        [HttpGet]
        public async Task<IActionResult> ObtenerTiposServicio()
        {
            return await ReenviarGetApi("api/Catalogos/TiposServicio");
        }

        [HttpGet]
        public async Task<IActionResult> ObtenerTecnicos()
        {
            return await ReenviarGetApi("api/Catalogos/Tecnicos");
        }

        // Asignar (o cambiar) el técnico de una orden interna que todavía no empieza el diagnóstico
        [HttpPut]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AsignarTecnico(int numControl, [FromBody] AsignarTecnicoPeticion peticion)
        {
            return await ReenviarApi(_apiService.PutAsync($"api/Ordenes/{numControl}/Tecnico",
                new { tecnicoId = peticion?.TecnicoId ?? 0 }, HttpContext.RequestAborted));
        }

        // Generar la orden de trabajo de una solicitud aceptada: número, fecha, área y estado los pone la API
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CrearOrden([FromBody] NuevaOrdenPeticion peticion)
        {
            return await ReenviarApi(_apiService.PostAsync("api/Ordenes", new
            {
                folioSolicitud = peticion?.FolioSolicitud,
                tipoServicioId = peticion?.TipoServicioId ?? 0,
                trabajoARealizar = peticion?.TrabajoARealizar,
                tipoGestion = peticion?.TipoGestion,
                programa = peticion?.Programa,
                prioridad = peticion?.Prioridad,
                ejecucion = peticion?.Ejecucion,
                tecnicoId = peticion?.TecnicoId,
                proveedorExterno = peticion?.ProveedorExterno,
                contactoProveedor = peticion?.ContactoProveedor
            }, HttpContext.RequestAborted));
        }

        // Aceptar: la solicitud pasa a "Aceptada" (lo decide la API)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AceptarSolicitud(string folio)
        {
            if (!FolioValido(folio)) return BadRequest(new { mensaje = "Folio no válido." });
            return await ReenviarApi(_apiService.PutAsync(
                $"api/Solicitudes/{Uri.EscapeDataString(folio ?? string.Empty)}/Aceptar", null, HttpContext.RequestAborted));
        }

        // Rechazar: la solicitud pasa a "Rechazada" con su motivo (lo decide la API)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> RechazarSolicitud(string folio, [FromBody] RechazoSolicitudPeticion peticion)
        {
            if (!FolioValido(folio)) return BadRequest(new { mensaje = "Folio no válido." });
            return await ReenviarApi(_apiService.PutAsync(
                $"api/Solicitudes/{Uri.EscapeDataString(folio ?? string.Empty)}/Rechazar",
                new { motivo = peticion?.Motivo }, HttpContext.RequestAborted));
        }

        // Listas del modal "Nueva solicitud"
        [HttpGet]
        public async Task<IActionResult> ObtenerAreas()
        {
            return await ReenviarGetApi("api/Catalogos/Areas");
        }

        [HttpGet]
        public async Task<IActionResult> ObtenerEdificios()
        {
            return await ReenviarGetApi("api/Catalogos/Edificios");
        }

        // Lugares activos del edificio elegido en el modal (int: no deja meter otra ruta en la de la API)
        [HttpGet]
        public async Task<IActionResult> ObtenerLugares(int edificioId)
        {
            return await ReenviarGetApi($"api/Catalogos/Edificios/{edificioId}/Lugares");
        }

        // Registrar una solicitud nueva: folio, fecha, estado y solicitante (el usuario del JWT) los pone la API
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CrearSolicitud([FromBody] NuevaSolicitudPeticion peticion)
        {
            return await ReenviarApi(_apiService.PostAsync("api/Solicitudes", new
            {
                areaId = peticion?.AreaId,
                edificioId = peticion?.EdificioId ?? 0,
                lugarId = peticion?.LugarId,
                lugarFalla = peticion?.LugarFalla,
                descripcion = peticion?.Descripcion,
                ejecucion = peticion?.Ejecucion
            }, HttpContext.RequestAborted));
        }

        // Buscador de la barra superior (folio, técnico o recurso)
        [HttpGet]
        public async Task<IActionResult> Buscar(string? termino)
        {
            return await ReenviarGetApi($"api/Busqueda?termino={Uri.EscapeDataString(termino ?? string.Empty)}");
        }

        // El folio va dentro de la ruta de la API: Uri.EscapeDataString deja pasar "." y "..", que HttpClient normalizaría
        private static bool FolioValido(string? folio) =>
            !string.IsNullOrEmpty(folio) && folio.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_');

        // Llama a la API (ApiService agrega el JWT) y devuelve el JSON tal cual a la vista
        private Task<IActionResult> ReenviarGetApi(string ruta)
        {
            return ReenviarApi(_apiService.GetAsync(ruta, HttpContext.RequestAborted));
        }

        // Igual que ReenviarGetApi pero para cualquier método (POST, PUT, DELETE)
        private async Task<IActionResult> ReenviarApi(Task<ApiResultado> llamada)
        {
            var resultado = await llamada;

            if (resultado.SinConexion)
            {
                return StatusCode(StatusCodes.Status503ServiceUnavailable, new { mensaje = "Sin conexión con el servidor, intenta más tarde." });
            }

            if (resultado.NoAutorizado)
            {
                // El JWT expiró (dura menos que la cookie): cerramos sesión para que vuelva a entrar
                await _loginService.CerrarSesionAsync();
                return Unauthorized();
            }

            if (!resultado.Exito)
            {
                // Si la API explicó el error ({ mensaje: "..." }) se pasa tal cual para mostrarlo en la vista
                if (!string.IsNullOrWhiteSpace(resultado.Contenido) && resultado.Contenido.Contains("\"mensaje\""))
                {
                    return new ContentResult { StatusCode = (int)resultado.CodigoEstado!, Content = resultado.Contenido, ContentType = "application/json" };
                }
                return StatusCode((int)resultado.CodigoEstado!, new { mensaje = "La API devolvió un error." });
            }

            // 204 (aceptar/rechazar) no trae cuerpo
            if (string.IsNullOrWhiteSpace(resultado.Contenido))
            {
                return NoContent();
            }

            return Content(resultado.Contenido, "application/json");
        }
    }
}
