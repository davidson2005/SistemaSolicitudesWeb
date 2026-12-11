using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using SistemaSolicitudesWeb.Services.Login;

namespace SistemaSolicitudes.Tests.Web
{
    public class LoginServiceTests
    {
        private static (LoginService Servicio, ApiServiceDePrueba Api, AutenticacionDePrueba Autenticacion) Crear(string respuestaJson, HttpStatusCode codigo = HttpStatusCode.OK)
        {
            var api = new ApiServiceDePrueba { Resultado = SistemaSolicitudesWeb.Services.Api.ApiResultado.Respuesta(codigo, respuestaJson) };
            var autenticacion = new AutenticacionDePrueba();
            var contexto = new DefaultHttpContext
            {
                RequestServices = new ServiceCollection().AddSingleton<IAuthenticationService>(autenticacion).BuildServiceProvider()
            };
            return (new LoginService(api, new HttpContextAccessor { HttpContext = contexto }), api, autenticacion);
        }

        private static string Respuesta(bool temporal, string rol = "SUPER_ADMIN") =>
            JsonSerializer.Serialize(new
            {
                exito = true,
                token = "jwt-de-prueba",
                debeCambiarContrasena = temporal,
                user = new { id = 1, nombre = "Ana Pérez", correo = "ana@campeche.tecnm.mx", rol }
            });

        // El rol de cada usuario es único y lo da la API: el login ya no lo manda
        [Fact]
        public async Task ElLoginNoMandaRolALaApi()
        {
            var (servicio, api, _) = Crear(Respuesta(temporal: false));

            await servicio.IniciarSesionAsync("ana@campeche.tecnm.mx", "Secreta123");

            var llamada = Assert.Single(api.Llamadas);
            Assert.Equal("api/Authenthi/Login", llamada.Ruta);
            using var json = JsonDocument.Parse(JsonSerializer.Serialize(llamada.Cuerpo));
            Assert.Equal(JsonValueKind.Null, json.RootElement.GetProperty("Rol").ValueKind);
        }

        [Fact]
        public async Task ConContrasenaTemporalLaSesionLlevaElClaimYElResultadoLoAvisa()
        {
            var (servicio, _, autenticacion) = Crear(Respuesta(temporal: true));

            var resultado = await servicio.IniciarSesionAsync("ana@campeche.tecnm.mx", "Temporal1");

            Assert.True(resultado.Exito);
            Assert.True(resultado.DebeCambiarContrasena);
            Assert.True(autenticacion.Firmada!.HasClaim(LoginService.ClaimCambiarContrasena, "1"));
        }

        [Fact]
        public async Task ConContrasenaNormalLaSesionNoLlevaElClaim()
        {
            var (servicio, _, autenticacion) = Crear(Respuesta(temporal: false));

            var resultado = await servicio.IniciarSesionAsync("ana@campeche.tecnm.mx", "Secreta123");

            Assert.True(resultado.Exito);
            Assert.False(resultado.DebeCambiarContrasena);
            Assert.False(autenticacion.Firmada!.HasClaim(c => c.Type == LoginService.ClaimCambiarContrasena));
            Assert.Equal("jwt-de-prueba", autenticacion.Firmada.FindFirst("JWToken")!.Value);
        }

        // Un rol sin pantalla (hoy, uno que la Web no conoce: los 8 tienen pantalla) se rechaza antes de firmar la cookie
        [Fact]
        public async Task UnRolSinPantallaNoInicia()
        {
            var (servicio, _, autenticacion) = Crear(Respuesta(temporal: false, rol: "ALMACENISTA"));

            var resultado = await servicio.IniciarSesionAsync("ana@campeche.tecnm.mx", "Secreta123");

            Assert.False(resultado.Exito);
            Assert.Null(autenticacion.Firmada);
        }

        // Una página de error de un proxy delante de la API no debe tumbar el login con un 500
        [Fact]
        public async Task UnaRespuestaQueNoEsJsonDaUnErrorNoUnaExcepcion()
        {
            var (servicio, _, autenticacion) = Crear("<html>Bad gateway</html>");

            var resultado = await servicio.IniciarSesionAsync("ana@campeche.tecnm.mx", "Secreta123");

            Assert.False(resultado.Exito);
            Assert.Null(autenticacion.Firmada);
        }

        [Fact]
        public async Task UnLimiteDeIntentosDeLaApiLlegaConSuMensaje()
        {
            var (servicio, _, _) = Crear("{\"mensaje\":\"Cuenta bloqueada 5 minutos.\"}", HttpStatusCode.TooManyRequests);

            var resultado = await servicio.IniciarSesionAsync("ana@campeche.tecnm.mx", "mala");

            Assert.Equal("Cuenta bloqueada 5 minutos.", resultado.Error);
        }
    }
}
