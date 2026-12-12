using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SistemaSolicitudesApplication.Inventario;
using SistemaSolicitudesCore.Entidades.Usuarios;

namespace SolicitudesApiWeb.Controllers
{
    // Compras recibidas en el almacén: las registra y consulta el jefe de Mantenimiento (o el administrador).
    // Registrar sube la existencia de cada material o las piezas de cada herramienta; una compra no se edita ni se borra
    [Route("api/[controller]")]
    [ApiController]
    [Authorize(Roles = Rol.RegistranCompras)]
    public class ComprasController : ControllerBase
    {
        private readonly ICompraService _compras;

        public ComprasController(ICompraService compras)
        {
            _compras = compras;
        }

        // POST api/Compras   { fechaRecepcion, proveedor, numeroFactura, numeroOrdenCompra, numControl, observaciones,
        //                      partidas: [{ materialId | codHerramientas, cantidad, costoUnitario }] }
        [HttpPost]
        [Authorize(Roles = Rol.RegistranCompras)]
        public async Task<IActionResult> Registrar([FromBody] RegistrarCompraDto datos)
        {
            return (await _compras.RegistrarAsync(datos)).ComoRespuesta();
        }

        // GET api/Compras?desde=2026-12-01&hasta=2026-12-08&texto=lopez&pagina=1&tamanoPagina=10
        [HttpGet]
        [Authorize(Roles = Rol.RegistranCompras)]
        public async Task<IActionResult> Listar([FromQuery] FiltroCompras filtro)
        {
            return (await _compras.ListarAsync(filtro)).ComoRespuesta();
        }

        [HttpGet("{id:int}")]
        [Authorize(Roles = Rol.RegistranCompras)]
        public async Task<IActionResult> Obtener(int id)
        {
            return (await _compras.ObtenerAsync(id)).ComoRespuesta();
        }
    }
}
