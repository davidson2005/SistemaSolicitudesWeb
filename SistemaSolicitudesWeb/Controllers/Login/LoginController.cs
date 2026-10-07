using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;
using SistemaSolicitudesWeb.ViewModels.LoginViewModels;
using System.Security.Claims;
using System.Text.Json;
namespace SistemaSolicitudesWeb.Controllers.Login
{
    public class LoginController : Controller
    {
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly IConfiguration _configuration;

        public LoginController(IHttpClientFactory httpClientFactory, IConfiguration configuration)
        {
            _httpClientFactory = httpClientFactory;
            _configuration = configuration;
        }

        [HttpGet]
        public IActionResult Index()
        {
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Index(ViewModelsLogin model)
        {
            // Validar el modelo
            if (!ModelState.IsValid)
            {
                return View(model);
            }
            //creamos el cliente HTTP
            var client = _httpClientFactory.CreateClient();
            // Configuramos la URL del endpoint de login
            var loginData = new
            {
                Correo = model.Email,
                Contrasena = model.Password,
                Rol = model.Rol?.Trim() // Aseguramos que no haya espacios en blanco
            };
            // Serializamos los datos de login a JSON
            var jsonContent = new StringContent(
                System.Text.Json.JsonSerializer.Serialize(loginData),
                System.Text.Encoding.UTF8,
                "application/json");
            // Obtenemos la URL base de la API desde la configuración
            string baseUrl = _configuration["ApiSettings:BaseUrl"]!;
            var response = await client.PostAsync($"{baseUrl}/api/Authenthi/Login", jsonContent);
            // Verificamos si la respuesta fue exitosa
            if (response.IsSuccessStatusCode)
            {
                // Leemos el contenido de la respuesta
                var responseBody = await response.Content.ReadAsStringAsync();

                // Permitir lectura insensible a mayúsculas/minúsculas para el JSON
                var jsonOptions = new JsonDocumentOptions { AllowTrailingCommas = true };
                using var doc = JsonDocument.Parse(responseBody, jsonOptions);
                var root = doc.RootElement;

                // Búsqueda flexible de la propiedad Token (por si la API manda 'token' o 'Token')
                string? token = null;
                if (root.TryGetProperty("token", out var tokenElem) || root.TryGetProperty("Token", out tokenElem))
                {
                    token = tokenElem.GetString();
                }

                if (!string.IsNullOrEmpty(token))
                {
                    string rol = string.Empty;
                    string nombre = string.Empty;
                    string correo = string.Empty;

                    // Extraer los datos del objeto usuario retornado por la API
                    if (root.TryGetProperty("user", out var usuarioElement) || root.TryGetProperty("User", out usuarioElement))
                    {
                        if (usuarioElement.TryGetProperty("rol", out var rolElem) || usuarioElement.TryGetProperty("Rol", out rolElem))
                        {
                            rol = rolElem.GetString() ?? string.Empty;
                        }

                        if (usuarioElement.TryGetProperty("nombre", out var nomElem) || usuarioElement.TryGetProperty("Nombre", out nomElem))
                        {
                            nombre = nomElem.GetString() ?? string.Empty;
                        }

                        if (usuarioElement.TryGetProperty("correo", out var mailElem) || usuarioElement.TryGetProperty("Correo", out mailElem))
                        {
                            correo = mailElem.GetString() ?? string.Empty;
                        }
                    }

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
