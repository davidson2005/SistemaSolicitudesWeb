using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SistemaSolicitudesApplication.Ordenes;
using SistemaSolicitudesCore.Entidades.Usuarios;

namespace SolicitudesApiWeb.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [Authorize(Roles = Rol.Administrador)]
    public class OrdenesController : ControllerBase
    {
        private readonly IOrdenService _ordenService;

        public OrdenesController(IOrdenService ordenService)
        {
            _ordenService = ordenService;
        }

        // GET api/Ordenes?pagina=1&tamanoPagina=10&orden=antiguas&fecha=2026-11-12
        [HttpGet]
        public async Task<IActionResult> Listar([FromQuery] FiltroOrdenes filtro)
        {
            return (await _ordenService.ListarAsync(filtro)).ComoRespuesta();
        }

        // GET api/Ordenes/12/Materiales
        [HttpGet("{numControl:int}/Materiales")]
        public async Task<IActionResult> Materiales(int numControl)
        {
            return (await _ordenService.ObtenerMaterialesAsync(numControl)).ComoRespuesta();
        }
    }
}
