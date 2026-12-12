using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using SistemaSolicitudesWeb.Services.Api;
using SistemaSolicitudesWeb.ViewModels.CuentaViewModels;

namespace SistemaSolicitudesWeb.Controllers.Cuenta
{
    // "Olvidé mi contraseña": sin sesión, porque quien la olvidó no puede iniciarla
    [AllowAnonymous]
    public class RecuperacionController : Controller
    {
        private const string MensajeSolicitud = "Si el correo está registrado, te enviamos un enlace para restablecer tu contraseña. Revisa tu bandeja.";

        private readonly IApiService _apiService;

        public RecuperacionController(IApiService apiService)
        {
            _apiService = apiService;
        }

        [HttpGet]
        public IActionResult RecuperarContraseña(bool demasiadosIntentos = false)
        {
            // Llega aquí cuando el límite de peticiones de Program.cs rechazó el envío
            if (demasiadosIntentos)
                ModelState.AddModelError(string.Empty, "Demasiados intentos. Espera un minuto e intenta de nuevo.");
            return View(new RecuperarContrasenaViewModel());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [EnableRateLimiting("login")]
        public async Task<IActionResult> RecuperarContraseña(RecuperarContrasenaViewModel modelo, CancellationToken cancellationToken)
        {
            if (!ModelState.IsValid)
                return View(modelo);

            var resultado = await _apiService.PostAsync("api/Recuperacion/Solicitud", new { correo = modelo.Correo }, cancellationToken);

            if (resultado.SinConexion)
            {
                ModelState.AddModelError(string.Empty, "Sin conexión con el servidor, intenta más tarde.");
                return View(modelo);
            }

            // Siempre el mismo aviso, exista o no el correo. Solo se explican el límite de peticiones (429) y el correo
            // mal escrito (400): no dependen de si la cuenta existe.
            if (resultado.Exito)
            {
                ViewData["Aviso"] = MensajeSolicitud;
                return View(new RecuperarContrasenaViewModel());
            }

            var codigo = (int)resultado.CodigoEstado!;
            ModelState.AddModelError(string.Empty, codigo is StatusCodes.Status429TooManyRequests or StatusCodes.Status400BadRequest
                ? resultado.LeerMensaje() ?? "No se pudo procesar la solicitud. Intenta de nuevo más tarde."
                : "El servidor no pudo procesar la solicitud. Intenta de nuevo más tarde.");
            return View(modelo);
        }

        // El token llega en el fragmento (#token=) del enlace del correo: nunca viaja al servidor. La página no se guarda en
        // caché ni manda Referer, para que el token no se filtre.
        [HttpGet]
        public IActionResult Restablecer()
        {
            Response.Headers.CacheControl = "no-store";
            Response.Headers["Referrer-Policy"] = "no-referrer";
            return View();
        }

        // Lo llama restablecer.js con fetch: el token va en el cuerpo, no en la URL
        [HttpPost]
        [ValidateAntiForgeryToken]
        [EnableRateLimiting("login")]
        public async Task<IActionResult> RestablecerContrasena([FromBody] RestablecerContrasenaPeticion? peticion, CancellationToken cancellationToken)
        {
            if (peticion is null || !ModelState.IsValid)
                return BadRequest(new { mensaje = "Revisa los datos: la contraseña debe tener de 8 a 256 caracteres." });

            var resultado = await _apiService.PostAsync("api/Recuperacion/Contrasena",
                new { token = peticion.Token, contrasenaNueva = peticion.ContrasenaNueva }, cancellationToken);

            if (resultado.SinConexion)
                return StatusCode(StatusCodes.Status503ServiceUnavailable, new { mensaje = "Sin conexión con el servidor, intenta más tarde." });

            if (resultado.Exito)
                return NoContent();

            return StatusCode((int)resultado.CodigoEstado!,
                new { mensaje = resultado.LeerMensaje() ?? "No se pudo restablecer la contraseña." });
        }
    }
}
