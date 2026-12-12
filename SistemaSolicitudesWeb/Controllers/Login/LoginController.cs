using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using SistemaSolicitudesWeb.Constantes;
using SistemaSolicitudesWeb.Services.Login;
using SistemaSolicitudesWeb.ViewModels.LoginViewModels;
namespace SistemaSolicitudesWeb.Controllers.Login
{
    public class LoginController : Controller
    {
        private readonly ILoginService _loginService;

        public LoginController(ILoginService loginService)
        {
            _loginService = loginService;
        }

        [HttpGet]
        public IActionResult Index(bool demasiadosIntentos = false, bool contrasenaCambiada = false)
        {
            ViewData["ContrasenaCambiada"] = contrasenaCambiada;
            // Llega aquí cuando el límite de peticiones de Program.cs rechazó el envío
            if (demasiadosIntentos)
                ModelState.AddModelError(string.Empty, "Demasiados intentos de inicio de sesión. Espera un minuto e intenta de nuevo.");

            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [EnableRateLimiting("login")]
        public async Task<IActionResult> Index(ViewModelsLogin model, CancellationToken cancellationToken)
        {
            if (!ModelState.IsValid)
                return View(model);

            // LoginService habla con la API e inicia la sesión; aquí solo se decide a dónde ir
            var resultado = await _loginService.IniciarSesionAsync(model.Email, model.Password, cancellationToken);

            if (!resultado.Exito)
            {
                ModelState.AddModelError(string.Empty, resultado.Error!);
                return View(model);
            }

            // Con contraseña temporal solo puede cambiarla
            if (resultado.DebeCambiarContrasena)
                return RedirectToAction("CambiarContraseña", "Cuenta");

            // LoginService ya rechazó los roles sin destino, y ambos leen Roles.Destinos
            var destino = Roles.Destinos[resultado.Rol];
            return RedirectToAction(destino.Accion, destino.Controlador);
        }

        // POST para que un enlace o imagen de otro sitio no pueda cerrar la sesión
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CerrarSesion()
        {
            await _loginService.CerrarSesionAsync();
            return RedirectToAction("Index");
        }

        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Error()
        {
            return View("Error!");
        }

    }
}
