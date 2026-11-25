using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SistemaSolicitudesApplication.Auditoria;
using SistemaSolicitudesCore.Entidades.Usuarios;
using SolicitudesApiWeb.Models;

namespace SolicitudesApiWeb.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [Authorize(Roles = Rol.SuperAdmin)]
    public class BitacoraController : ControllerBase
    {
        private readonly IBitacoraService _bitacoraService;

        public BitacoraController(IBitacoraService bitacoraService)
        {
            _bitacoraService = bitacoraService;
        }

        // POST api/Bitacora/Purga   { motivo }   (solo SUPER_ADMIN; borra únicamente lo de más de 2 años y deja constancia permanente)
        [HttpPost("Purga")]
        public async Task<IActionResult> Purgar([FromBody] PurgarBitacoraDto datos)
        {
            return (await _bitacoraService.PurgarAsync(datos?.Motivo)).ComoRespuesta();
        }
    }
}
