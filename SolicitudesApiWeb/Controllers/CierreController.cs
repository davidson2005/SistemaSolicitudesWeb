using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SistemaSolicitudesApplication.Ordenes;
using SistemaSolicitudesCore.Entidades.Usuarios;

namespace SolicitudesApiWeb.Controllers
{
    // Cierre de la orden: la revisa el jefe ejecutor (el Encargado) después de que el técnico la finalizó
    [Route("api/Ordenes/{numControl:int}/Cierre")]
    [ApiController]
    [Authorize(Roles = Rol.CierranOrden)]
    public class CierreController : ControllerBase
    {
        private readonly ICierreService _cierreService;

        public CierreController(ICierreService cierreService)
        {
            _cierreService = cierreService;
        }

        // PUT api/Ordenes/12/Cierre   { contrasena }   (cierra la orden; pide la contraseña otra vez)
        [HttpPut]
        public async Task<IActionResult> Cerrar(int numControl, [FromBody] CerrarOrdenDto datos)
        {
            return (await _cierreService.CerrarAsync(numControl, datos?.Contrasena)).ComoRespuesta();
        }

        // PUT api/Ordenes/12/Cierre/Rechazo   { motivo }   (la orden vuelve a EnProceso)
        [HttpPut("Rechazo")]
        public async Task<IActionResult> Rechazar(int numControl, [FromBody] MotivoDto datos)
        {
            return (await _cierreService.RechazarAsync(numControl, datos?.Motivo)).ComoRespuesta();
        }
    }
}
