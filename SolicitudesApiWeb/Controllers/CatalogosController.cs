using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SistemaSolicitudesCore.Entidades.Usuarios;
using SistemaSolicitudesApplication.Catalogos;

namespace SolicitudesApiWeb.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    // Clase y acción se suman (hay que cumplir ambas): el grupo de la clase es el más amplio y cada acción lo reduce.
    // La clase deja el grupo más amplio: quienes crean solicitudes, que ya son todos los roles (edificios y lugares).
    // Cada acción lo reduce; las que no declaran rol quedarían abiertas a cualquiera con sesión, así que todas lo declaran
    // (PermisosDeControladoresTests lo fija). Edificios y lugares los leen todos: los necesitan para su "Nueva solicitud"
    [Authorize(Roles = Rol.CreanSolicitudes)]
    public class CatalogosController : ControllerBase
    {
        private readonly ICatalogoService _catalogoService;

        public CatalogosController(ICatalogoService catalogoService)
        {
            _catalogoService = catalogoService;
        }

        // GET api/Catalogos/Areas
        [HttpGet("Areas")]
        [Authorize(Roles = Rol.SuperAdmin)]
        public async Task<ActionResult<List<OpcionDto>>> Areas()
        {
            return Ok(await _catalogoService.ListarAreasAsync());
        }

        // GET api/Catalogos/Edificios
        [HttpGet("Edificios")]
        [Authorize(Roles = Rol.CreanSolicitudes)]
        public async Task<ActionResult<List<OpcionDto>>> Edificios()
        {
            return Ok(await _catalogoService.ListarEdificiosAsync());
        }

        // GET api/Catalogos/Edificios/3/Lugares: los lugares activos del edificio (mismos roles que Edificios)
        [HttpGet("Edificios/{id:int}/Lugares")]
        [Authorize(Roles = Rol.CreanSolicitudes)]
        public async Task<ActionResult<List<OpcionDto>>> Lugares(int id)
        {
            return Ok(await _catalogoService.ListarLugaresAsync(id));
        }

        // GET api/Catalogos/TiposServicio
        [HttpGet("TiposServicio")]
        [Authorize(Roles = Rol.SuperAdmin)]
        public async Task<ActionResult<List<OpcionDto>>> TiposServicio()
        {
            return Ok(await _catalogoService.ListarTiposServicioAsync());
        }

        // GET api/Catalogos/Categorias
        [HttpGet("Categorias")]
        [Authorize(Roles = Rol.SuperAdmin)]
        public async Task<ActionResult<List<OpcionDto>>> Categorias()
        {
            return Ok(await _catalogoService.ListarCategoriasAsync());
        }

        // GET api/Catalogos/Tecnicos
        [HttpGet("Tecnicos")]
        [Authorize(Roles = Rol.AsignanTecnico)]
        public async Task<ActionResult<List<OpcionDto>>> Tecnicos()
        {
            return Ok(await _catalogoService.ListarTecnicosAsync());
        }
    }
}
