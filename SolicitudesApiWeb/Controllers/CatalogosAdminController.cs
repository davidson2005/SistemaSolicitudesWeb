using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SistemaSolicitudesApplication.Catalogos;
using SistemaSolicitudesCore.Entidades.Usuarios;

namespace SolicitudesApiWeb.Controllers
{
    // Administración de los catálogos (RF-004). {catalogo}: edificios, lugares, tipos-servicio, categorias, condiciones o estados
    [Route("api/CatalogosAdmin/{catalogo}")]
    [ApiController]
    [Authorize(Roles = Rol.SuperAdmin)]
    public class CatalogosAdminController : ControllerBase
    {
        private readonly ICatalogoAdminService _catalogos;

        public CatalogosAdminController(ICatalogoAdminService catalogos)
        {
            _catalogos = catalogos;
        }

        [HttpGet]
        public async Task<IActionResult> Listar(string catalogo)
        {
            return (await _catalogos.ListarAsync(catalogo)).ComoRespuesta();
        }

        // POST api/CatalogosAdmin/edificios   { nombre, ubicacion, descripcion }; lugares   { nombre, edificioId, activo }; los demás   { nombre, activo }
        [HttpPost]
        public async Task<IActionResult> Crear(string catalogo, [FromBody] GuardarCatalogoDto datos)
        {
            return (await _catalogos.CrearAsync(catalogo, datos)).ComoRespuesta();
        }

        [HttpPut("{id:int}")]
        public async Task<IActionResult> Actualizar(string catalogo, int id, [FromBody] GuardarCatalogoDto datos)
        {
            return (await _catalogos.ActualizarAsync(catalogo, id, datos)).ComoRespuesta();
        }

        // Solo si nada lo usa; los tipos de servicio y las categorías en uso se desactivan con PUT
        [HttpDelete("{id:int}")]
        public async Task<IActionResult> Eliminar(string catalogo, int id)
        {
            return (await _catalogos.EliminarAsync(catalogo, id)).ComoRespuesta();
        }
    }
}
