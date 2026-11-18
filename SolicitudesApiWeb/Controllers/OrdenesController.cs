using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SistemaSolicitudesApplication.Ordenes;
using SistemaSolicitudesCore.Entidades.Usuarios;

namespace SolicitudesApiWeb.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    // Los [Authorize] de clase y de acción se suman: la clase deja el grupo más amplio y cada acción lo reduce.
    // Qué órdenes ve cada rol lo decide OrdenService
    [Authorize(Roles = Rol.VenOrdenes)]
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
        [Authorize(Roles = Rol.ResuelvenSolicitudes)]
        public async Task<ActionResult<List<SolicitudParaOrdenDto>>> SolicitudesDisponibles()
        {
            return Ok(await _ordenService.ListarSolicitudesSinOrdenAsync());
        }

        // POST api/Ordenes   { folioSolicitud, tipoServicioId, trabajoARealizar, tipoGestion, programa,
        //                      prioridad, ejecucion, tecnicoId, proveedorExterno }
        [HttpPost]
        [Authorize(Roles = Rol.ResuelvenSolicitudes)]
        public async Task<IActionResult> Crear([FromBody] CrearOrdenDto datos)
        {
            return (await _ordenService.CrearAsync(datos)).ComoRespuesta();
        }

        // PUT api/Ordenes/12/Tecnico   { tecnicoId }   (jefe de oficina; el jefe ejecutor como respaldo)
        [HttpPut("{numControl:int}/Tecnico")]
        [Authorize(Roles = Rol.AsignanTecnico)]
        public async Task<IActionResult> AsignarTecnico(int numControl, [FromBody] AsignarTecnicoDto datos)
        {
            return (await _ordenService.AsignarTecnicoAsync(numControl, datos.TecnicoId)).ComoRespuesta();
        }
    }
}
