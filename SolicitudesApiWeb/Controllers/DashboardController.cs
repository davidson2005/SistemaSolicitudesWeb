using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SistemaSolicitudesApplication.Dashboard;
using SistemaSolicitudesApplication.Solicitudes;

namespace SolicitudesApiWeb.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    // Debe coincidir con Rol.RolNombre en la base (es el claim de rol del JWT)
    [Authorize(Roles = "Administrador")]
    public class DashboardController : ControllerBase
    {
        private readonly IDashboardService _dashboardService;
        private readonly ISolicitudService _solicitudService;

        public DashboardController(IDashboardService dashboardService, ISolicitudService solicitudService)
        {
            _dashboardService = dashboardService;
            _solicitudService = solicitudService;
        }

        // GET api/Dashboard/Resumen
        [HttpGet("Resumen")]
        public async Task<ActionResult<DashboardResumenDto>> Resumen()
        {
            return Ok(await _dashboardService.ObtenerResumenAsync());
        }

        // GET api/Dashboard/SolicitudesRecientes?pagina=1&tamanoPagina=5
        // Es la misma consulta que api/Solicitudes, sin filtros y de la más reciente a la más antigua
        [HttpGet("SolicitudesRecientes")]
        public async Task<IActionResult> SolicitudesRecientes(int pagina = 1, int tamanoPagina = 5)
        {
            var resultado = await _solicitudService.ListarAsync(new FiltroSolicitudes { Pagina = pagina, TamanoPagina = tamanoPagina });
            return resultado.ComoRespuesta();
        }
    }
}
