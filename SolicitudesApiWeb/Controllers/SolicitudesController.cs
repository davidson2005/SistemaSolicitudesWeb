using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SistemaSolicitudesCore.Entidades.Usuarios;
using System.Security.Claims;
using SistemaSolicitudesApplication.Solicitudes;

namespace SolicitudesApiWeb.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    // Los [Authorize] de clase y de acción se suman (hay que cumplir ambos): la clase deja el grupo más amplio y cada acción
    // lo reduce. Ese grupo ya es de todos los roles (todos piden servicios): una acción nueva sin atributo queda abierta a
    // cualquiera con sesión, así que cada una declara el suyo. Qué solicitudes ve cada uno lo decide SolicitudService
    [Authorize(Roles = Rol.VenSolicitudes)]
    public class SolicitudesController : ControllerBase
    {
        private readonly ISolicitudService _solicitudService;

        public SolicitudesController(ISolicitudService solicitudService)
        {
            _solicitudService = solicitudService;
        }

        // GET api/Solicitudes?pagina=1&tamanoPagina=10&estado=Pendiente&folio=SOL-01&orden=antiguas
        [HttpGet]
        [Authorize(Roles = Rol.VenSolicitudes)]
        public async Task<IActionResult> Listar([FromQuery] FiltroSolicitudes filtro)
        {
            return (await _solicitudService.ListarAsync(filtro)).ComoRespuesta();
        }

        // GET api/Solicitudes/Resumen   (la ruta fija gana sobre {folio})
        [HttpGet("Resumen")]
        [Authorize(Roles = Rol.VenSolicitudes)]
        public async Task<ActionResult<SolicitudesResumenDto>> Resumen()
        {
            return Ok(await _solicitudService.ObtenerResumenAsync());
        }

        // GET api/Solicitudes/SOL-001
        [HttpGet("{folio}")]
        [Authorize(Roles = Rol.VenSolicitudes)]
        public async Task<IActionResult> Detalle(string folio)
        {
            return (await _solicitudService.ObtenerDetalleAsync(folio)).ComoRespuesta();
        }

        // POST api/Solicitudes   { areaId, descripcion, ejecucion }  (el solicitante es el usuario del token)
        [HttpPost]
        [Authorize(Roles = Rol.CreanSolicitudes)]
        public async Task<IActionResult> Crear([FromBody] CrearSolicitudDto datos)
        {
            var correo = User.FindFirstValue(ClaimTypes.Email);
            if (string.IsNullOrEmpty(correo))
                return Unauthorized(new { mensaje = "El token no trae el correo del usuario." });

            return (await _solicitudService.CrearAsync(datos, correo)).ComoRespuesta();
        }

        // PUT api/Solicitudes/SOL-001/Aprobar   (el jefe del área del solicitante; pasa al departamento ejecutor)
        [HttpPut("{folio}/Aprobar")]
        [Authorize(Roles = Rol.ApruebanSolicitudes)]
        public async Task<IActionResult> Aprobar(string folio)
        {
            return (await _solicitudService.AprobarAsync(folio)).ComoRespuesta();
        }

        // PUT api/Solicitudes/SOL-001/Cancelar   (el solicitante, mientras nadie la haya aceptado)
        [HttpPut("{folio}/Cancelar")]
        [Authorize(Roles = Rol.CreanSolicitudes)]
        public async Task<IActionResult> Cancelar(string folio)
        {
            return (await _solicitudService.CancelarAsync(folio)).ComoRespuesta();
        }

        // PUT api/Solicitudes/SOL-001/Aceptar
        [HttpPut("{folio}/Aceptar")]
        [Authorize(Roles = Rol.ResuelvenSolicitudes)]
        public async Task<IActionResult> Aceptar(string folio)
        {
            return (await _solicitudService.AceptarAsync(folio)).ComoRespuesta();
        }

        // PUT api/Solicitudes/SOL-001/Rechazar   { "motivo": "..." }
        [HttpPut("{folio}/Rechazar")]
        [Authorize(Roles = Rol.RechazanSolicitudes)]
        public async Task<IActionResult> Rechazar(string folio, [FromBody] RechazarSolicitudDto datos)
        {
            return (await _solicitudService.RechazarAsync(folio, datos.Motivo)).ComoRespuesta();
        }
    }
}
