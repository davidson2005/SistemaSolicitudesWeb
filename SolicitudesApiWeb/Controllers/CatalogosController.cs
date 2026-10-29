using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SistemaSolicitudesCore.Entidades.Usuarios;
using SistemaSolicitudesApplication.Catalogos;

namespace SolicitudesApiWeb.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [Authorize(Roles = Rol.Administrador)]
    public class CatalogosController : ControllerBase
    {
        private readonly ICatalogoService _catalogoService;

        public CatalogosController(ICatalogoService catalogoService)
        {
            _catalogoService = catalogoService;
        }

        // GET api/Catalogos/Areas
        [HttpGet("Areas")]
        public async Task<ActionResult<List<OpcionDto>>> Areas()
        {
            return Ok(await _catalogoService.ListarAreasAsync());
        }
    }
}
