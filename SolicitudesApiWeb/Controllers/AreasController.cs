using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SistemaSolicitudesApplication.Areas;
using SistemaSolicitudesCore.Entidades.Usuarios;

namespace SolicitudesApiWeb.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [Authorize(Roles = Rol.SuperAdmin)]
    public class AreasController : ControllerBase
    {
        private readonly IAreaService _areaService;

        public AreasController(IAreaService areaService)
        {
            _areaService = areaService;
        }

        // GET api/Areas   (lista plana; el árbol se arma con areaPadreId)
        [HttpGet]
        public async Task<ActionResult<List<AreaDto>>> Listar()
        {
            return Ok(await _areaService.ListarAsync());
        }

        // POST api/Areas   { nombre, edificioId, areaPadreId }
        [HttpPost]
        public async Task<IActionResult> Crear([FromBody] GuardarAreaDto datos)
        {
            return (await _areaService.CrearAsync(datos)).ComoRespuesta();
        }

        // PUT api/Areas/3   { nombre, edificioId, areaPadreId }
        [HttpPut("{id:int}")]
        public async Task<IActionResult> Actualizar(int id, [FromBody] GuardarAreaDto datos)
        {
            return (await _areaService.ActualizarAsync(id, datos)).ComoRespuesta();
        }

        // PUT api/Areas/3/Jefe   { jefeId }   (jefeId null quita al jefe)
        [HttpPut("{id:int}/Jefe")]
        public async Task<IActionResult> AsignarJefe(int id, [FromBody] AsignarJefeDto datos)
        {
            return (await _areaService.AsignarJefeAsync(id, datos.JefeId)).ComoRespuesta();
        }
    }
}
