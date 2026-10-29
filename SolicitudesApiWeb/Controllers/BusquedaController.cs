using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SistemaSolicitudesCore.Entidades.Usuarios;
using SistemaSolicitudesApplication.Busqueda;

namespace SolicitudesApiWeb.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [Authorize(Roles = Rol.Administrador)]
    public class BusquedaController : ControllerBase
    {
        private readonly IBusquedaService _busquedaService;

        public BusquedaController(IBusquedaService busquedaService)
        {
            _busquedaService = busquedaService;
        }

        // GET api/Busqueda?termino=SOL-0
        [HttpGet]
        public async Task<ActionResult<List<ResultadoBusquedaDto>>> Buscar(string? termino)
        {
            return Ok(await _busquedaService.BuscarAsync(termino));
        }
    }
}
