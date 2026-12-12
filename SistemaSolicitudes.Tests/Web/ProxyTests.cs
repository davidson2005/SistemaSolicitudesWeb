using System.Net;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using SistemaSolicitudesWeb.Controllers.Proxy;
using SistemaSolicitudesWeb.Services.Api;

namespace SistemaSolicitudes.Tests.Web
{
    // El proxy no da acceso a nada nuevo: solo rutas permitidas, el JWT de la sesión y sin cookies
    public class ProxyTests
    {
        private static (ProxyController Controlador, ApiServiceDePrueba Api, LoginServiceDePrueba Login, DefaultHttpContext Contexto) Crear(string metodo = "GET", TimeSpan? topeDeCopia = null)
        {
            var api = new ApiServiceDePrueba();
            var login = new LoginServiceDePrueba();
            var contexto = ContextosWeb.Con(new Claim(ClaimTypes.Name, "Ana"));
            contexto.Request.Method = metodo;
            var controlador = new ProxyController(api, login, topeDeCopia) { ControllerContext = new ControllerContext { HttpContext = contexto } };
            return (controlador, api, login, contexto);
        }

        [Fact]
        public async Task UnaRutaFueraDeLaListaDa400SinTocarLaApi()
        {
            var (controlador, api, _, _) = Crear();

            var resultado = await controlador.Reenviar("Authenthi/Login", CancellationToken.None);

            Assert.IsType<BadRequestObjectResult>(resultado);
            Assert.Null(api.Reenviada);
        }

        [Fact]
        public async Task ReenviaLaRutaNormalizadaConSuQuery()
        {
            var (controlador, api, _, contexto) = Crear();
            contexto.Request.QueryString = new QueryString("?pagina=2&folio=SOL-26-001");
            api.RespuestaCruda = new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("{}", Encoding.UTF8, "application/json") };

            await controlador.Reenviar("solicitudes", CancellationToken.None);

            Assert.Equal((HttpMethod.Get, "api/Solicitudes?pagina=2&folio=SOL-26-001"), (api.Reenviada!.Value.Metodo, api.Reenviada.Value.Ruta));
        }

        [Fact]
        public async Task CopiaCodigoTipoYNombreDeDescargaYProtegeLaRespuesta()
        {
            var (controlador, api, _, contexto) = Crear();
            var pdf = new ByteArrayContent(Encoding.ASCII.GetBytes("%PDF-1.7 prueba"));
            pdf.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");
            pdf.Headers.ContentDisposition = new ContentDispositionHeaderValue("attachment") { FileName = "orden-12.pdf" };
            api.RespuestaCruda = new HttpResponseMessage(HttpStatusCode.OK) { Content = pdf };
            api.RespuestaCruda.Headers.TryAddWithoutValidation("Set-Cookie", "ajena=1");

            await controlador.Reenviar("Ordenes/12/Cierre/Pdf", CancellationToken.None);

            Assert.Equal(200, contexto.Response.StatusCode);
            Assert.Equal("application/pdf", contexto.Response.ContentType);
            Assert.Contains("orden-12.pdf", contexto.Response.Headers.ContentDisposition.ToString());
            Assert.Equal("no-store", contexto.Response.Headers.CacheControl.ToString());
            Assert.Equal("nosniff", contexto.Response.Headers["X-Content-Type-Options"].ToString());
            Assert.False(contexto.Response.Headers.ContainsKey("Set-Cookie"));
            contexto.Response.Body.Position = 0;
            Assert.Equal("%PDF-1.7 prueba", await new StreamReader(contexto.Response.Body).ReadToEndAsync());
        }

        [Fact]
        public async Task SoloPostYPutLlevanCuerpo()
        {
            var (controlador, api, _, contexto) = Crear("POST");
            contexto.Request.ContentType = "multipart/form-data; boundary=xyz";
            api.RespuestaCruda = new HttpResponseMessage(HttpStatusCode.NoContent);

            await controlador.Reenviar("Ordenes/12/Dictamen", CancellationToken.None);

            Assert.Equal("multipart/form-data; boundary=xyz", api.Reenviada!.Value.ContentType);
            Assert.NotNull(api.Reenviada.Value.Cuerpo);

            var (get, apiGet, _, _) = Crear("DELETE");
            apiGet.RespuestaCruda = new HttpResponseMessage(HttpStatusCode.NoContent);
            await get.Reenviar("Usuarios/3", CancellationToken.None);
            Assert.Null(apiGet.Reenviada!.Value.ContentType);
            Assert.Null(apiGet.Reenviada.Value.Cuerpo);
        }

        [Fact]
        public async Task SiElTokenVencioSeCierraLaSesion()
        {
            var (controlador, api, login, _) = Crear();
            api.RespuestaCruda = new HttpResponseMessage(HttpStatusCode.Unauthorized);

            var resultado = await controlador.Reenviar("Ordenes", CancellationToken.None);

            Assert.IsType<UnauthorizedResult>(resultado);
            Assert.Equal(1, login.SesionesCerradas);
        }

        // El 403 de contraseña temporal de la API pasa tal cual para que apiClient.js lleve a cambiarla
        [Fact]
        public async Task UnProhibidoDeLaApiPasaTalCual()
        {
            var (controlador, api, login, contexto) = Crear();
            api.RespuestaCruda = new HttpResponseMessage(HttpStatusCode.Forbidden)
            {
                Content = new StringContent("{\"cambiarContrasena\":true}", Encoding.UTF8, "application/json")
            };

            await controlador.Reenviar("Ordenes", CancellationToken.None);

            Assert.Equal(403, contexto.Response.StatusCode);
            Assert.Equal(0, login.SesionesCerradas);
            contexto.Response.Body.Position = 0;
            Assert.Contains("cambiarContrasena", await new StreamReader(contexto.Response.Body).ReadToEndAsync());
        }

        // Un archivo subido por un usuario (por ejemplo un HTML) no debe ejecutarse con el origen de la aplicación
        [Theory]
        [InlineData("text/html")]
        [InlineData("image/svg+xml")]
        [InlineData("application/javascript")]
        public async Task UnTipoQueNoEsDeLasPantallasSeEntregaComoDescargaOpaca(string tipo)
        {
            var (controlador, api, _, contexto) = Crear();
            var contenido = new StringContent("<script>alert(1)</script>", Encoding.UTF8, tipo);
            contenido.Headers.ContentDisposition = new ContentDispositionHeaderValue("inline");
            api.RespuestaCruda = new HttpResponseMessage(HttpStatusCode.OK) { Content = contenido };

            await controlador.Reenviar("Ordenes/12/Evidencias/1", CancellationToken.None);

            Assert.Equal("application/octet-stream", contexto.Response.ContentType);
            Assert.Equal("attachment", contexto.Response.Headers.ContentDisposition.ToString());
            Assert.Equal("default-src 'none'; sandbox", contexto.Response.Headers.ContentSecurityPolicy.ToString());
        }

        // Sin Content-Type tampoco se confía en el Content-Disposition de la API
        [Fact]
        public async Task UnaRespuestaSinTipoSeEntregaComoDescargaOpaca()
        {
            var (controlador, api, _, contexto) = Crear();
            var contenido = new ByteArrayContent(Encoding.UTF8.GetBytes("<script>alert(1)</script>"));
            contenido.Headers.ContentDisposition = new ContentDispositionHeaderValue("inline") { FileName = "x.html" };
            api.RespuestaCruda = new HttpResponseMessage(HttpStatusCode.OK) { Content = contenido };

            await controlador.Reenviar("Ordenes/12/Evidencias/1", CancellationToken.None);

            Assert.Equal("application/octet-stream", contexto.Response.ContentType);
            Assert.Equal("attachment", contexto.Response.Headers.ContentDisposition.ToString());
            Assert.Equal("default-src 'none'; sandbox", contexto.Response.Headers.ContentSecurityPolicy.ToString());
        }

        [Fact]
        public async Task LaRespuestaLlevaUnaPoliticaQueNoDejaEjecutarNada()
        {
            var (controlador, api, _, contexto) = Crear();
            api.RespuestaCruda = new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("{}", Encoding.UTF8, "application/json") };

            await controlador.Reenviar("Dashboard/Resumen", CancellationToken.None);

            Assert.Equal("default-src 'none'; sandbox", contexto.Response.Headers.ContentSecurityPolicy.ToString());
        }

        // Un PDF no lleva CSP: "sandbox" rompe el visor de PDF del navegador y el PDF no ejecuta nada en el origen de la página
        [Theory]
        [InlineData("application/pdf")]
        [InlineData("application/pdf; charset=binary")]
        [InlineData("Application/PDF")]
        public async Task UnPdfNoLlevaPoliticaDeSandbox(string tipo)
        {
            var (controlador, api, _, contexto) = Crear();
            api.RespuestaCruda = new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new ByteArrayContent(Encoding.ASCII.GetBytes("%PDF-1.7")) { Headers = { ContentType = MediaTypeHeaderValue.Parse(tipo) } }
            };

            await controlador.Reenviar("Reportes/Ordenes", CancellationToken.None);

            Assert.False(contexto.Response.Headers.ContainsKey("Content-Security-Policy"));
            Assert.Equal("nosniff", contexto.Response.Headers["X-Content-Type-Options"].ToString());
        }

        // ASP.NET crea los controladores con ActivatorUtilities: el tope de copia opcional no debe impedir la activación
        [Fact]
        public void ElControladorSeActivaConLoQueRegistraLaAplicacion()
        {
            var servicios = new ServiceCollection()
                .AddSingleton<IApiService>(new ApiServiceDePrueba())
                .AddSingleton<SistemaSolicitudesWeb.Services.Login.ILoginService>(new LoginServiceDePrueba())
                .BuildServiceProvider();

            Assert.NotNull(ActivatorUtilities.CreateInstance<ProxyController>(servicios));
        }

        [Theory]
        [InlineData("image/png")]
        [InlineData("image/jpeg")]
        [InlineData("application/pdf")]
        [InlineData("application/json")]
        public async Task LosTiposDeLasPantallasConservanSuTipo(string tipo)
        {
            var (controlador, api, _, contexto) = Crear();
            api.RespuestaCruda = new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent([1, 2, 3]) { Headers = { ContentType = new MediaTypeHeaderValue(tipo) } } };

            await controlador.Reenviar("Ordenes/12/Evidencias/1", CancellationToken.None);

            Assert.StartsWith(tipo, contexto.Response.ContentType);
        }

        // Una descarga que se cuelga no deja la conexión abierta sin límite
        [Fact]
        public async Task UnaCopiaQueSeCuelgaSeCortaAlLlegarAlTope()
        {
            var (controlador, api, _, contexto) = Crear(topeDeCopia: TimeSpan.FromMilliseconds(100));
            var cierre = new CierreDePrueba();
            contexto.Features.Set<IHttpRequestLifetimeFeature>(cierre);
            api.RespuestaCruda = new HttpResponseMessage(HttpStatusCode.OK) { Content = new StreamContent(new FlujoQueNuncaTermina()) };

            var resultado = await controlador.Reenviar("Reportes/Ordenes", CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(10));

            Assert.IsType<EmptyResult>(resultado);
            Assert.True(cierre.Abortada);
        }

        // Anota si la conexión se cortó (DefaultHttpContext.Abort no hace nada por sí solo)
        private sealed class CierreDePrueba : IHttpRequestLifetimeFeature
        {
            public bool Abortada;
            public CancellationToken RequestAborted { get; set; }
            public void Abort() => Abortada = true;
        }

        // Espera datos hasta que se cancela la lectura
        private sealed class FlujoQueNuncaTermina : Stream
        {
            public override bool CanRead => true;
            public override bool CanSeek => false;
            public override bool CanWrite => false;
            public override long Length => throw new NotSupportedException();
            public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
            public override void Flush() { }
            public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
            public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
            public override void SetLength(long value) => throw new NotSupportedException();
            public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

            public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
            {
                await Task.Delay(Timeout.Infinite, cancellationToken);
                return 0;
            }
        }

        [Fact]
        public async Task SinConexionDa503()
        {
            var (controlador, api, _, _) = Crear();
            api.RespuestaCruda = null;

            var resultado = await controlador.Reenviar("Ordenes", CancellationToken.None);

            Assert.Equal(503, Assert.IsType<ObjectResult>(resultado).StatusCode);
        }
    }

    // ApiService.ReenviarAsync: lo que de verdad sale hacia la API
    public class ApiServiceReenviarTests
    {
        private sealed class ManejadorDePrueba : HttpMessageHandler
        {
            public HttpRequestMessage? Peticion;
            public string? CuerpoRecibido;
            public Exception? Falla;

            protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                if (Falla is not null) throw Falla;
                Peticion = request;
                CuerpoRecibido = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("ok") };
            }
        }

        private static (ApiService Servicio, ManejadorDePrueba Manejador) Crear(bool conSesion = true)
        {
            var manejador = new ManejadorDePrueba();
            var contexto = conSesion
                ? ContextosWeb.Con(new Claim("JWToken", "jwt-de-prueba"))
                : ContextosWeb.Con();
            contexto.Request.Headers.Cookie = "SistemaSolicitudesAuthCookie=secreta";
            var cliente = new HttpClient(manejador) { BaseAddress = new Uri("https://api.prueba/"), Timeout = Timeout.InfiniteTimeSpan };
            return (new ApiService(cliente, new HttpContextAccessor { HttpContext = contexto }, NullLogger<ApiService>.Instance), manejador);
        }

        [Fact]
        public async Task MandaElJwtDeLaSesionYNuncaLaCookieDelNavegador()
        {
            var (servicio, manejador) = Crear();

            using var respuesta = await servicio.ReenviarAsync(HttpMethod.Get, "api/Ordenes?pagina=1", null, null);

            Assert.NotNull(respuesta);
            Assert.Equal("Bearer jwt-de-prueba", manejador.Peticion!.Headers.Authorization!.ToString());
            Assert.False(manejador.Peticion.Headers.Contains("Cookie"));
            Assert.Equal("https://api.prueba/api/Ordenes?pagina=1", manejador.Peticion.RequestUri!.ToString());
        }

        [Fact]
        public async Task SinSesionNoMandaAutorizacion()
        {
            var (servicio, manejador) = Crear(conSesion: false);

            using var respuesta = await servicio.ReenviarAsync(HttpMethod.Get, "api/Catalogos/Areas", null, null);

            Assert.Null(manejador.Peticion!.Headers.Authorization);
        }

        [Fact]
        public async Task ElCuerpoYSuTipoLleganIntactos()
        {
            var (servicio, manejador) = Crear();
            using var cuerpo = new MemoryStream(Encoding.UTF8.GetBytes("{\"motivo\":\"ñandú\"}"));

            using var respuesta = await servicio.ReenviarAsync(HttpMethod.Put, "api/Solicitudes/SOL-26-001/Rechazar", cuerpo, "application/json; charset=utf-8");

            Assert.Equal("{\"motivo\":\"ñandú\"}", manejador.CuerpoRecibido);
            Assert.Equal("application/json", manejador.Peticion!.Content!.Headers.ContentType!.MediaType);
        }

        // Pasado el tiempo de espera de la API (120 s) se cancela sin que el llamador haya cancelado: es un fallo de conexión, no una excepción
        [Fact]
        public async Task SiSeAgotaElTiempoDeEsperaDevuelveNull()
        {
            var (servicio, manejador) = Crear();
            manejador.Falla = new TaskCanceledException("tiempo agotado");

            Assert.Null(await servicio.ReenviarAsync(HttpMethod.Get, "api/Ordenes", null, null));
        }

        [Fact]
        public async Task SiElLlamadorCancelaLaCancelacionSigueSuCamino()
        {
            var (servicio, manejador) = Crear();
            manejador.Falla = new TaskCanceledException("cancelada");
            using var cancelacion = new CancellationTokenSource();
            await cancelacion.CancelAsync();

            await Assert.ThrowsAsync<TaskCanceledException>(() => servicio.ReenviarAsync(HttpMethod.Get, "api/Ordenes", null, null, cancelacion.Token));
        }

        [Fact]
        public async Task SiNoHayConexionDevuelveNullEnLugarDeLanzar()
        {
            var (servicio, manejador) = Crear();
            manejador.Falla = new HttpRequestException("sin red");

            Assert.Null(await servicio.ReenviarAsync(HttpMethod.Get, "api/Ordenes", null, null));
        }
    }
}
