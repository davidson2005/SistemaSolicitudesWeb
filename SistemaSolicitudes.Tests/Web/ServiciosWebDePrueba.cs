using System.Net;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using SistemaSolicitudesWeb.Services.Api;
using SistemaSolicitudesWeb.Services.Login;

namespace SistemaSolicitudes.Tests.Web
{
    // Dobles para probar las pantallas web sin API ni navegador: guardan con qué se les llamó y devuelven lo que la prueba indique
    internal sealed class ApiServiceDePrueba : IApiService
    {
        public ApiResultado Resultado = ApiResultado.Respuesta(HttpStatusCode.NoContent, string.Empty);
        public HttpResponseMessage? RespuestaCruda;

        public List<(string Metodo, string Ruta, object? Cuerpo)> Llamadas { get; } = [];
        public (HttpMethod Metodo, string Ruta, string? ContentType, Stream? Cuerpo)? Reenviada;

        public Task<ApiResultado> GetAsync(string ruta, CancellationToken cancellationToken = default) => Responder("GET", ruta, null);
        public Task<ApiResultado> PostAsync(string ruta, object? cuerpo, CancellationToken cancellationToken = default) => Responder("POST", ruta, cuerpo);
        public Task<ApiResultado> PutAsync(string ruta, object? cuerpo, CancellationToken cancellationToken = default) => Responder("PUT", ruta, cuerpo);
        public Task<ApiResultado> DeleteAsync(string ruta, CancellationToken cancellationToken = default) => Responder("DELETE", ruta, null);

        public Task<HttpResponseMessage?> ReenviarAsync(HttpMethod metodo, string rutaApi, Stream? cuerpo, string? contentType, CancellationToken cancellationToken = default)
        {
            Reenviada = (metodo, rutaApi, contentType, cuerpo);
            return Task.FromResult(RespuestaCruda);
        }

        private Task<ApiResultado> Responder(string metodo, string ruta, object? cuerpo)
        {
            Llamadas.Add((metodo, ruta, cuerpo));
            return Task.FromResult(Resultado);
        }
    }

    internal sealed class LoginServiceDePrueba : ILoginService
    {
        public int SesionesCerradas;

        public Task<ResultadoLogin> IniciarSesionAsync(string correo, string contrasena, CancellationToken cancellationToken = default) =>
            Task.FromResult(ResultadoLogin.Fallido("no se usa"));

        public Task CerrarSesionAsync()
        {
            SesionesCerradas++;
            return Task.CompletedTask;
        }
    }

    // Autenticación que solo anota la identidad que se firmó (la cookie real necesita cifrado y respuesta HTTP)
    internal sealed class AutenticacionDePrueba : IAuthenticationService
    {
        public ClaimsPrincipal? Firmada;
        public int Cierres;

        public Task SignInAsync(HttpContext context, string? scheme, ClaimsPrincipal principal, AuthenticationProperties? properties)
        {
            Firmada = principal;
            return Task.CompletedTask;
        }

        public Task SignOutAsync(HttpContext context, string? scheme, AuthenticationProperties? properties)
        {
            Cierres++;
            return Task.CompletedTask;
        }

        public Task<AuthenticateResult> AuthenticateAsync(HttpContext context, string? scheme) => Task.FromResult(AuthenticateResult.NoResult());
        public Task ChallengeAsync(HttpContext context, string? scheme, AuthenticationProperties? properties) => Task.CompletedTask;
        public Task ForbidAsync(HttpContext context, string? scheme, AuthenticationProperties? properties) => Task.CompletedTask;
    }

    internal static class ContextosWeb
    {
        // Petición con un usuario con sesión; con claims vacíos queda anónima
        public static DefaultHttpContext Con(params Claim[] claims)
        {
            var contexto = new DefaultHttpContext();
            if (claims.Length > 0)
                contexto.User = new ClaimsPrincipal(new ClaimsIdentity(claims, "prueba"));
            contexto.Response.Body = new MemoryStream();
            return contexto;
        }
    }
}
