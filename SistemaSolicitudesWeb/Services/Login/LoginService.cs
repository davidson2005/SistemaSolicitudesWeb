using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using SistemaSolicitudesWeb.Constantes;
using SistemaSolicitudesWeb.Services.Api;
using SistemaSolicitudesWeb.Services.Api.Dtos;
using System.Security.Claims;

namespace SistemaSolicitudesWeb.Services.Login
{
    public class LoginService : ILoginService
    {
        // Vigencia de la sesión web: la misma del JWT que emite la API (RF-001)
        public static readonly TimeSpan DuracionSesion = TimeSpan.FromHours(3);

        // Claim que marca la sesión de quien entró con contraseña temporal (lo lee ContrasenaTemporalWeb)
        public const string ClaimCambiarContrasena = "CambiarContrasena";

        private const string MensajeCredencialesIncorrectas = "Correo o contraseña incorrectos.";

        private readonly IApiService _apiService;
        private readonly IHttpContextAccessor _httpContextAccessor;

        public LoginService(IApiService apiService, IHttpContextAccessor httpContextAccessor)
        {
            _apiService = apiService;
            _httpContextAccessor = httpContextAccessor;
        }

        public async Task<ResultadoLogin> IniciarSesionAsync(string correo, string contrasena, CancellationToken cancellationToken = default)
        {
            var loginData = new
            {
                Correo = correo,
                Contrasena = contrasena,
                // El rol de cada usuario es único y lo da la API
                Rol = (string?)null
            };

            // ApiService se encarga de la URL base, el JSON y los errores de conexión
            var resultado = await _apiService.PostAsync("api/Authenthi/Login", loginData, cancellationToken);

            if (resultado.SinConexion)
                return ResultadoLogin.Fallido("Sin conexión con el servidor, intenta más tarde.");

            // 429: correo bloqueado por intentos fallidos o demasiadas peticiones; la API manda el mensaje
            if ((int?)resultado.CodigoEstado == StatusCodes.Status429TooManyRequests)
            {
                var mensaje = resultado.Leer<LoginRespuestaDto>()?.Mensaje;
                return ResultadoLogin.Fallido(string.IsNullOrEmpty(mensaje)
                    ? "Demasiados intentos de inicio de sesión. Intenta de nuevo más tarde."
                    : mensaje);
            }

            // 401 es credenciales incorrectas; cualquier otro error es falla de la API (se ve en su consola)
            if (resultado.NoAutorizado)
                return ResultadoLogin.Fallido(MensajeCredencialesIncorrectas);

            if (!resultado.Exito)
                return ResultadoLogin.Fallido($"El servidor respondió con un error ({(int)resultado.CodigoEstado!}). Intenta de nuevo más tarde.");

            // La lectura del JSON no distingue mayúsculas/minúsculas ('token' o 'Token')
            var login = resultado.Leer<LoginRespuestaDto>();
            if (login is null || string.IsNullOrEmpty(login.Token))
                return ResultadoLogin.Fallido(MensajeCredencialesIncorrectas);

            string rolUsuario = Roles.Normalizar(login.User?.Rol);
            if (rolUsuario.Length == 0 || !Roles.TienePantalla(rolUsuario))
            {
                // Un intento rechazado no deja abierta una sesión anterior
                await CerrarSesionAsync();
                return ResultadoLogin.Fallido(rolUsuario.Length == 0
                    ? "Tu rol no está reconocido por el sistema. Contacta al administrador."
                    : "Tu rol todavía no tiene pantalla en el sistema. Contacta al administrador.");
            }
            string nombre = login.User?.Nombre ?? string.Empty;
            string correoUsuario = login.User?.Correo ?? string.Empty;

            // Claims que reconoce [Authorize] en MVC; el JWT se guarda para las llamadas a la API
            var claims = new List<Claim>
            {
                new Claim(ClaimTypes.Name, string.IsNullOrEmpty(nombre) ? correo : nombre),
                new Claim(ClaimTypes.Email, string.IsNullOrEmpty(correoUsuario) ? correo : correoUsuario),
                new Claim(ClaimTypes.Role, rolUsuario),
                new Claim("JWToken", login.Token)
            };
            if (login.DebeCambiarContrasena)
                claims.Add(new Claim(ClaimCambiarContrasena, "1"));

            var identidad = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
            var propiedades = new AuthenticationProperties
            {
                IsPersistent = true,
                ExpiresUtc = DateTimeOffset.UtcNow.Add(DuracionSesion)
            };

            // Crea la cookie de autenticación cifrada
            await ContextoActual().SignInAsync(
                CookieAuthenticationDefaults.AuthenticationScheme,
                new ClaimsPrincipal(identidad),
                propiedades);

            return ResultadoLogin.Correcto(rolUsuario, login.DebeCambiarContrasena);
        }

        public Task CerrarSesionAsync() =>
            ContextoActual().SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);

        private HttpContext ContextoActual() =>
            _httpContextAccessor.HttpContext
                ?? throw new InvalidOperationException("No hay una petición HTTP en curso.");
    }
}
