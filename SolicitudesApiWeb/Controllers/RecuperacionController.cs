using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using SistemaSolicitudesApplication.Auth;

namespace SolicitudesApiWeb.Controllers
{
    // "Olvidé mi contraseña" (RF-025): sin sesión, porque quien la olvidó no puede iniciarla. Tienen su propio límite por IP
    [Route("api/[controller]")]
    [ApiController]
    [AllowAnonymous]
    [EnableRateLimiting("recuperacion")]
    public class RecuperacionController : ControllerBase
    {
        private readonly IRecuperacionService _recuperacion;

        public RecuperacionController(IRecuperacionService recuperacion)
        {
            _recuperacion = recuperacion;
        }

        // POST api/Recuperacion/Solicitud   { correo }   (204 siempre, exista o no el correo)
        [HttpPost("Solicitud")]
        public async Task<IActionResult> Solicitar([FromBody] SolicitarRecuperacionDto datos)
        {
            return (await _recuperacion.SolicitarAsync(datos?.Correo)).ComoRespuesta();
        }

        // POST api/Recuperacion/Contrasena   { token, contrasenaNueva }
        [HttpPost("Contrasena")]
        public async Task<IActionResult> Restablecer([FromBody] RestablecerConTokenDto datos)
        {
            return (await _recuperacion.RestablecerAsync(datos?.Token, datos?.ContrasenaNueva)).ComoRespuesta();
        }
    }
}
