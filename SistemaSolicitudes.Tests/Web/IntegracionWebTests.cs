using System.Net;
using System.Security.Claims;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using SistemaSolicitudesWeb.Constantes;
using SistemaSolicitudesWeb.Middleware;
using SistemaSolicitudesWeb.Services.Login;

namespace SistemaSolicitudes.Tests.Web
{
    // La Web completa en memoria (pipeline, límite de peticiones, archivos estáticos y middleware reales; la API no se llama).
    // Cubre lo que las pruebas de cada pieza no ven: el orden del pipeline y los encabezados que Kestrel valida
    public class IntegracionWebTests
    {
        // ContrasenaTemporalWeb solo sirve para ubicar el ensamblado de la Web: el Program de la Web y el de la API tienen el mismo nombre
        private sealed class WebDePrueba(bool conSesionTemporal = false) : WebApplicationFactory<ContrasenaTemporalWeb>
        {
            protected override void ConfigureWebHost(IWebHostBuilder builder)
            {
                builder.UseEnvironment("Development");
                builder.UseSetting("ApiSettings:BaseUrl", "https://api.prueba");
                if (conSesionTemporal)
                    builder.ConfigureTestServices(servicios => servicios.AddTransient<IStartupFilter, SesionTemporalFiltro>());
            }

            public HttpClient Cliente() => CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        }

        // Pone un SUPER_ADMIN con contraseña temporal antes de todo el pipeline, como si ya hubiera iniciado sesión
        private sealed class SesionTemporalFiltro : IStartupFilter
        {
            public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> siguiente) => app =>
            {
                app.Use((contexto, sigue) =>
                {
                    contexto.User = new ClaimsPrincipal(new ClaimsIdentity(
                    [
                        new Claim(ClaimTypes.Name, "Ana"),
                        new Claim(ClaimTypes.Role, Roles.SuperAdmin),
                        new Claim(LoginService.ClaimCambiarContrasena, "1")
                    ], "prueba"));
                    return sigue();
                });
                siguiente(app);
            };
        }

        private static async Task<HttpResponseMessage> PostSinToken(HttpClient cliente, string ruta) =>
            await cliente.PostAsync(ruta, new FormUrlEncodedContent(new Dictionary<string, string>()));

        // ---- Límite de peticiones por IP (10 por minuto): el 11.º vuelve al formulario correcto, nunca un 500 ----

        [Theory]
        [InlineData("/Login/Index", LimiteDePeticiones.DestinoLogin)]
        [InlineData("/Recuperacion/RecuperarContrase%C3%B1a", LimiteDePeticiones.DestinoRecuperacion)]
        public async Task ElOnceavoEnvioSeRedirigeAlFormularioCorrectoSinError500(string ruta, string destino)
        {
            await using var web = new WebDePrueba();
            using var cliente = web.Cliente();

            // Los primeros 10 pasan el límite; sin token antiforgery el formulario responde 400, pero ya contaron
            for (var i = 0; i < 10; i++)
                Assert.Equal(HttpStatusCode.BadRequest, (await PostSinToken(cliente, ruta)).StatusCode);

            using var rechazado = await PostSinToken(cliente, ruta);

            Assert.Equal(HttpStatusCode.Redirect, rechazado.StatusCode);
            Assert.Equal(destino, rechazado.Headers.Location!.OriginalString);
        }

        // El destino debe poder abrirse (con la ñ codificada) y mostrar el aviso
        [Fact]
        public async Task ElDestinoDelLimiteDeRecuperacionSeAbreYMuestraElAviso()
        {
            await using var web = new WebDePrueba();
            using var cliente = web.Cliente();

            using var respuesta = await cliente.GetAsync(LimiteDePeticiones.DestinoRecuperacion);

            Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
            Assert.Contains("Demasiados intentos", await respuesta.Content.ReadAsStringAsync());
        }

        // ---- Contraseña temporal con el pipeline real ----

        [Theory]
        [InlineData("/js/apiClient.js")]
        [InlineData("/css/Cuenta/Cuenta.css")]
        [InlineData("/lib/bootstrap/dist/css/bootstrap.min.css")]
        [InlineData("/favicon.ico")]
        public async Task ConContrasenaTemporalLosArchivosEstaticosSiguenSirviendo(string ruta)
        {
            await using var web = new WebDePrueba(conSesionTemporal: true);
            using var cliente = web.Cliente();

            using var respuesta = await cliente.GetAsync(ruta);

            Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        }

        // Un estático que no existe no cuela por el prefijo: sin archivo, UseStaticFiles no responde y el bloqueo aplica
        [Theory]
        [InlineData("/css/no-existe.css")]
        [InlineData("/js/no-existe.js")]
        [InlineData("/lib/no-existe/x.css")]
        public async Task ConContrasenaTemporalUnEstaticoQueNoExisteNoSeSalta(string ruta)
        {
            await using var web = new WebDePrueba(conSesionTemporal: true);
            using var cliente = web.Cliente();

            using var respuesta = await cliente.GetAsync(ruta);

            Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);
            Assert.Equal("/Cuenta/CambiarContrase%C3%B1a", respuesta.Headers.Location!.OriginalString);
        }

        [Fact]
        public async Task ConContrasenaTemporalLasPantallasVanACambiarlaYElJavaScriptRecibe403()
        {
            await using var web = new WebDePrueba(conSesionTemporal: true);
            using var cliente = web.Cliente();

            using var pagina = await cliente.GetAsync("/Admin/Solicitudes");
            Assert.Equal(HttpStatusCode.Redirect, pagina.StatusCode);
            Assert.Equal("/Cuenta/CambiarContrase%C3%B1a", pagina.Headers.Location!.OriginalString);

            using var peticionJs = new HttpRequestMessage(HttpMethod.Get, "/Proxy/Ordenes");
            peticionJs.Headers.Add("X-Requested-With", "fetch");
            using var js = await cliente.SendAsync(peticionJs);
            Assert.Equal(HttpStatusCode.Forbidden, js.StatusCode);
            Assert.Contains("cambiarContrasena", await js.Content.ReadAsStringAsync());
        }

        [Fact]
        public async Task LaPantallaDeCambiarContrasenaAbreParaQuienTieneContrasenaTemporal()
        {
            await using var web = new WebDePrueba(conSesionTemporal: true);
            using var cliente = web.Cliente();

            using var respuesta = await cliente.GetAsync("/Cuenta/CambiarContrase%C3%B1a");
            var html = await respuesta.Content.ReadAsStringAsync();

            Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
            Assert.Contains("Tu contraseña es temporal", System.Net.WebUtility.HtmlDecode(html));
            Assert.DoesNotContain("Admin/Solicitudes", html);
        }

        // Los controladores se activan con lo que registra Program.cs (incluido el parámetro opcional del proxy)
        [Fact]
        public async Task LosControladoresSeActivanConElContenedorRealDeLaWeb()
        {
            await using var web = new WebDePrueba();
            using var alcance = web.Services.CreateScope();

            Assert.NotNull(ActivatorUtilities.CreateInstance<SistemaSolicitudesWeb.Controllers.Proxy.ProxyController>(alcance.ServiceProvider));
            Assert.NotNull(ActivatorUtilities.CreateInstance<SistemaSolicitudesWeb.Controllers.Cuenta.CuentaController>(alcance.ServiceProvider));
            Assert.NotNull(ActivatorUtilities.CreateInstance<SistemaSolicitudesWeb.Controllers.Cuenta.RecuperacionController>(alcance.ServiceProvider));
        }

        // ---- Restablecer: el token no debe quedar en caché ni salir por Referer (con el pipeline real) ----

        [Fact]
        public async Task RestablecerSeSirveSinCacheYSinReferer()
        {
            await using var web = new WebDePrueba();
            using var cliente = web.Cliente();

            using var respuesta = await cliente.GetAsync("/Recuperacion/Restablecer");

            Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
            Assert.Contains("no-store", respuesta.Headers.CacheControl!.ToString());
            Assert.Equal("no-referrer", respuesta.Headers.GetValues("Referrer-Policy").Single());
        }
    }
}
