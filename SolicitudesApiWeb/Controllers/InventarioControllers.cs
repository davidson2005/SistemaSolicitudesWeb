using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SistemaSolicitudesApplication.Inventario;
using SistemaSolicitudesCore.Entidades.Usuarios;

namespace SolicitudesApiWeb.Controllers
{
    // Ver: administrador, Encargado y técnico. Cambiar: solo el administrador (el servicio vuelve a revisar el rol y la cuenta)
    [Route("api/[controller]")]
    [ApiController]
    [Authorize(Roles = Rol.VenInventario)]
    public class HerramientasController : ControllerBase
    {
        private readonly IHerramientaService _herramientas;

        public HerramientasController(IHerramientaService herramientas)
        {
            _herramientas = herramientas;
        }

        // GET api/Herramientas?texto=taladro&areaId=2&estadoId=1
        [HttpGet]
        public async Task<IActionResult> Listar([FromQuery] string? texto, [FromQuery] int? areaId, [FromQuery] int? estadoId)
        {
            return (await _herramientas.ListarAsync(texto, areaId, estadoId)).ComoRespuesta();
        }

        [HttpGet("{id:int}")]
        public async Task<IActionResult> Obtener(int id)
        {
            return (await _herramientas.ObtenerAsync(id)).ComoRespuesta();
        }

        [HttpPost]
        [Authorize(Roles = Rol.AdministranInventario)]
        public async Task<IActionResult> Crear([FromBody] CrearHerramientaDto datos)
        {
            return (await _herramientas.CrearAsync(datos)).ComoRespuesta();
        }

        [HttpPut("{id:int}")]
        [Authorize(Roles = Rol.AdministranInventario)]
        public async Task<IActionResult> Actualizar(int id, [FromBody] ActualizarHerramientaDto datos)
        {
            return (await _herramientas.ActualizarAsync(id, datos)).ComoRespuesta();
        }

        // PUT api/Herramientas/3/Piezas   { tipo: "Entrada" o "Salida", cantidad, motivo }
        [HttpPut("{id:int}/Piezas")]
        [Authorize(Roles = Rol.AdministranInventario)]
        public async Task<IActionResult> AjustarPiezas(int id, [FromBody] AjustarPiezasDto datos)
        {
            return (await _herramientas.AjustarPiezasAsync(id, datos)).ComoRespuesta();
        }
    }

    [Route("api/[controller]")]
    [ApiController]
    [Authorize(Roles = Rol.VenInventario)]
    public class MaterialesController : ControllerBase
    {
        private readonly IMaterialService _materiales;

        public MaterialesController(IMaterialService materiales)
        {
            _materiales = materiales;
        }

        // GET api/Materiales?texto=cable&estado=PorAgotarse
        [HttpGet]
        public async Task<IActionResult> Listar([FromQuery] string? texto, [FromQuery] string? estado)
        {
            return (await _materiales.ListarAsync(texto, estado)).ComoRespuesta();
        }

        [HttpGet("{id:int}")]
        public async Task<IActionResult> Obtener(int id)
        {
            return (await _materiales.ObtenerAsync(id)).ComoRespuesta();
        }

        [HttpPost]
        [Authorize(Roles = Rol.AdministranInventario)]
        public async Task<IActionResult> Crear([FromBody] CrearMaterialDto datos)
        {
            return (await _materiales.CrearAsync(datos)).ComoRespuesta();
        }

        [HttpPut("{id:int}")]
        [Authorize(Roles = Rol.AdministranInventario)]
        public async Task<IActionResult> Actualizar(int id, [FromBody] ActualizarMaterialDto datos)
        {
            return (await _materiales.ActualizarAsync(id, datos)).ComoRespuesta();
        }

        // POST api/Materiales/3/Entradas   { cantidad, observaciones }
        [HttpPost("{id:int}/Entradas")]
        [Authorize(Roles = Rol.AdministranInventario)]
        public async Task<IActionResult> RegistrarEntrada(int id, [FromBody] EntradaMaterialDto datos)
        {
            return (await _materiales.RegistrarEntradaAsync(id, datos)).ComoRespuesta();
        }
    }

    // Préstamos de herramientas. El técnico pide y ve lo suyo; el Encargado entrega, recibe y cobra
    [Route("api/[controller]")]
    [ApiController]
    [Authorize(Roles = Rol.VenInventario)]
    public class PrestamosController : ControllerBase
    {
        private readonly IPrestamoService _prestamos;

        public PrestamosController(IPrestamoService prestamos)
        {
            _prestamos = prestamos;
        }

        // GET api/Prestamos?estado=Prestada&tecnicoId=3&numControl=12&pagina=1
        [HttpGet]
        public async Task<IActionResult> Listar([FromQuery] FiltroPrestamos filtro)
        {
            return (await _prestamos.ListarAsync(filtro)).ComoRespuesta();
        }

        // POST api/Prestamos   { numControl, codHerramientas, cantidad }
        [HttpPost]
        [Authorize(Roles = Rol.PidenHerramientas)]
        public async Task<IActionResult> Pedir([FromBody] PedirHerramientaDto datos)
        {
            return (await _prestamos.PedirAsync(datos)).ComoRespuesta();
        }

        [HttpPut("{id:int}/Entrega")]
        [Authorize(Roles = Rol.GestionanPrestamos)]
        public async Task<IActionResult> Entregar(int id)
        {
            return (await _prestamos.EntregarAsync(id)).ComoRespuesta();
        }

        // PUT api/Prestamos/5/Rechazo   { observaciones }  (el motivo)
        [HttpPut("{id:int}/Rechazo")]
        [Authorize(Roles = Rol.GestionanPrestamos)]
        public async Task<IActionResult> Rechazar(int id, [FromBody] ObservacionPrestamoDto datos)
        {
            return (await _prestamos.RechazarAsync(id, datos.Observaciones)).ComoRespuesta();
        }

        // PUT api/Prestamos/5/Devolucion   { observaciones, condicionId }
        [HttpPut("{id:int}/Devolucion")]
        [Authorize(Roles = Rol.GestionanPrestamos)]
        public async Task<IActionResult> Devolver(int id, [FromBody] DevolverPrestamoDto datos)
        {
            return (await _prestamos.DevolverAsync(id, datos)).ComoRespuesta();
        }

        // PUT api/Prestamos/5/Perdida   { observaciones }
        [HttpPut("{id:int}/Perdida")]
        [Authorize(Roles = Rol.GestionanPrestamos)]
        public async Task<IActionResult> ReportarPerdida(int id, [FromBody] ObservacionPrestamoDto datos)
        {
            return (await _prestamos.ReportarPerdidaAsync(id, datos.Observaciones)).ComoRespuesta();
        }

        // PUT api/Prestamos/5/Cobro   { observaciones }
        [HttpPut("{id:int}/Cobro")]
        [Authorize(Roles = Rol.GestionanPrestamos)]
        public async Task<IActionResult> Cobrar(int id, [FromBody] ObservacionPrestamoDto datos)
        {
            return (await _prestamos.CobrarAsync(id, datos.Observaciones)).ComoRespuesta();
        }
    }
}
