using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SistemaSolicitudesApplication.Ordenes;
using SistemaSolicitudesCore.Entidades.Usuarios;

namespace SolicitudesApiWeb.Controllers
{
    // Controlador aparte de OrdenesController: el [Authorize] de clase de ese controlador no deja pasar al solicitante.
    // Quién puede dar la conformidad de cada orden lo decide ConformidadService
    [Route("api/Ordenes/{numControl:int}/Conformidad")]
    [ApiController]
    [Authorize(Roles = Rol.FirmanConformidad)]
    public class ConformidadController : ControllerBase
    {
        private readonly IConformidadService _conformidadService;

        public ConformidadController(IConformidadService conformidadService)
        {
            _conformidadService = conformidadService;
        }

        // PUT api/Ordenes/12/Conformidad   { contrasena }   (cierra la orden; el solicitante o el jefe de su área)
        [HttpPut]
        public async Task<IActionResult> Firmar(int numControl, [FromBody] FirmarConformidadDto datos)
        {
            return (await _conformidadService.FirmarAsync(numControl, datos?.Contrasena)).ComoRespuesta();
        }

        // PUT api/Ordenes/12/Conformidad/Rechazo   { motivo }   (la orden vuelve a EnProceso)
        [HttpPut("Rechazo")]
        public async Task<IActionResult> Rechazar(int numControl, [FromBody] MotivoDto datos)
        {
            return (await _conformidadService.RechazarAsync(numControl, datos?.Motivo)).ComoRespuesta();
        }
    }
}
