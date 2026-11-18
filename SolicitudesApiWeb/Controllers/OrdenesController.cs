using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SistemaSolicitudesApplication.Ordenes;
using SistemaSolicitudesCore.Entidades.Usuarios;

namespace SolicitudesApiWeb.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [Authorize(Roles = Rol.SuperAdmin)]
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

        // GET api/Ordenes/SolicitudesDisponibles   (aceptadas y sin orden de trabajo)
        [HttpGet("SolicitudesDisponibles")]
        public async Task<ActionResult<List<SolicitudParaOrdenDto>>> SolicitudesDisponibles()
        {
            return Ok(await _ordenService.ListarSolicitudesSinOrdenAsync());
        }

        // POST api/Ordenes   { folioSolicitud, tipoServicioId, trabajoARealizar, tipoGestion, programa,
        //                      prioridad, ejecucion, tecnicoId, proveedorExterno }
        [HttpPost]
        public async Task<IActionResult> Crear([FromBody] CrearOrdenDto datos)
        {
            return (await _ordenService.CrearAsync(datos)).ComoRespuesta();
        }
    }
}
