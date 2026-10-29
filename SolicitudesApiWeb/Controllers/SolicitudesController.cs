using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;
using SistemaSolicitudesApplication.Solicitudes;

namespace SolicitudesApiWeb.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    // Debe coincidir con Rol.RolNombre en la base (es el claim de rol del JWT)
    [Authorize(Roles = "Administrador")]
    public class SolicitudesController : ControllerBase
    {
        private readonly ISolicitudService _solicitudService;

        public SolicitudesController(ISolicitudService solicitudService)
        {
            _solicitudService = solicitudService;
        }

        // GET api/Solicitudes?pagina=1&tamanoPagina=10&estado=Pendiente&folio=SOL-01&orden=antiguas
        [HttpGet]
        public async Task<IActionResult> Listar([FromQuery] FiltroSolicitudes filtro)
        {
            return (await _solicitudService.ListarAsync(filtro)).ComoRespuesta();
        }

        // GET api/Solicitudes/Resumen   (la ruta fija gana sobre {folio})
        [HttpGet("Resumen")]
        public async Task<ActionResult<SolicitudesResumenDto>> Resumen()
        {
            return Ok(await _solicitudService.ObtenerResumenAsync());
        }

        // GET api/Solicitudes/SOL-001
        [HttpGet("{folio}")]
        public async Task<IActionResult> Detalle(string folio)
        {
            return (await _solicitudService.ObtenerDetalleAsync(folio)).ComoRespuesta();
        }

        // POST api/Solicitudes   { areaId, descripcion, ejecucion }  (el solicitante es el usuario del token)
        [HttpPost]
        public async Task<IActionResult> Crear([FromBody] CrearSolicitudDto datos)
        {
            var correo = User.FindFirstValue(ClaimTypes.Email);
            if (string.IsNullOrEmpty(correo))
                return Unauthorized(new { mensaje = "El token no trae el correo del usuario." });

            return (await _solicitudService.CrearAsync(datos, correo)).ComoRespuesta();
        }

        // PUT api/Solicitudes/SOL-001/Aceptar
        [HttpPut("{folio}/Aceptar")]
        public async Task<IActionResult> Aceptar(string folio)
        {
            return (await _solicitudService.AceptarAsync(folio)).ComoRespuesta();
        }

        // PUT api/Solicitudes/SOL-001/Rechazar   { "motivo": "..." }
        [HttpPut("{folio}/Rechazar")]
        public async Task<IActionResult> Rechazar(string folio, [FromBody] RechazarSolicitudDto datos)
        {
            return (await _solicitudService.RechazarAsync(folio, datos.Motivo)).ComoRespuesta();
        }
    }
}
