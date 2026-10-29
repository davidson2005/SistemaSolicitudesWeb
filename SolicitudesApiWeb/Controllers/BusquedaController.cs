using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SistemaSolicitudesApplication.Busqueda;

namespace SolicitudesApiWeb.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    // Debe coincidir con Rol.RolNombre en la base (es el claim de rol del JWT)
    [Authorize(Roles = "Administrador")]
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
