using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using SistemaSolicitudesWeb.Middleware;
using SistemaSolicitudesWeb.Services.Login;

namespace SistemaSolicitudes.Tests.Web
{
    // Con contraseña temporal lo único permitido es cambiarla; la Web lleva al usuario ahí en lugar de mostrarle errores
    public class ContrasenaTemporalWebTests
    {
        private static readonly Claim Temporal = new(LoginService.ClaimCambiarContrasena, "1");

        private static async Task<(DefaultHttpContext Contexto, bool SiguioElCamino)> Llamar(string ruta, bool temporal, bool autenticado = true,
            Action<HttpRequest>? preparar = null)
        {
            var siguio = false;
            var middleware = new ContrasenaTemporalWeb(_ => { siguio = true; return Task.CompletedTask; });
            var claims = new List<Claim> { new(ClaimTypes.Name, "Ana") };
            if (temporal) claims.Add(Temporal);
            var contexto = autenticado ? ContextosWeb.Con(claims.ToArray()) : ContextosWeb.Con();
            contexto.Request.Path = ruta;
            preparar?.Invoke(contexto.Request);

            await middleware.InvokeAsync(contexto);
            return (contexto, siguio);
        }

        [Theory]
        [InlineData("/Cuenta/CambiarContraseña")]
        [InlineData("/cuenta/cambiarcontraseña/")]
        [InlineData("/Login/CerrarSesion")]
        [InlineData("/Login/Index")]
        [InlineData("/js/apiClient.js")]
        [InlineData("/css/Cuenta/Cuenta.css")]
        [InlineData("/lib/bootstrap/dist/css/bootstrap.min.css")]
        [InlineData("/favicon.ico")]
        public async Task ConContrasenaTemporalDejaPasarSoloLoNecesarioParaCambiarla(string ruta)
        {
            var (_, siguio) = await Llamar(ruta, temporal: true);
            Assert.True(siguio);
        }

        [Theory]
        [InlineData("/Admin/Solicitudes")]
        [InlineData("/Proxy/Ordenes")]
        [InlineData("/Cuenta/Otra")]
        [InlineData("/js/../Admin/Solicitudes")]
        [InlineData("/css/../Proxy/Ordenes")]
        [InlineData("/js/Admin")]
        [InlineData("/js/../Admin/Solicitudes.json")]
        [InlineData("/js/..\\Admin/Solicitudes.json")]
        [InlineData("/js/..")]
        [InlineData("/js/x.js/..")]
        [InlineData("/css/../Proxy/Ordenes.json")]
        [InlineData("/lib/Proxy/Ordenes")]
        [InlineData("/")]
        public async Task ConContrasenaTemporalElNavegadorVaARCambiarla(string ruta)
        {
            var (contexto, siguio) = await Llamar(ruta, temporal: true);

            Assert.False(siguio);
            Assert.Equal(StatusCodes.Status302Found, contexto.Response.StatusCode);
            // Codificada: un Location con "ñ" sin codificar hace que Kestrel responda 500
            Assert.Equal("/Cuenta/CambiarContrase%C3%B1a", contexto.Response.Headers.Location.ToString());
        }

        // Una redirección a una página la confundirían Navegacion.js y apiClient.js con una sesión vencida
        [Theory]
        [InlineData("X-Requested-With", "fetch")]
        [InlineData("Accept", "application/json")]
        public async Task ConContrasenaTemporalElJavaScriptRecibe403ConJson(string encabezado, string valor)
        {
            var (contexto, siguio) = await Llamar("/Admin/Solicitudes", temporal: true, preparar: r => r.Headers[encabezado] = valor);

            Assert.False(siguio);
            Assert.Equal(StatusCodes.Status403Forbidden, contexto.Response.StatusCode);
            contexto.Response.Body.Position = 0;
            using var json = JsonDocument.Parse(contexto.Response.Body);
            Assert.True(json.RootElement.GetProperty("cambiarContrasena").GetBoolean());
        }

        [Fact]
        public async Task SinElClaimTodoPasa()
        {
            Assert.True((await Llamar("/Admin/Solicitudes", temporal: false)).SiguioElCamino);
        }

        // El guard de autenticación: una identidad sin tipo de autenticación (anónima) con el claim no debe bloquear nada
        [Fact]
        public async Task UnaIdentidadSinAutenticarNoSeBloqueaAunqueLleveElClaim()
        {
            var siguio = false;
            var middleware = new ContrasenaTemporalWeb(_ => { siguio = true; return Task.CompletedTask; });
            var contexto = ContextosWeb.Con();
            contexto.User = new ClaimsPrincipal(new ClaimsIdentity(new[] { Temporal }));   // sin authenticationType: IsAuthenticated = false
            contexto.Request.Path = "/Admin/Solicitudes";

            await middleware.InvokeAsync(contexto);

            Assert.True(siguio);
        }

        [Fact]
        public async Task UnVisitanteAnonimoNoSeToca()
        {
            Assert.True((await Llamar("/Recuperacion/Restablecer", temporal: false, autenticado: false)).SiguioElCamino);
        }
    }
}
