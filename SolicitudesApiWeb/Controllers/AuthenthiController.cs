using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using SistemaSolicitudesApplication.Auth;

namespace SolicitudesApiWeb.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class AuthenthiController : ControllerBase
    {
        private readonly IAuthService _authService;

        public AuthenthiController(IAuthService authService)
        {
            _authService = authService;
        }

        // "login" limita cuántas peticiones por minuto acepta cada IP (ver Program.cs)
        [HttpPost("Login")]
        [EnableRateLimiting("login")]
        public async Task<IActionResult> Login([FromBody] LoginRequest request)
        {
            // 200 con el token, 401 credenciales incorrectas, 429 bloqueado por intentos fallidos
            var resultado = await _authService.LoginAsync(request);
            return resultado.ComoRespuesta();
        }
    }
}
