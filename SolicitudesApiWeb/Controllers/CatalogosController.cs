using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SistemaSolicitudesCore.Entidades.Usuarios;
using SistemaSolicitudesApplication.Catalogos;

namespace SolicitudesApiWeb.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    // Clase y acción se suman (hay que cumplir ambas): el grupo de la clase es el más amplio y cada acción lo reduce.
    // La lista de técnicos la necesitan también los jefes que asignan; el resto sigue siendo solo de SUPER_ADMIN
    [Authorize(Roles = Rol.AsignanTecnico)]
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
        [Authorize(Roles = Rol.SuperAdmin)]
        public async Task<ActionResult<List<OpcionDto>>> Edificios()
        {
            return Ok(await _catalogoService.ListarEdificiosAsync());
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
        public async Task<ActionResult<List<OpcionDto>>> Tecnicos()
        {
            return Ok(await _catalogoService.ListarTecnicosAsync());
        }
    }
}
