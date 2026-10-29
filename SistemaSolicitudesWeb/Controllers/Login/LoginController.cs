using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using SistemaSolicitudesWeb.Services.Api;
using SistemaSolicitudesWeb.Services.Api.Dtos;
using SistemaSolicitudesWeb.ViewModels.LoginViewModels;
using System.Security.Claims;
namespace SistemaSolicitudesWeb.Controllers.Login
{
    public class LoginController : Controller
    {
        private readonly IApiService _apiService;

        public LoginController(IApiService apiService)
        {
            _apiService = apiService;
        }

        [HttpGet]
        public IActionResult Index(bool demasiadosIntentos = false)
        {
            // Llega aquí cuando el límite de peticiones de Program.cs rechazó el envío
            if (demasiadosIntentos)
                ModelState.AddModelError(string.Empty, "Demasiados intentos de inicio de sesión. Espera un minuto e intenta de nuevo.");

            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [EnableRateLimiting("login")]
        public async Task<IActionResult> Index(ViewModelsLogin model)
        {
            // Validar el modelo
            if (!ModelState.IsValid)
            {
                return View(model);
            }

            var loginData = new
            {
                Correo = model.Email,
                Contrasena = model.Password,
                Rol = model.Rol?.Trim() // Aseguramos que no haya espacios en blanco
            };

            // ApiService se encarga de la URL base, el JSON y los errores de conexión
            var resultado = await _apiService.PostAsync("api/Authenthi/Login", loginData);

            if (resultado.SinConexion)
            {
                ModelState.AddModelError(string.Empty, "No se pudo conectar con el servidor. Intenta de nuevo más tarde.");
                return View(model);
            }

            // 429: correo bloqueado por intentos fallidos o demasiadas peticiones; la API manda el mensaje
            if ((int?)resultado.CodigoEstado == StatusCodes.Status429TooManyRequests)
            {
                var mensaje = resultado.Leer<LoginRespuestaDto>()?.Mensaje;
                ModelState.AddModelError(string.Empty, string.IsNullOrEmpty(mensaje)
                    ? "Demasiados intentos de inicio de sesión. Intenta de nuevo más tarde."
                    : mensaje);
                return View(model);
            }

            // 401 es credenciales incorrectas; cualquier otro error es falla de la API (se ve en su consola)
            if (!resultado.Exito && !resultado.NoAutorizado)
            {
                ModelState.AddModelError(string.Empty, $"El servidor respondió con un error ({(int)resultado.CodigoEstado!}). Intenta de nuevo más tarde.");
                return View(model);
            }

            // La lectura del JSON no distingue mayúsculas/minúsculas ('token' o 'Token')
            var login = resultado.Exito ? resultado.Leer<LoginRespuestaDto>() : null;
            var token = login?.Token;

            if (resultado.Exito)
            {
                if (!string.IsNullOrEmpty(token))
                {
                    // Extraer los datos del objeto usuario retornado por la API
                    string rol = login!.User?.Rol ?? string.Empty;
                    string nombre = login.User?.Nombre ?? string.Empty;
                    string correo = login.User?.Correo ?? string.Empty;

                    string rolNormalizado = rol?.Trim().ToUpperInvariant() ?? string.Empty;

                    // 1. CREAR LOS CLAIMS QUE RECONOCERÁ [Authorize] EN MVC
                    var claims = new List<Claim>
                    {
                        new Claim(ClaimTypes.Name, string.IsNullOrEmpty(nombre) ? model.Email : nombre),
                        new Claim(ClaimTypes.Email, string.IsNullOrEmpty(correo) ? model.Email : correo),
                        new Claim(ClaimTypes.Role, rolNormalizado), // Debe coincidir con "ADMINISTRADOR"
                        new Claim("JWToken", token) // Mantenemos el JWT disponible si lo necesitas para llamadas HTTP a la API
                    };

                    var claimsIdentity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);

                    var authProperties = new AuthenticationProperties
                    {
                        IsPersistent = true,
                        ExpiresUtc = DateTimeOffset.UtcNow.AddHours(8)
                    };

                    // 2. INICIAR LA SESIÓN EN EL CONTEXTO MVC (Crea la cookie de autenticación cifrada)
                    await HttpContext.SignInAsync(
                        CookieAuthenticationDefaults.AuthenticationScheme,
                        new ClaimsPrincipal(claimsIdentity),
                        authProperties);

                    // 3. REDIRIGIR AL CONTROLADOR CORRESPONDIENTE
                    return rolNormalizado switch
                    {
                        "ADMINISTRADOR" => RedirectToAction("DashBoardPrincipal", "Admin"),
                        "TECNICO" => RedirectToAction("Index", "Tecnico"),
                        "ENCARGADO" => RedirectToAction("Index", "Encargado"),
                        _ => RedirectToAction("Index", "Login")
                    };

                }
            }

            ModelState.AddModelError(string.Empty, "Correo, contraseña o rol incorrectos.");
            return View(model);
        }

        // POST para que un enlace o imagen de otro sitio no pueda cerrar la sesión
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CerrarSesion()
        {
            await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return RedirectToAction("Index");
        }

        [HttpGet]
        public IActionResult AccesoDenegado()
        {
            return View();
        }


        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Error()
        {
            return View("Error!");
        }

    }
}
