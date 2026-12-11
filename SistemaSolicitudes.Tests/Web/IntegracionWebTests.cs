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
using SistemaSolicitudesWeb.Services.Api;
using SistemaSolicitudesWeb.Services.Login;

namespace SistemaSolicitudes.Tests.Web
{
    // La Web completa en memoria (pipeline, límite de peticiones, archivos estáticos y middleware reales; la API no se llama).
    // Cubre lo que las pruebas de cada pieza no ven: el orden del pipeline y los encabezados que Kestrel valida
    public class IntegracionWebTests
    {
        // ContrasenaTemporalWeb solo sirve para ubicar el ensamblado de la Web: el Program de la Web y el de la API tienen el mismo nombre
        // rolConSesion: entra ya autenticado con ese rol (sin llamar a la API). conSesionTemporal lo deja como SUPER_ADMIN con contraseña temporal
        private sealed class WebDePrueba(bool conSesionTemporal = false, string? rolConSesion = null, IApiService? api = null) : WebApplicationFactory<ContrasenaTemporalWeb>
        {
            protected override void ConfigureWebHost(IWebHostBuilder builder)
            {
                builder.UseEnvironment("Development");
                builder.UseSetting("ApiSettings:BaseUrl", "https://api.prueba");
                if (api is not null)
                    builder.ConfigureTestServices(servicios => servicios.AddSingleton(api));
                if (conSesionTemporal || rolConSesion is not null)
                    builder.ConfigureTestServices(servicios => servicios.AddSingleton<IStartupFilter>(
                        new SesionTemporalFiltro(rolConSesion ?? Roles.SuperAdmin, conSesionTemporal)));
            }

            public HttpClient Cliente() => CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        }

        // Pone al usuario (con o sin contraseña temporal) antes de todo el pipeline, como si ya hubiera iniciado sesión
        private sealed class SesionTemporalFiltro(string rol, bool temporal) : IStartupFilter
        {
            public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> siguiente) => app =>
            {
                app.Use((contexto, sigue) =>
                {
                    var claims = new List<Claim> { new(ClaimTypes.Name, "Ana"), new(ClaimTypes.Role, rol) };
                    if (temporal) claims.Add(new Claim(LoginService.ClaimCambiarContrasena, "1"));
                    contexto.User = new ClaimsPrincipal(new ClaimsIdentity(claims, "prueba"));
                    return sigue();
                });
                siguiente(app);
            };
        }

        private static async Task<HttpResponseMessage> PostSinToken(HttpClient cliente, string ruta) =>
            await cliente.PostAsync(ruta, new FormUrlEncodedContent(new Dictionary<string, string>()));

        // Como en las pantallas del SUPER_ADMIN: la franja de muestra va debajo del encabezado (los dos deben existir,
        // si no IndexOf da -1 y la comparación pasaría sin comprobar nada)
        private static void FranjaDebajoDelEncabezado(string html)
        {
            var encabezado = html.IndexOf("class=\"Sol-Encabezado\"", StringComparison.Ordinal);
            var franja = html.IndexOf("id=\"franjaEjemplo\"", StringComparison.Ordinal);
            Assert.True(encabezado >= 0, "Falta el encabezado de la pantalla");
            Assert.True(franja > encabezado, "La franja de muestra debe ir debajo del encabezado");
        }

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

        // ---- Pantallas del solicitante ----

        [Fact]
        public async Task UnSolicitanteAbreMisSolicitudes()
        {
            await using var web = new WebDePrueba(rolConSesion: Roles.Solicitante);
            using var cliente = web.Cliente();

            using var respuesta = await cliente.GetAsync("/Solicitante/MisSolicitudes");
            var html = await respuesta.Content.ReadAsStringAsync();

            Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
            Assert.Contains("<caption", html);
            Assert.DoesNotContain("Admin/Solicitudes", html);
            // El aviso de "solicitud enviada" ya está en la página al cargar (vacío) para que los lectores de pantalla lo anuncien al llenarlo
            var avisoCreada = System.Text.RegularExpressions.Regex.Match(html, "<div[^>]*id=\"avisoCreada\"[^>]*>").Value;
            Assert.Contains("role=\"status\"", avisoCreada);
            Assert.DoesNotContain("d-none", avisoCreada);
            // En modo tarjeta (display:block) la tabla pierde su semántica en lectores antiguos: los roles van explícitos
            Assert.Contains("<table role=\"table\"", html);
            Assert.Contains("role=\"columnheader\"", html);
            // Los scripts compartidos (errores con "Reintentar", pie de paginación) se cargan antes que el de la pantalla, y como <script src>
            Assert.Matches("<script src=\"[^\"]*/js/Solicitante/aviso\\.js[^\"]*\"[\\s\\S]*<script src=\"[^\"]*/js/Solicitante/MisSolicitudes\\.js", html);
            Assert.Matches("<script src=\"[^\"]*/js/Solicitante/paginacion\\.js[^\"]*\"[\\s\\S]*<script src=\"[^\"]*/js/Solicitante/MisSolicitudes\\.js", html);
            Assert.DoesNotContain("Sol-Aviso", html);

            // Cancelar solicitud: el pie empieza oculto (se muestra solo si el estado lo permite) y el aviso de éxito recibe el foco
            // al cerrar el modal, porque la fila del folio se vuelve a dibujar
            Assert.Matches("<div[^>]*class=\"modal-footer d-none\"[^>]*id=\"detAcciones\"", html);
            // "No" y "Cancelar solicitud" comparten una ranura del mismo ancho y el oculto conserva su lugar (visibility, no `hidden`):
            // con `hidden` el "No" angosto dejaba "Sí, cancelar" bajo el puntero y un doble clic cancelaba (visto en el navegador)
            Assert.Matches("<div class=\"Sol-Ranura\"[^>]*>\\s*<button[^>]*id=\"btnNoCancelar\"[^>]*>No</button>\\s*<button[^>]*id=\"btnCancelarSolicitud\"", html);
            // Los dos botones de la confirmación se describen con la pregunta Y la advertencia "No se puede deshacer."
            Assert.Matches("<button[^>]*id=\"btnNoCancelar\"[^>]*class=\"[^\"]*Sol-Oculto[^\"]*\"[^>]*aria-describedby=\"detConfirmar\"", html);
            Assert.Matches("<button[^>]*id=\"btnSiCancelar\"[^>]*aria-describedby=\"detConfirmar\"", html);
            Assert.DoesNotContain("Sol-Confirmar", html);
            Assert.DoesNotMatch("<button[^>]*id=\"btnNoCancelar\"[^>]*hidden", html);
            // La región del error existe y está vacía desde el inicio (sin d-none): un lector de pantalla solo anuncia lo que cambia
            // dentro de una región ya presente
            var errorCancelar = System.Text.RegularExpressions.Regex.Match(html, "<div[^>]*id=\"detCancelarError\"[^>]*>").Value;
            Assert.Contains("role=\"alert\"", errorCancelar);
            Assert.DoesNotContain("d-none", errorCancelar);
            Assert.Matches("<div[^>]*id=\"detCancelarError\"[^>]*></div>", html);
            Assert.Contains("tabindex=\"-1\"", avisoCreada);
            Assert.Matches("<script src=\"[^\"]*/js/JefeArea/resolucion\\.js[^\"]*\"[\\s\\S]*<script src=\"[^\"]*/js/Solicitante/MisSolicitudes\\.js", html);
            Assert.Matches("<script src=\"[^\"]*/js/Solicitante/cancelacion\\.js[^\"]*\"[\\s\\S]*<script src=\"[^\"]*/js/Solicitante/MisSolicitudes\\.js", html);
            var texto = System.Net.WebUtility.HtmlDecode(html);
            Assert.Contains("Cancelar solicitud", texto);
            Assert.Contains("Sí, cancelar", texto);
        }

        [Fact]
        public async Task UnSolicitanteAbreNuevaSolicitudConSusCamposYLimites()
        {
            await using var web = new WebDePrueba(rolConSesion: Roles.Solicitante);
            using var cliente = web.Cliente();

            using var respuesta = await cliente.GetAsync("/Solicitante/NuevaSolicitud");
            var html = await respuesta.Content.ReadAsStringAsync();

            Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
            Assert.Contains("id=\"edificio\"", html);
            // El lugar se elige de la lista del edificio (se llena al elegirlo) o se escribe en "Otro", que empieza oculto y deshabilitado:
            // un campo invisible que se valida bloquearía el envío sin que se viera el error (disabled lo saca de la validación)
            Assert.Matches("<select[^>]*id=\"lugar\"[^>]*required[^>]*disabled[^>]*data-error=\"errLugar\"", html);
            Assert.Matches("<div[^>]*id=\"campoLugarOtro\"[^>]*hidden", html);
            Assert.Matches("<input[^>]*id=\"lugarOtro\"[^>]*maxlength=\"100\"[^>]*required[^>]*disabled", html);
            Assert.DoesNotContain("id=\"lugarFalla\"", html);
            Assert.Contains("id=\"descripcion\"", html);
            Assert.Contains("maxlength=\"100\"", html);
            Assert.Contains("maxlength=\"500\"", html);
            Assert.Contains("value=\"Interno\"", html);
            Assert.Contains("value=\"Externo\"", html);
            // Los dos radios enlazan su error por data-error: el script lo pone en aria-describedby solo mientras es :user-invalid
            // (un error que aparece con role="alert" no se anuncia de forma fiable)
            Assert.Matches("<input[^>]*value=\"Interno\"[^>]*data-error=\"errEjecucion\"", html);
            Assert.Matches("<input[^>]*value=\"Externo\"[^>]*data-error=\"errEjecucion\"", html);
            Assert.DoesNotMatch("id=\"errEjecucion\"[^>]*role=\"alert\"", html);
            Assert.Contains("/js/Solicitante/formulario.js", html);
            Assert.Matches("<script src=\"[^\"]*/js/Solicitante/aviso\\.js[^\"]*\"[\\s\\S]*<script src=\"[^\"]*/js/Solicitante/NuevaSolicitud\\.js", html);
            Assert.Contains("id=\"errEdificioTexto\"", html);
            // apiClient.js manda este token en el POST a /Proxy/Solicitudes; el formulario no lleva uno propio, lo toma del layout
            Assert.Contains("name=\"__RequestVerificationToken\"", html);
        }

        // El modal "Nueva solicitud" del administrador usa la lista de lugares con "Otro" (formulario.js) y el aviso con "Reintentar"
        // (aviso.js) de las pantallas del solicitante: sin ellos, elegir edificio rompe el script (pasó al probar en el navegador)
        [Theory]
        [InlineData("/Admin/Solicitudes")]
        [InlineData("/Admin/DashBoardPrincipal")]
        public async Task ElModalDeNuevaSolicitudCargaLaListaDeLugares(string ruta)
        {
            await using var web = new WebDePrueba(rolConSesion: Roles.SuperAdmin);
            using var cliente = web.Cliente();

            using var respuesta = await cliente.GetAsync(ruta);
            var html = await respuesta.Content.ReadAsStringAsync();

            Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
            Assert.Matches("<select[^>]*id=\"nuevaLugar\"[^>]*required[^>]*disabled", html);
            Assert.Matches("<div[^>]*id=\"nuevaCampoLugarOtro\"[^>]*hidden", html);
            Assert.Matches("<input[^>]*id=\"nuevaLugarOtro\"[^>]*maxlength=\"100\"[^>]*required[^>]*disabled", html);
            Assert.Contains("data-url-lugares=\"/Admin/ObtenerLugares\"", html);
            Assert.Matches("<script src=\"[^\"]*/js/Solicitante/aviso\\.js[^\"]*\"[\\s\\S]*<script src=\"[^\"]*/js/Admin/NuevaSolicitud\\.js", html);
            Assert.Matches("<script src=\"[^\"]*/js/Solicitante/formulario\\.js[^\"]*\"[\\s\\S]*<script src=\"[^\"]*/js/Admin/NuevaSolicitud\\.js", html);
        }

        [Fact]
        public async Task UnSuperAdminAbreBitacora()
        {
            await using var web = new WebDePrueba(rolConSesion: Roles.SuperAdmin);
            using var cliente = web.Cliente();

            using var respuesta = await cliente.GetAsync("/Admin/Bitacora");
            var html = await respuesta.Content.ReadAsStringAsync();
            var texto = WebUtility.HtmlDecode(html);

            Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
            Assert.Contains("Vista de muestra", texto);
            Assert.DoesNotContain("/Proxy/", html);
            Assert.Contains("<search", html);
            foreach (var id in new[] { "fDesde", "fHasta" })
                Assert.Matches("<input[^>]*id=\"" + id + "\"[^>]*type=\"date\"", html);
            // Regiones presentes y vacías; las que reciben el foco con tabindex
            foreach (var id in new[] { "errFiltros", "errPurga" })
            {
                var region = System.Text.RegularExpressions.Regex.Match(html, "<div[^>]*id=\"" + id + "\"[^>]*>").Value;
                Assert.Contains("role=\"alert\"", region);
                Assert.Contains("tabindex=\"-1\"", region);
            }
            Assert.Matches("<div[^>]*id=\"avisoResultado\"[^>]*role=\"status\"", html);
            // La purga explica qué borra, exige motivo y confirmación, y el motivo no lleva maxlength (la API recorta)
            Assert.Contains("más de 2 años", texto);
            Assert.Matches("<input[^>]*type=\"checkbox\"[^>]*id=\"pEntiendo\"", html);
            Assert.DoesNotMatch("<textarea[^>]*id=\"pMotivo\"[^>]*maxlength", html);
            foreach (var previo in new[] { "Bitacora/bitacora", "Bitacora/fuenteBitacora", "JefeArea/resolucion", "Solicitante/aviso" })
                Assert.Matches("<script src=\"[^\"]*/js/" + previo + "\\.js[^\"]*\"[\\s\\S]*<script src=\"[^\"]*/js/Bitacora/PantallaBitacora\\.js", html);
        }

        [Fact]
        public async Task UnSuperAdminAbreReportes()
        {
            await using var web = new WebDePrueba(rolConSesion: Roles.SuperAdmin);
            using var cliente = web.Cliente();

            using var respuesta = await cliente.GetAsync("/Admin/Reportes");
            var html = await respuesta.Content.ReadAsStringAsync();
            var texto = WebUtility.HtmlDecode(html);

            Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
            Assert.Contains("Vista de muestra", texto);
            Assert.DoesNotContain("/Proxy/", html);
            // Tres reportes en pestañas
            foreach (var tipo in new[] { "ordenes", "prestamos", "materiales" })
                Assert.Matches("<button[^>]*role=\"tab\"[^>]*data-tipo=\"" + tipo + "\"", html);
            foreach (var id in new[] { "fDesde", "fHasta" })
                Assert.Matches("<input[^>]*id=\"" + id + "\"[^>]*type=\"date\"", html);
            // Regiones presentes y vacías; el error recibe el foco
            var error = System.Text.RegularExpressions.Regex.Match(html, "<div[^>]*id=\"errFiltros\"[^>]*>").Value;
            Assert.Contains("role=\"alert\"", error);
            Assert.Contains("tabindex=\"-1\"", error);
            Assert.Matches("<[^>]*id=\"estadoReporte\"[^>]*role=\"status\"", html);
            // El PDF espera a la API y lo dice
            Assert.Contains("Se activa al conectar con la API", texto);
            foreach (var previo in new[] { "Reportes/reportes", "Reportes/fuenteReportes", "Solicitante/aviso" })
                Assert.Matches("<script src=\"[^\"]*/js/" + previo + "\\.js[^\"]*\"[\\s\\S]*<script src=\"[^\"]*/js/Reportes/PantallaReportes\\.js", html);
        }

        [Fact]
        public async Task UnSuperAdminAbreCompras()
        {
            await using var web = new WebDePrueba(rolConSesion: Roles.SuperAdmin);
            using var cliente = web.Cliente();

            using var respuesta = await cliente.GetAsync("/Admin/Compras");
            var html = await respuesta.Content.ReadAsStringAsync();
            var texto = WebUtility.HtmlDecode(html);

            Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
            Assert.Contains("Vista de muestra: los cambios no se guardan.", texto);
            Assert.DoesNotContain("/Proxy/", html);
            Assert.Contains("<search", html);
            // Filtros y fecha de recepción con selector de fecha
            foreach (var id in new[] { "filtroDesde", "filtroHasta", "cFecha" })
                Assert.Matches("<input[^>]*id=\"" + id + "\"[^>]*type=\"date\"", html);
            // Regiones presentes y vacías; las que reciben el foco con tabindex; el total en vivo se anuncia
            var avisoResultado = System.Text.RegularExpressions.Regex.Match(html, "<div[^>]*id=\"avisoResultado\"[^>]*>").Value;
            Assert.Contains("role=\"status\"", avisoResultado);
            foreach (var id in new[] { "errCompra", "errPartidas" })
            {
                var region = System.Text.RegularExpressions.Regex.Match(html, "<div[^>]*id=\"" + id + "\"[^>]*>").Value;
                Assert.Contains("role=\"alert\"", region);
                Assert.Contains("tabindex=\"-1\"", region);
            }
            Assert.Matches("<[^>]*id=\"totalCompra\"[^>]*role=\"status\"", html);
            // Las compras no se editan ni se borran (la API no lo permite): la pantalla lo dice
            Assert.Contains("no se pueden editar ni borrar", texto);
            foreach (var id in new[] { "cProveedor", "cFactura", "cOrdenCompra", "cObservaciones" })
                Assert.DoesNotMatch("<(input|textarea)[^>]*id=\"" + id + "\"[^>]*maxlength", html);
            foreach (var previo in new[] { "Compras/compras", "Compras/fuenteCompras", "JefeArea/resolucion", "Solicitante/aviso" })
                Assert.Matches("<script src=\"[^\"]*/js/" + previo + "\\.js[^\"]*\"[\\s\\S]*<script src=\"[^\"]*/js/Compras/PantallaCompras\\.js", html);
        }

        [Fact]
        public async Task UnSuperAdminAbreInventario()
        {
            await using var web = new WebDePrueba(rolConSesion: Roles.SuperAdmin);
            using var cliente = web.Cliente();

            using var respuesta = await cliente.GetAsync("/Admin/Inventario");
            var html = await respuesta.Content.ReadAsStringAsync();
            var texto = WebUtility.HtmlDecode(html);

            Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
            Assert.Contains("Vista de muestra: los cambios no se guardan.", texto);
            Assert.DoesNotContain("/Proxy/", html);
            // Pestañas Herramientas y Materiales con el estado inicial en el HTML
            Assert.Matches("<div[^>]*role=\"tablist\"[^>]*focusgroup=\"tablist nomemory\"", html);
            Assert.Equal(2, System.Text.RegularExpressions.Regex.Matches(html, "role=\"tab\"").Count);
            Assert.Matches("<button[^>]*id=\"tab-herramientas\"[^>]*aria-selected=\"true\"", html);
            // Tarjetas de resumen: son botones (filtran al hacer clic) y su número se anuncia
            foreach (var id in new[] { "tarjetaPorAgotarse", "tarjetaAgotados", "tarjetaPrestadas" })
                Assert.Matches("<button[^>]*id=\"" + id + "\"", html);
            Assert.Contains("<search", html);
            // Regiones presentes y vacías desde el inicio; las que reciben el foco llevan tabindex
            var avisoResultado = System.Text.RegularExpressions.Regex.Match(html, "<div[^>]*id=\"avisoResultado\"[^>]*>").Value;
            Assert.Contains("role=\"status\"", avisoResultado);
            Assert.DoesNotContain("d-none", avisoResultado);
            foreach (var id in new[] { "errTabla", "errHerramienta", "errAjuste", "errMaterial", "errEntrada" })
            {
                var region = System.Text.RegularExpressions.Regex.Match(html, "<div[^>]*id=\"" + id + "\"[^>]*>").Value;
                Assert.Contains("role=\"alert\"", region);
                Assert.Contains("tabindex=\"-1\"", region);
            }
            // Fecha de adquisición con selector de fecha; sin maxlength donde la API recorta
            Assert.Matches("<input[^>]*id=\"hFecha\"[^>]*type=\"date\"", html);
            foreach (var id in new[] { "hNombre", "hMarca", "hSerie", "mCodigo", "mNombre", "mUnidad", "ajMotivo", "enObservaciones" })
                Assert.DoesNotMatch("<(input|textarea)[^>]*id=\"" + id + "\"[^>]*maxlength", html);
            Assert.Contains("id=\"btnExportar\"", html);
            foreach (var previo in new[] { "Inventario/inventario", "Inventario/fuenteInventario", "JefeArea/resolucion", "Solicitante/aviso" })
                Assert.Matches("<script src=\"[^\"]*/js/" + previo + "\\.js[^\"]*\"[\\s\\S]*<script src=\"[^\"]*/js/Inventario/PantallaInventario\\.js", html);
        }

        [Fact]
        public async Task UnSuperAdminAbreAreas()
        {
            await using var web = new WebDePrueba(rolConSesion: Roles.SuperAdmin);
            using var cliente = web.Cliente();

            using var respuesta = await cliente.GetAsync("/Admin/Areas");
            var html = await respuesta.Content.ReadAsStringAsync();
            var texto = WebUtility.HtmlDecode(html);

            Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
            // Vista sin conectar (decisión de David): lo dice a la vista y no llama al proxy
            Assert.Contains("Vista de muestra: los cambios no se guardan.", texto);
            Assert.DoesNotContain("/Proxy/", html);
            Assert.Contains("<search", html);
            Assert.Contains("<caption", html);
            // Regiones presentes y vacías desde el inicio; las que reciben el foco llevan tabindex
            var avisoResultado = System.Text.RegularExpressions.Regex.Match(html, "<div[^>]*id=\"avisoResultado\"[^>]*>").Value;
            Assert.Contains("role=\"status\"", avisoResultado);
            Assert.DoesNotContain("d-none", avisoResultado);
            foreach (var id in new[] { "errTabla", "errArea", "errJefe" })
            {
                var region = System.Text.RegularExpressions.Regex.Match(html, "<div[^>]*id=\"" + id + "\"[^>]*>").Value;
                Assert.Contains("role=\"alert\"", region);
                Assert.Contains("tabindex=\"-1\"", region);
                Assert.DoesNotContain("d-none", region);
            }
            // El jefe se elige con radios agrupados y nombrados; la ayuda describe el grupo
            Assert.Matches("<form[^>]*id=\"formJefe\"[\\s\\S]*?<fieldset[^>]*aria-describedby=\"ayudaJefe[\\s\\S]*?<legend", html);
            // El aviso del rol es una región viva presente desde el inicio (si apareciera con hidden, no se anunciaría)
            Assert.Matches("<div[^>]*id=\"avisoRol\"[^>]*role=\"status\"", html);
            // El atajo cuenta las áreas sin quien apruebe (el jefe de un área superior también aprueba), no las "sin jefe"
            Assert.Contains("Sin quien apruebe", texto);
            Assert.DoesNotMatch("<input[^>]*id=\"aNombre\"[^>]*maxlength", html);
            // Lógica pura, fuente de ejemplo y ayudas antes del script de la pantalla (que no se llama Areas.js: chocaría en Windows)
            foreach (var previo in new[] { "Areas/areas", "Areas/fuenteAreas", "JefeArea/resolucion", "Solicitante/aviso" })
                Assert.Matches("<script src=\"[^\"]*/js/" + previo + "\\.js[^\"]*\"[\\s\\S]*<script src=\"[^\"]*/js/Areas/PantallaAreas\\.js", html);
        }

        [Fact]
        public async Task UnSuperAdminAbreCatalogos()
        {
            await using var web = new WebDePrueba(rolConSesion: Roles.SuperAdmin);
            using var cliente = web.Cliente();

            using var respuesta = await cliente.GetAsync("/Admin/Catalogos");
            var html = await respuesta.Content.ReadAsStringAsync();
            var texto = WebUtility.HtmlDecode(html);

            Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
            // Vista sin conectar (decisión de David): lo dice a la vista y no llama al proxy
            Assert.Contains("Vista de muestra: los cambios no se guardan.", texto);
            Assert.DoesNotContain("/Proxy/", html);
            // Pestañas: tablist con focusgroup (flechas), 6 tabs, estado inicial en el HTML (Edificios) y un panel nombrado por su tab
            Assert.Matches("<div[^>]*role=\"tablist\"[^>]*focusgroup=\"tablist nomemory\"", html);
            Assert.Equal(6, System.Text.RegularExpressions.Regex.Matches(html, "role=\"tab\"").Count);
            Assert.Matches("<button[^>]*id=\"tab-edificios\"[^>]*aria-selected=\"true\"", html);
            Assert.Matches("<div[^>]*role=\"tabpanel\"[^>]*aria-labelledby=\"tab-edificios\"", html);
            Assert.Contains("<search", html);
            Assert.Contains("<caption", html);
            // Regiones presentes y vacías desde el inicio; la del error de una fila recibe el foco
            var avisoResultado = System.Text.RegularExpressions.Regex.Match(html, "<div[^>]*id=\"avisoResultado\"[^>]*>").Value;
            Assert.Contains("role=\"status\"", avisoResultado);
            Assert.DoesNotContain("d-none", avisoResultado);
            var errTabla = System.Text.RegularExpressions.Regex.Match(html, "<div[^>]*id=\"errTabla\"[^>]*>").Value;
            Assert.Contains("role=\"alert\"", errTabla);
            Assert.Contains("tabindex=\"-1\"", errTabla);
            Assert.DoesNotContain("d-none", errTabla);
            // Sin maxlength donde la API recorta: el largo lo valida el script con su mensaje
            foreach (var id in new[] { "eNombre", "eUbicacion", "eDescripcion" })
                Assert.DoesNotMatch("<(input|textarea)[^>]*id=\"" + id + "\"[^>]*maxlength", html);
            Assert.Contains("id=\"btnNoEliminar\"", html);
            // La nota de "Activa" no describe el Nombre de los demás catálogos: un nodo hidden referenciado por aria-describedby sí se
            // lee. El script la agrega a la descripción solo al editar ese estado
            Assert.DoesNotMatch("<input[^>]*id=\"eNombre\"[^>]*aria-describedby=\"[^\"]*notaActiva", html);
            // Lógica pura, fuente de ejemplo y ayudas antes del script de la pantalla (que no se llama Catalogos.js: chocaría en Windows)
            foreach (var previo in new[] { "Catalogos/catalogos", "Catalogos/fuenteCatalogos", "JefeArea/resolucion", "Solicitante/aviso" })
                Assert.Matches("<script src=\"[^\"]*/js/" + previo + "\\.js[^\"]*\"[\\s\\S]*<script src=\"[^\"]*/js/Catalogos/PantallaCatalogos\\.js", html);
        }

        [Fact]
        public async Task UnSuperAdminAbreUsuarios()
        {
            await using var web = new WebDePrueba(rolConSesion: Roles.SuperAdmin);
            using var cliente = web.Cliente();

            using var respuesta = await cliente.GetAsync("/Admin/Usuarios");
            var html = await respuesta.Content.ReadAsStringAsync();
            var texto = WebUtility.HtmlDecode(html);

            Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
            // Vista sin conectar (decisión de David): lo dice a la vista y no llama al proxy
            Assert.Contains("Vista de muestra: los cambios no se guardan.", texto);
            Assert.DoesNotContain("/Proxy/", html);
            // Filtros dentro de <search>; región del resultado presente y vacía desde el inicio
            Assert.Contains("<search", html);
            var avisoResultado = System.Text.RegularExpressions.Regex.Match(html, "<div[^>]*id=\"avisoResultado\"[^>]*>").Value;
            Assert.Contains("role=\"status\"", avisoResultado);
            Assert.DoesNotContain("d-none", avisoResultado);
            // Alta: correo de otra persona (sin autocompletar el del administrador) y contraseña nueva con botón para verla
            Assert.Matches("<input[^>]*id=\"uCorreo\"[^>]*type=\"email\"", html);
            Assert.Matches("<input[^>]*id=\"uContrasena\"[^>]*autocomplete=\"new-password\"", html);
            Assert.Matches("<button[^>]*id=\"btnVerContrasena\"[^>]*aria-pressed=\"false\"", html);
            // Un error sin campo (por ejemplo, el último administrador) recibe el foco: sin tabindex, focus() no hace nada (visto en el navegador)
            Assert.Matches("<div[^>]*id=\"errFormulario\"[^>]*role=\"alert\"[^>]*tabindex=\"-1\"", html);
            // Dar de baja: "No" comparte la caja del botón (un doble clic nunca confirma)
            Assert.Matches("<div class=\"Sol-Ranura\" id=\"ranuraBaja\">\\s*<button[^>]*id=\"btnNoBaja\"[^>]*class=\"[^\"]*Sol-Oculto[^\"]*\"[\\s\\S]*?id=\"btnDarDeBaja\"", html);
            // "Reactivar" vive en la misma ranura: tras reactivar, "Dar de baja" aparece en su caja (el script ignora el segundo clic)
            var ranura = System.Text.RegularExpressions.Regex.Match(html, "<div class=\"Sol-Ranura\" id=\"ranuraBaja\">[\\s\\S]*?</div>").Value;
            Assert.Contains("id=\"btnReactivar\"", ranura);
            // La burbuja de "Copiado" es una región viva fuera del botón
            Assert.Matches("</button>\\s*<span[^>]*id=\"copiado\"[^>]*role=\"status\"", html);
            // La contraseña temporal no es una región viva (<output> lo es): el lector no la dice en voz alta por su cuenta
            Assert.Matches("<code[^>]*id=\"textoContrasena\"", html);
            Assert.DoesNotContain("<output", html);
            // Sin maxlength en lo que la API recorta o mide: el navegador cortaría en silencio al pegar (y una contraseña pegada
            // quedaría distinta de la que la persona cree); el largo lo valida el script con el mensaje de la API
            foreach (var id in new[] { "uNombre", "uApellido", "uCorreo", "uContrasena", "motivoBaja" })
                Assert.DoesNotMatch("<(input|textarea)[^>]*id=\"" + id + "\"[^>]*maxlength", html);
            // Textos: los datos vuelven al ejemplo también al salir de la pantalla; la contraseña del alta no se vuelve a ver;
            // la etiqueta coincide con el mensaje de la API ("Escribe el apellido.")
            Assert.Contains("al recargar la página o al salir de esta pantalla", texto);
            Assert.Contains("Anótala o cópiala antes de guardar", texto);
            Assert.Matches("<label for=\"uApellido\">Apellido</label>", html);
            // Lógica pura, fuente de ejemplo y "una a la vez" antes del script de la pantalla. La pantalla NO se llama Usuarios.js:
            // en Windows chocaría con usuarios.js (los nombres de archivo no distinguen mayúsculas)
            foreach (var previo in new[] { "Usuarios/usuarios", "Usuarios/fuenteEjemplo", "JefeArea/resolucion", "Solicitante/aviso" })
                Assert.Matches("<script src=\"[^\"]*/js/" + previo + "\\.js[^\"]*\"[\\s\\S]*<script src=\"[^\"]*/js/Usuarios/PantallaUsuarios\\.js", html);
        }

        // La API también lo bloquearía con el JWT, pero la Web debe negar la pantalla antes
        [Theory]
        [InlineData("/Admin/Solicitudes")]
        [InlineData("/Admin/DashBoardPrincipal")]
        [InlineData("/Admin/Ordenes")]
        [InlineData("/Admin/Usuarios")]
        [InlineData("/Admin/Catalogos")]
        [InlineData("/Admin/Areas")]
        [InlineData("/Admin/Inventario")]
        [InlineData("/Admin/Compras")]
        [InlineData("/Admin/Reportes")]
        [InlineData("/Admin/Bitacora")]
        public async Task UnSolicitanteNoEntraALasPantallasDeAdmin(string ruta)
        {
            await using var web = new WebDePrueba(rolConSesion: Roles.Solicitante);
            using var cliente = web.Cliente();

            using var respuesta = await cliente.GetAsync(ruta);

            Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);
            // AccessDeniedPath de Program.cs: la cookie redirige (con URL absoluta) al login con ?ReturnUrl=...
            Assert.Equal("/Login/Index", respuesta.Headers.Location!.AbsolutePath);
        }

        // ---- Pantallas del jefe de área ----

        [Theory]
        [InlineData("/JefeArea/PorAprobar")]
        [InlineData("/JefeArea/Historial")]
        public async Task UnJefeDeAreaAbreSusPantallas(string ruta)
        {
            await using var web = new WebDePrueba(rolConSesion: Roles.JefeAreaSolicitante);
            using var cliente = web.Cliente();

            using var respuesta = await cliente.GetAsync(ruta);

            Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        }

        [Fact]
        public async Task UnJefeDeAreaAbrePorAprobarConSusControles()
        {
            await using var web = new WebDePrueba(rolConSesion: Roles.JefeAreaSolicitante);
            using var cliente = web.Cliente();

            using var respuesta = await cliente.GetAsync("/JefeArea/PorAprobar");
            var html = await respuesta.Content.ReadAsStringAsync();

            Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
            foreach (var id in new[] { "vistaPorAprobar", "resumenPendientes", "listaPorAprobar", "estadoLista", "avisoError", "avisoResultado",
                         "detalleVacio", "detalleContenido", "detFolio", "detSolicitante", "detLugar", "detDescripcion", "detEjecucion",
                         "detFecha", "btnVolverLista", "formRechazo", "motivo", "btnAprobar", "btnRechazar", "errMotivo" })
                Assert.Contains($"id=\"{id}\"", html);

            // El motivo es obligatorio y no pasa de 250 (RechazarSolicitudDto); su error se enlaza por data-error
            var motivo = System.Text.RegularExpressions.Regex.Match(html, "<textarea[^>]*id=\"motivo\"[^>]*>").Value;
            Assert.Contains("required", motivo);
            Assert.Contains("maxlength=\"250\"", motivo);
            Assert.Contains("data-error=\"errMotivo\"", motivo);
            Assert.Contains("tendrá que crear otra solicitud", html);

            // Lo que confirma cada acción ya está en la página (vacío) para que los lectores de pantalla lo anuncien al llenarlo
            var resultado = System.Text.RegularExpressions.Regex.Match(html, "<div[^>]*id=\"avisoResultado\"[^>]*>").Value;
            Assert.Contains("role=\"status\"", resultado);
            Assert.DoesNotContain("d-none", resultado);

            // Los scripts compartidos van antes que el de la pantalla
            foreach (var antes in new[] { "aviso", "paginacion", "avance", "formulario" })
                Assert.Matches($"<script src=\"[^\"]*/js/Solicitante/{antes}\\.js[^\"]*\"[\\s\\S]*<script src=\"[^\"]*/js/JefeArea/PorAprobar\\.js", html);
            Assert.Matches("<script src=\"[^\"]*/js/JefeArea/resolucion\\.js[^\"]*\"[\\s\\S]*<script src=\"[^\"]*/js/JefeArea/PorAprobar\\.js", html);
        }

        [Fact]
        public async Task UnJefeDeAreaAbreHistorialConSusFiltros()
        {
            await using var web = new WebDePrueba(rolConSesion: Roles.JefeAreaSolicitante);
            using var cliente = web.Cliente();

            using var respuesta = await cliente.GetAsync("/JefeArea/Historial");
            var html = await respuesta.Content.ReadAsStringAsync();

            Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
            Assert.Contains("<caption", html);
            // En trámite = Pendiente (aprobada, espera al departamento ejecutor); no hay filtro "Por aprobar": esas viven en su pantalla
            foreach (var estado in new[] { "", "Pendiente", "Aceptada", "Rechazada", "Cancelada" })
                Assert.Contains($"data-estado=\"{estado}\"", html);
            Assert.DoesNotContain("data-estado=\"PorAprobar\"", html);
            Assert.Contains("id=\"modalDetalle\"", html);
            // El aviso de "solicitud enviada" ya no vive aquí: al enviar, el jefe vuelve a su "Mis solicitudes"
            Assert.DoesNotContain("id=\"avisoCreada\"", html);

            // En modo tarjeta (display:block) la tabla pierde su semántica en lectores antiguos: los roles van explícitos
            Assert.Contains("<table role=\"table\"", html);
            Assert.Contains("role=\"columnheader\"", html);

            foreach (var antes in new[] { "aviso", "paginacion", "avance" })
                Assert.Matches($"<script src=\"[^\"]*/js/Solicitante/{antes}\\.js[^\"]*\"[\\s\\S]*<script src=\"[^\"]*/js/JefeArea/Historial\\.js", html);
        }

        [Theory]
        [InlineData("/Admin/Solicitudes")]
        [InlineData("/Solicitante/MisSolicitudes")]
        [InlineData("/Solicitante/NuevaSolicitud")]
        public async Task UnJefeDeAreaNoEntraAAdminNiALasPantallasDelSolicitante(string ruta)
        {
            await using var web = new WebDePrueba(rolConSesion: Roles.JefeAreaSolicitante);
            using var cliente = web.Cliente();

            using var respuesta = await cliente.GetAsync(ruta);

            Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);
            Assert.Equal("/Login/Index", respuesta.Headers.Location!.AbsolutePath);
        }

        [Theory]
        [InlineData("/JefeArea/PorAprobar")]
        [InlineData("/JefeArea/Historial")]
        [InlineData("/JefeArea/NuevaSolicitud")]
        public async Task UnSolicitanteNoEntraALasPantallasDelJefeDeArea(string ruta)
        {
            await using var web = new WebDePrueba(rolConSesion: Roles.Solicitante);
            using var cliente = web.Cliente();

            using var respuesta = await cliente.GetAsync(ruta);

            Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);
            Assert.Equal("/Login/Index", respuesta.Headers.Location!.AbsolutePath);
        }

        // ---- Pantallas del jefe de oficina ----

        [Theory]
        [InlineData("/JefeOficina/AsignarTecnico")]
        [InlineData("/JefeOficina/MiEquipo")]
        [InlineData("/JefeOficina/Terminadas")]
        public async Task UnJefeDeOficinaAbreSusPantallas(string ruta)
        {
            await using var web = new WebDePrueba(rolConSesion: Roles.JefeOficina);
            using var cliente = web.Cliente();

            using var respuesta = await cliente.GetAsync(ruta);

            Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        }

        [Fact]
        public async Task UnJefeDeOficinaAbreAsignarTecnicoConSusControles()
        {
            await using var web = new WebDePrueba(rolConSesion: Roles.JefeOficina);
            using var cliente = web.Cliente();

            using var respuesta = await cliente.GetAsync("/JefeOficina/AsignarTecnico");
            var html = await respuesta.Content.ReadAsStringAsync();

            Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
            foreach (var id in new[] { "vistaAsignar", "resumenOrdenes", "listaOrdenes", "estadoLista", "avisoError", "avisoResultado", "avisoTecnicos",
                         "detalleVacio", "detalleContenido", "btnVolverLista", "detTitulo", "detFolio", "detTrabajo", "detServicio", "detGestion",
                         "detPrioridad", "detLugar", "detSolicitante", "detDescripcion", "detTecnico", "detCargando", "detError", "formAsignar",
                         "listaTecnicos", "errTecnico", "sinTecnicos", "btnAsignar" })
                Assert.Contains($"id=\"{id}\"", html);

            // Dos filtros: el predeterminado (por asignar) y el de las que ya tienen técnico (para cambiarlo)
            Assert.Matches("data-estado=\"PorAsignar\"[^>]*aria-pressed=\"true\"", html);
            Assert.Contains("data-estado=\"Asignada\"", html);

            // Lo que confirma cada asignación ya está en la página (vacío) para que los lectores de pantalla lo anuncien al llenarlo
            var resultado = System.Text.RegularExpressions.Regex.Match(html, "<div[^>]*id=\"avisoResultado\"[^>]*>").Value;
            Assert.Contains("role=\"status\"", resultado);
            Assert.DoesNotContain("d-none", resultado);

            // Los scripts compartidos van antes que el de la pantalla
            foreach (var antes in new[] { "Solicitante/aviso", "Solicitante/avance", "JefeArea/resolucion", "JefeOficina/asignacion" })
                Assert.Matches($"<script src=\"[^\"]*/js/{antes}\\.js[^\"]*\"[\\s\\S]*<script src=\"[^\"]*/js/JefeOficina/AsignarTecnico\\.js", html);
        }

        [Fact]
        public async Task UnJefeDeOficinaAbreMiEquipoConSuTabla()
        {
            await using var web = new WebDePrueba(rolConSesion: Roles.JefeOficina);
            using var cliente = web.Cliente();

            using var respuesta = await cliente.GetAsync("/JefeOficina/MiEquipo");
            var html = await respuesta.Content.ReadAsStringAsync();

            Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
            foreach (var id in new[] { "vistaMiEquipo", "resumenEquipo", "tbodyEquipo", "estadoLista", "avisoError" })
                Assert.Contains($"id=\"{id}\"", html);
            Assert.Contains("<caption", html);
            // En modo tarjeta (display:block) la tabla pierde su semántica en lectores antiguos: los roles van explícitos
            Assert.Contains("<table role=\"table\"", html);
            Assert.Contains("role=\"columnheader\"", html);
            foreach (var antes in new[] { "Solicitante/aviso", "JefeOficina/asignacion" })
                Assert.Matches($"<script src=\"[^\"]*/js/{antes}\\.js[^\"]*\"[\\s\\S]*<script src=\"[^\"]*/js/JefeOficina/MiEquipo\\.js", html);
        }

        [Fact]
        public async Task UnJefeDeOficinaAbreTerminadasConSuTablaYSuDetalle()
        {
            await using var web = new WebDePrueba(rolConSesion: Roles.JefeOficina);
            using var cliente = web.Cliente();

            using var respuesta = await cliente.GetAsync("/JefeOficina/Terminadas");
            var html = await respuesta.Content.ReadAsStringAsync();

            Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
            foreach (var id in new[] { "vistaTerminadas", "tbodyTerminadas", "estadoLista", "avisoError", "paginacion", "paginacionTexto", "btnAnterior",
                         "btnSiguiente", "modalDetalle", "detFolio", "detCargando", "detError", "detDatos", "detTrabajo", "detRealizado", "detTecnico",
                         "detSolicitante", "detLugar", "detServicio", "detFechas" })
                Assert.Contains($"id=\"{id}\"", html);
            Assert.Contains("<caption", html);
            Assert.Contains("<table role=\"table\"", html);
            foreach (var antes in new[] { "Solicitante/aviso", "Solicitante/paginacion", "Solicitante/avance" })
                Assert.Matches($"<script src=\"[^\"]*/js/{antes}\\.js[^\"]*\"[\\s\\S]*<script src=\"[^\"]*/js/JefeOficina/Terminadas\\.js", html);
        }

        [Theory]
        [InlineData("/Admin/Solicitudes")]
        [InlineData("/Solicitante/MisSolicitudes")]
        [InlineData("/JefeArea/PorAprobar")]
        public async Task UnJefeDeOficinaNoEntraALasPantallasDeOtrosRoles(string ruta)
        {
            await using var web = new WebDePrueba(rolConSesion: Roles.JefeOficina);
            using var cliente = web.Cliente();

            using var respuesta = await cliente.GetAsync(ruta);

            Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);
            Assert.Equal("/Login/Index", respuesta.Headers.Location!.AbsolutePath);
        }

        // Todos los roles menos el jefe de oficina, con cada una de sus tres pantallas
        public static TheoryData<string, string> RolesYPantallasDelJefeDeOficina()
        {
            var datos = new TheoryData<string, string>();
            foreach (var rol in new[] { Roles.SuperAdmin, Roles.Tecnico, Roles.JefeEjecutor, Roles.Solicitante, Roles.JefeAreaSolicitante, Roles.SubdirAdmin, Roles.Finanzas })
                foreach (var ruta in new[] { "/JefeOficina/AsignarTecnico", "/JefeOficina/MiEquipo", "/JefeOficina/Terminadas" })
                    datos.Add(rol, ruta);
            return datos;
        }

        [Theory]
        [MemberData(nameof(RolesYPantallasDelJefeDeOficina))]
        public async Task LosDemasRolesNoEntranALasPantallasDelJefeDeOficina(string rol, string ruta)
        {
            await using var web = new WebDePrueba(rolConSesion: rol);
            using var cliente = web.Cliente();

            using var respuesta = await cliente.GetAsync(ruta);

            Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);
            Assert.Equal("/Login/Index", respuesta.Headers.Location!.AbsolutePath);
        }

        // ---- Pantallas del técnico ----

        [Fact]
        public async Task UnTecnicoAbreMisOrdenes()
        {
            await using var web = new WebDePrueba(rolConSesion: Roles.Tecnico);
            using var cliente = web.Cliente();

            using var respuesta = await cliente.GetAsync("/Tecnico/MisOrdenes");

            Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        }

        [Fact]
        public async Task UnTecnicoAbreMisOrdenesConSusControles()
        {
            await using var web = new WebDePrueba(rolConSesion: Roles.Tecnico);
            using var cliente = web.Cliente();

            using var respuesta = await cliente.GetAsync("/Tecnico/MisOrdenes");
            var html = await respuesta.Content.ReadAsStringAsync();

            Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
            foreach (var id in new[] { "vistaMisOrdenes", "resumenOrdenes", "listaOrdenes", "estadoLista", "avisoError", "avisoResultado", "detalleVacio",
                         "detalleContenido", "btnVolverLista", "detTitulo", "detFolio", "detEstado", "detCargando", "detError", "detTrabajo", "detServicio",
                         "detGestion", "detPrioridad", "detLugar", "detSolicitante", "detDescripcion",
                         "panelEmpezar", "btnEmpezar", "panelEspera", "textoEspera", "panelDictamenLeido", "leDescripcion", "leResolucion", "leCosto",
                         "leRefacciones", "leDias", "leFotos", "panelAutorizacion", "textoAutorizacion", "listaDecisiones", "panelDictamen",
                         "panelEjecucion", "panelInforme", "leTrabajoRealizado" })
                Assert.Contains($"id=\"{id}\"", html);

            // Lo que confirma cada acción ya está en la página (vacío) para que los lectores de pantalla lo anuncien al llenarlo
            var resultado = System.Text.RegularExpressions.Regex.Match(html, "<div[^>]*id=\"avisoResultado\"[^>]*>").Value;
            Assert.Contains("role=\"status\"", resultado);
            Assert.DoesNotContain("d-none", resultado);

            // Los scripts compartidos y los paneles van antes que el de la pantalla
            foreach (var antes in new[] { "Solicitante/aviso", "Solicitante/avance", "Solicitante/formulario", "JefeArea/resolucion", "Tecnico/trabajo",
                         "Tecnico/PanelDictamen", "Tecnico/PanelEjecucion" })
                Assert.Matches($"<script src=\"[^\"]*/js/{antes}\\.js[^\"]*\"[\\s\\S]*<script src=\"[^\"]*/js/Tecnico/MisOrdenes\\.js", html);
        }

        [Fact]
        public async Task UnTecnicoVeElFormularioDelDictamenConSusLimites()
        {
            await using var web = new WebDePrueba(rolConSesion: Roles.Tecnico);
            using var cliente = web.Cliente();

            using var respuesta = await cliente.GetAsync("/Tecnico/MisOrdenes");
            var html = await respuesta.Content.ReadAsStringAsync();

            Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
            foreach (var id in new[] { "formDictamen", "dicDescripcion", "grupoCompra", "dicCosto", "dicRefacciones", "dicDias", "dicFotos",
                         "listaFotosElegidas", "errDicFotos", "errDicFormulario", "btnDictamen" })
                Assert.Contains($"id=\"{id}\"", html);

            // Los límites de la API, repetidos en el navegador
            Assert.Matches("<textarea[^>]*id=\"dicDescripcion\"[^>]*maxlength=\"1000\"", html);
            Assert.Matches("<textarea[^>]*id=\"dicRefacciones\"[^>]*maxlength=\"500\"", html);
            var dias = System.Text.RegularExpressions.Regex.Match(html, "<input[^>]*id=\"dicDias\"[^>]*>").Value;
            Assert.Contains("min=\"1\"", dias);
            Assert.Contains("max=\"365\"", dias);
            var fotos = System.Text.RegularExpressions.Regex.Match(html, "<input[^>]*id=\"dicFotos\"[^>]*>").Value;
            Assert.Contains("accept=\"image/jpeg,image/png\"", fotos);
            Assert.Contains("multiple", fotos);
            Assert.Contains("de 1 a 6 fotos", html);

            // Las dos formas de resolverlo: sin compra (marcada) y con compra
            Assert.Matches("<input[^>]*name=\"dicCamino\"[^>]*value=\"sin\"[^>]*checked", html);
            Assert.Matches("<input[^>]*name=\"dicCamino\"[^>]*value=\"compra\"", html);
        }

        // Lee el cuerpo que el proxy reenvía a la API (dentro de la llamada: el flujo se cierra al terminar la petición)
        private sealed class ApiQueLeeElCuerpo : IApiService
        {
            public string? CuerpoRecibido;
            public string? ContentTypeRecibido;

            public async Task<HttpResponseMessage?> ReenviarAsync(HttpMethod metodo, string rutaApi, Stream? cuerpo, string? contentType, CancellationToken cancellationToken = default)
            {
                ContentTypeRecibido = contentType;
                if (cuerpo is not null)
                    using (var lector = new StreamReader(cuerpo, leaveOpen: true)) CuerpoRecibido = await lector.ReadToEndAsync(cancellationToken);
                return new HttpResponseMessage(HttpStatusCode.NoContent);
            }

            public Task<ApiResultado> GetAsync(string ruta, CancellationToken cancellationToken = default) => throw new NotSupportedException();
            public Task<ApiResultado> PostAsync(string ruta, object? cuerpo, CancellationToken cancellationToken = default) => throw new NotSupportedException();
            public Task<ApiResultado> PutAsync(string ruta, object? cuerpo, CancellationToken cancellationToken = default) => throw new NotSupportedException();
            public Task<ApiResultado> DeleteAsync(string ruta, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        }

        // Regresión: MVC leía el formulario multipart para llenar los proveedores de valores y la API recibía el cuerpo vacío
        // ("Unexpected end of Stream"): el dictamen con fotos no se podía enviar
        [Fact]
        public async Task ElProxyReenviaCompletoUnCuerpoMultipart()
        {
            var api = new ApiQueLeeElCuerpo();
            await using var web = new WebDePrueba(rolConSesion: Roles.Tecnico, api: api);
            using var cliente = web.Cliente();

            var pagina = await (await cliente.GetAsync("/Tecnico/MisOrdenes")).Content.ReadAsStringAsync();
            var token = System.Text.RegularExpressions.Regex.Match(pagina, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"").Groups[1].Value;
            Assert.NotEmpty(token);

            using var formulario = new MultipartFormDataContent
            {
                { new StringContent("capacitor dañado"), "descripcion" },
                { new ByteArrayContent([1, 2, 3]) { Headers = { ContentType = new("image/png") } }, "fotos", "a.png" }
            };
            using var peticion = new HttpRequestMessage(HttpMethod.Post, "/Proxy/Ordenes/8/Dictamen") { Content = formulario };
            peticion.Headers.Add("RequestVerificationToken", token);
            using var respuesta = await cliente.SendAsync(peticion);

            Assert.Equal(HttpStatusCode.NoContent, respuesta.StatusCode);
            Assert.StartsWith("multipart/form-data", api.ContentTypeRecibido);
            Assert.Contains("capacitor dañado", api.CuerpoRecibido);
            Assert.Contains("filename=a.png", api.CuerpoRecibido);
        }

        [Fact]
        public async Task UnTecnicoVeLosFormulariosDeEjecucionConSusLimites()
        {
            await using var web = new WebDePrueba(rolConSesion: Roles.Tecnico);
            using var cliente = web.Cliente();

            using var respuesta = await cliente.GetAsync("/Tecnico/MisOrdenes");
            var html = await respuesta.Content.ReadAsStringAsync();

            Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
            foreach (var id in new[] { "bloqueProceso", "formPausa", "pausaMotivo", "errPausa", "btnPausar", "formTerminar", "terTrabajo", "terMaterial",
                         "terCantidad", "btnAgregarMaterial", "listaMaterialesUsados", "errTerminar", "btnTerminar", "panelReanudar", "btnReanudar" })
                Assert.Contains($"id=\"{id}\"", html);

            // Los límites de la API, repetidos en el navegador
            Assert.Matches("<textarea[^>]*id=\"pausaMotivo\"[^>]*maxlength=\"500\"", html);
            Assert.Matches("<textarea[^>]*id=\"terTrabajo\"[^>]*maxlength=\"1000\"", html);
            var cantidad = System.Text.RegularExpressions.Regex.Match(html, "<input[^>]*id=\"terCantidad\"[^>]*>").Value;
            Assert.Contains("min=\"1\"", cantidad);
            Assert.Contains("step=\"1\"", cantidad);
        }

        [Theory]
        [InlineData("/Admin/Solicitudes")]
        [InlineData("/Solicitante/MisSolicitudes")]
        [InlineData("/JefeArea/PorAprobar")]
        [InlineData("/JefeOficina/AsignarTecnico")]
        [InlineData("/JefeOficina/Terminadas")]
        public async Task UnTecnicoNoEntraALasPantallasDeOtrosRoles(string ruta)
        {
            await using var web = new WebDePrueba(rolConSesion: Roles.Tecnico);
            using var cliente = web.Cliente();

            using var respuesta = await cliente.GetAsync(ruta);

            Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);
            Assert.Equal("/Login/Index", respuesta.Headers.Location!.AbsolutePath);
        }

        [Theory]
        [InlineData(Roles.SuperAdmin)]
        [InlineData(Roles.JefeEjecutor)]
        [InlineData(Roles.Solicitante)]
        [InlineData(Roles.JefeAreaSolicitante)]
        [InlineData(Roles.JefeOficina)]
        [InlineData(Roles.SubdirAdmin)]
        [InlineData(Roles.Finanzas)]
        public async Task LosDemasRolesNoEntranAMisOrdenes(string rol)
        {
            await using var web = new WebDePrueba(rolConSesion: rol);
            using var cliente = web.Cliente();

            using var respuesta = await cliente.GetAsync("/Tecnico/MisOrdenes");

            Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);
            Assert.Equal("/Login/Index", respuesta.Headers.Location!.AbsolutePath);
        }

        [Fact]
        public async Task UnTecnicoAbreMisHerramientasConSusControles()
        {
            await using var web = new WebDePrueba(rolConSesion: Roles.Tecnico);
            using var cliente = web.Cliente();

            using var respuesta = await cliente.GetAsync("/Tecnico/MisHerramientas");
            var html = await respuesta.Content.ReadAsStringAsync();

            Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
            foreach (var id in new[] { "vistaMisHerramientas", "avisoError", "avisoResultado", "tbodyPrestamos", "estadoLista", "paginacion",
                         "paginacionTexto", "btnAnterior", "btnSiguiente" })
                Assert.Contains($"id=\"{id}\"", html);
            foreach (var estado in new[] { "", "Solicitada", "Prestada", "Devuelta", "Rechazada", "Perdida", "Cobrada" })
                Assert.Contains($"data-estado=\"{estado}\"", html);
            Assert.Contains("<caption", html);
            Assert.Contains("<table role=\"table\"", html);
            foreach (var antes in new[] { "Solicitante/aviso", "Solicitante/paginacion", "JefeArea/resolucion", "Tecnico/herramientas" })
                Assert.Matches($"<script src=\"[^\"]*/js/{antes}\\.js[^\"]*\"[\\s\\S]*<script src=\"[^\"]*/js/Tecnico/MisHerramientas\\.js", html);
        }

        [Fact]
        public async Task UnTecnicoVeElModalParaPedirHerramienta()
        {
            await using var web = new WebDePrueba(rolConSesion: Roles.Tecnico);
            using var cliente = web.Cliente();

            using var respuesta = await cliente.GetAsync("/Tecnico/MisHerramientas");
            var html = await respuesta.Content.ReadAsStringAsync();

            Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
            foreach (var id in new[] { "btnPedir", "modalPedir", "modalPedirTitulo", "formPedir", "pedOrden", "pedHerramienta", "pedCantidad",
                         "pedDisponibles", "pedCargando", "errPedido", "btnEnviarPedido", "btnAgregarHerramienta", "pedLineas", "pedAnuncio" })
                Assert.Contains($"id=\"{id}\"", html);

            var cantidad = System.Text.RegularExpressions.Regex.Match(html, "<input[^>]*id=\"pedCantidad\"[^>]*>").Value;
            foreach (var atributo in new[] { "type=\"number\"", "min=\"1\"", "step=\"1\"" })
                Assert.Contains(atributo, cantidad);
            // Con la lista armada, un campo vacío de la línea en curso no debe bloquear el envío: solo la orden es obligatoria
            Assert.DoesNotContain("required", cantidad);
            Assert.DoesNotContain("required", System.Text.RegularExpressions.Regex.Match(html, "<select[^>]*id=\"pedHerramienta\"[^>]*>").Value);
            Assert.Contains("required", System.Text.RegularExpressions.Regex.Match(html, "<select[^>]*id=\"pedOrden\"[^>]*>").Value);

            // PedirHerramienta.js usa Resolucion.unaALaVez al cargar: sus dependencias van antes
            foreach (var antes in new[] { "Solicitante/aviso", "JefeArea/resolucion", "Tecnico/herramientas" })
                Assert.Matches($"<script src=\"[^\"]*/js/{antes}\\.js[^\"]*\"[\\s\\S]*<script src=\"[^\"]*/js/Tecnico/PedirHerramienta\\.js", html);
            Assert.Matches("<script src=\"[^\"]*/js/Tecnico/PedirHerramienta\\.js[^\"]*\"[\\s\\S]*<script src=\"[^\"]*/js/Tecnico/MisHerramientas\\.js", html);
        }

        [Theory]
        [InlineData(Roles.SuperAdmin)]
        [InlineData(Roles.JefeEjecutor)]
        [InlineData(Roles.Solicitante)]
        [InlineData(Roles.JefeAreaSolicitante)]
        [InlineData(Roles.JefeOficina)]
        [InlineData(Roles.SubdirAdmin)]
        [InlineData(Roles.Finanzas)]
        public async Task LosDemasRolesNoEntranAMisHerramientas(string rol)
        {
            await using var web = new WebDePrueba(rolConSesion: rol);
            using var cliente = web.Cliente();

            using var respuesta = await cliente.GetAsync("/Tecnico/MisHerramientas");

            Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);
            Assert.Equal("/Login/Index", respuesta.Headers.Location!.AbsolutePath);
        }

        // Terminadas del técnico es la vista del jefe de oficina con su propio subtítulo
        [Fact]
        public async Task UnTecnicoAbreTerminadasConSuTablaYSuSubtitulo()
        {
            await using var web = new WebDePrueba(rolConSesion: Roles.Tecnico);
            using var cliente = web.Cliente();

            using var respuesta = await cliente.GetAsync("/Tecnico/Terminadas");
            // Razor escapa las tildes del subtítulo (&#xF3;): se compara el texto que ve la persona
            var html = WebUtility.HtmlDecode(await respuesta.Content.ReadAsStringAsync());

            Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
            foreach (var id in new[] { "vistaTerminadas", "tbodyTerminadas", "modalDetalle" })
                Assert.Contains($"id=\"{id}\"", html);
            Assert.Contains("Tus órdenes cerradas", html);
            Assert.DoesNotContain("Las órdenes que el jefe ejecutor ya cerró", html);
            foreach (var antes in new[] { "Solicitante/aviso", "Solicitante/paginacion", "Solicitante/avance" })
                Assert.Matches($"<script src=\"[^\"]*/js/{antes}\\.js[^\"]*\"[\\s\\S]*<script src=\"[^\"]*/js/JefeOficina/Terminadas\\.js", html);
        }

        [Fact]
        public async Task UnJefeDeOficinaSigueViendoSuSubtituloEnTerminadas()
        {
            await using var web = new WebDePrueba(rolConSesion: Roles.JefeOficina);
            using var cliente = web.Cliente();

            using var respuesta = await cliente.GetAsync("/JefeOficina/Terminadas");
            var html = WebUtility.HtmlDecode(await respuesta.Content.ReadAsStringAsync());

            Assert.Contains("Las órdenes que el jefe ejecutor ya cerró", html);
            Assert.DoesNotContain("Tus órdenes cerradas", html);
        }

        [Theory]
        [InlineData(Roles.SuperAdmin)]
        [InlineData(Roles.JefeEjecutor)]
        [InlineData(Roles.Solicitante)]
        [InlineData(Roles.JefeAreaSolicitante)]
        [InlineData(Roles.JefeOficina)]
        [InlineData(Roles.SubdirAdmin)]
        [InlineData(Roles.Finanzas)]
        public async Task LosDemasRolesNoEntranATerminadasDelTecnico(string rol)
        {
            await using var web = new WebDePrueba(rolConSesion: rol);
            using var cliente = web.Cliente();

            using var respuesta = await cliente.GetAsync("/Tecnico/Terminadas");

            Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);
            Assert.Equal("/Login/Index", respuesta.Headers.Location!.AbsolutePath);
        }

        // Nueva solicitud es la pantalla del solicitante, compartida con todos los roles: al enviar, cada uno vuelve a su "Mis solicitudes"
        [Theory]
        [InlineData(Roles.JefeAreaSolicitante, "/JefeArea/NuevaSolicitud", "/JefeArea/MisSolicitudes")]
        [InlineData(Roles.Solicitante, "/Solicitante/NuevaSolicitud", "/Solicitante/MisSolicitudes")]
        public async Task NuevaSolicitudVuelveALaListaDeQuienLaUsa(string rol, string ruta, string destino)
        {
            await using var web = new WebDePrueba(rolConSesion: rol);
            using var cliente = web.Cliente();

            using var respuesta = await cliente.GetAsync(ruta);
            var html = await respuesta.Content.ReadAsStringAsync();

            Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
            Assert.Contains($"data-url-mis-solicitudes=\"{destino}\"", html);
            // "Cancelar" también vuelve a la lista de quien la usa (la del solicitante no la puede abrir el jefe)
            Assert.Matches($"<a[^>]*href=\"{destino}\"[^>]*>\\s*Cancelar", html);
        }

        // Un SUPER_ADMIN no tiene por qué ver las pantallas del solicitante
        [Fact]
        public async Task UnSuperAdminNoEntraAMisSolicitudes()
        {
            await using var web = new WebDePrueba(rolConSesion: Roles.SuperAdmin);
            using var cliente = web.Cliente();

            using var respuesta = await cliente.GetAsync("/Solicitante/MisSolicitudes");

            Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);
        }

        // ---------- Subdirector administrativo (vista sin conectar, con datos de ejemplo) ----------

        [Fact]
        public async Task UnSubdirectorAbrePorVistoBuenoConSusControles()
        {
            await using var web = new WebDePrueba(rolConSesion: Roles.SubdirAdmin);
            using var cliente = web.Cliente();

            using var respuesta = await cliente.GetAsync("/Subdirector/PorVistoBueno");
            var html = await respuesta.Content.ReadAsStringAsync();
            var texto = WebUtility.HtmlDecode(html);

            Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
            foreach (var id in new[] { "vistaVistoBueno", "franjaEjemplo", "resumenPendientes", "avisoError", "avisoResultado", "listaPendientes",
                         "estadoLista", "btnVolverLista", "detalleVacio", "detalleContenido", "detTitulo", "detNumero", "detUrgente", "detFolio",
                         "detSolicitante", "detArea", "detLugar", "detDescripcion", "detServicio", "detTrabajo", "panelDictamen", "dicTecnico",
                         "dicFecha", "dicDescripcion", "dicCosto", "dicRefacciones", "dicDias", "dicFotos", "panelExterna", "extProveedor",
                         "panelDecisiones", "listaDecisiones", "btnVistoBueno", "ranuraRechazo", "btnRechazar", "btnNoRechazar", "bloqueRechazo",
                         "formRechazo", "motivo", "ayudaRechazo", "contador", "errMotivo", "btnConfirmarRechazo", "detCargando" })
                Assert.Contains($"id=\"{id}\"", html);

            // Sin validación nativa: el envío pasa siempre por el script, que aplica la espera contra el doble clic antes de validar
            Assert.Matches("<form[^>]*id=\"formRechazo\"[^>]*novalidate", html);
            // "No rechazar" dice qué cierra (solo se ve con el bloque abierto)
            Assert.Matches("<button(?=[^>]*id=\"btnNoRechazar\")(?=[^>]*aria-controls=\"bloqueRechazo\")[^>]*aria-expanded=\"true\"", html);

            // Vista sin conectar (decisión de David): lo dice siempre y no llama al proxy
            Assert.Contains("Vista de muestra: los cambios no se guardan.", texto);
            Assert.Matches("<p[^>]*id=\"franjaEjemplo\"[^>]*role=\"note\"", html);
            FranjaDebajoDelEncabezado(html);
            Assert.DoesNotContain("/Proxy/", html);

            var avisoResultado = System.Text.RegularExpressions.Regex.Match(html, "<div[^>]*id=\"avisoResultado\"[^>]*>").Value;
            Assert.Contains("role=\"status\"", avisoResultado);
            Assert.DoesNotContain("d-none", avisoResultado);

            // "No rechazar" comparte la caja de "Rechazar" (un doble clic abre el motivo y nunca rechaza) y empieza oculto
            Assert.Matches("<div class=\"Sol-Ranura\" id=\"ranuraRechazo\">\\s*<button[^>]*id=\"btnRechazar\"[\\s\\S]*?<button(?=[^>]*id=\"btnNoRechazar\")[^>]*class=\"[^\"]*Sol-Oculto", html);
            // El bloque del motivo empieza oculto y "Sí, rechazar" está dentro, debajo del cuadro de texto
            Assert.Matches("<div[^>]*id=\"bloqueRechazo\"[^>]*hidden", html);
            Assert.Matches("id=\"motivo\"[\\s\\S]*id=\"btnConfirmarRechazo\"", html);
            // Sin maxlength: el navegador cortaría en silencio un motivo pegado; el largo lo valida el script con el texto de la API
            Assert.DoesNotMatch("<textarea[^>]*id=\"motivo\"[^>]*maxlength", html);

            foreach (var previo in new[] { "Solicitante/aviso", "JefeArea/resolucion", "Subdirector/vistoBueno", "Subdirector/fuenteSubdirector" })
                Assert.Matches("<script src=\"[^\"]*/js/" + previo + "\\.js[^\"]*\"[\\s\\S]*<script src=\"[^\"]*/js/Subdirector/PorVistoBueno\\.js", html);
        }

        [Theory]
        [InlineData(Roles.SuperAdmin)]
        [InlineData(Roles.Tecnico)]
        [InlineData(Roles.JefeEjecutor)]
        [InlineData(Roles.Solicitante)]
        [InlineData(Roles.JefeAreaSolicitante)]
        [InlineData(Roles.JefeOficina)]
        [InlineData(Roles.Finanzas)]
        public async Task LosDemasRolesNoEntranAPorVistoBueno(string rol)
        {
            await using var web = new WebDePrueba(rolConSesion: rol);
            using var cliente = web.Cliente();

            using var respuesta = await cliente.GetAsync("/Subdirector/PorVistoBueno");

            Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);
            Assert.Equal("/Login/Index", respuesta.Headers.Location!.AbsolutePath);
        }

        [Fact]
        public async Task ElJefeEjecutorAbrePorAceptarConSusControles()
        {
            await using var web = new WebDePrueba(rolConSesion: Roles.JefeEjecutor);
            using var cliente = web.Cliente();

            using var respuesta = await cliente.GetAsync("/Encargado/PorAceptar");
            var html = await respuesta.Content.ReadAsStringAsync();
            var texto = WebUtility.HtmlDecode(html);

            Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
            foreach (var id in new[] { "vistaPorAceptar", "franjaEjemplo", "avisoError", "avisoResultado", "tab-porAceptar", "tab-sinOrden", "listaSolicitudes",
                         "estadoLista", "detalleVacio", "detalleContenido", "detTitulo", "btnAceptar", "btnRechazar", "btnNoRechazar", "bloqueRechazo",
                         "formRechazo", "motivo", "btnCrearOrden", "modalOrden", "formOrden", "oServicio", "oTrabajo", "oGestion", "campoPrograma",
                         "oPrograma", "oPrioridad", "oTecnico", "campoTecnico", "campoProveedor", "oProveedor", "oContacto", "errOrden", "btnGuardarOrden" })
                Assert.Contains($"id=\"{id}\"", html);

            Assert.Contains("Vista de muestra: los cambios no se guardan.", texto);
            FranjaDebajoDelEncabezado(html);
            Assert.DoesNotContain("/Proxy/", html);
            Assert.Matches("<form[^>]*id=\"formOrden\"[^>]*novalidate", html);
            foreach (var id in new[] { "oTrabajo", "oProveedor", "oContacto", "motivo" })
                Assert.DoesNotMatch("<(input|textarea)[^>]*id=\"" + id + "\"[^>]*maxlength", html);
            var error = System.Text.RegularExpressions.Regex.Match(html, "<div[^>]*id=\"errOrden\"[^>]*>").Value;
            Assert.Contains("role=\"alert\"", error);
            Assert.Contains("tabindex=\"-1\"", error);
            foreach (var previo in new[] { "Solicitante/aviso", "JefeArea/resolucion", "Subdirector/vistoBueno", "Subdirector/fuenteSubdirector", "Encargado/encargado", "Encargado/fuenteEncargado" })
                Assert.Matches("<script src=\"[^\"]*/js/" + previo + "\\.js[^\"]*\"[\\s\\S]*<script src=\"[^\"]*/js/Encargado/PorAceptar\\.js", html);
        }

        [Theory]
        [InlineData("/Encargado/Autorizaciones", "vistaAutorizaciones", "Encargado/Autorizaciones")]
        [InlineData("/Encargado/PorCerrar", "vistaPorCerrar", "Encargado/PorCerrar")]
        public async Task ElJefeEjecutorAbreSusBandejasDeOrdenes(string ruta, string raiz, string script)
        {
            await using var web = new WebDePrueba(rolConSesion: Roles.JefeEjecutor);
            using var cliente = web.Cliente();

            using var respuesta = await cliente.GetAsync(ruta);
            var html = await respuesta.Content.ReadAsStringAsync();
            var texto = WebUtility.HtmlDecode(html);

            Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
            foreach (var id in new[] { raiz, "franjaEjemplo", "resumenPendientes", "avisoError", "avisoResultado", "listaOrdenes", "estadoLista",
                         "btnVolverLista", "detalleVacio", "detCargando", "detalleContenido", "detTitulo", "panelDictamen", "panelExterna",
                         "panelDecisiones", "accionesOrden", "bloqueAccion", "formAccion", "etiquetaAccion", "textoAccion", "errAccion",
                         "btnConfirmarAccion", "btnVolverAccion" })
                Assert.Contains($"id=\"{id}\"", html);
            Assert.Contains("Vista de muestra: los cambios no se guardan.", texto);
            FranjaDebajoDelEncabezado(html);
            Assert.DoesNotContain("/Proxy/", html);
            Assert.Matches("<form[^>]*id=\"formAccion\"[^>]*novalidate", html);
            Assert.DoesNotMatch("<textarea[^>]*id=\"textoAccion\"[^>]*maxlength", html);
            var error = System.Text.RegularExpressions.Regex.Match(html, "<div[^>]*id=\"errAccion\"[^>]*>").Value;
            Assert.Contains("role=\"alert\"", error);
            Assert.Contains("tabindex=\"-1\"", error);
            foreach (var previo in new[] { "Solicitante/aviso", "JefeArea/resolucion", "Subdirector/vistoBueno", "Subdirector/fuenteSubdirector", "Encargado/encargado", "Encargado/fuenteEncargado", "Encargado/bandeja" })
                Assert.Matches("<script src=\"[^\"]*/js/" + previo + "\\.js[^\"]*\"[\\s\\S]*<script src=\"[^\"]*/js/" + script + "\\.js", html);
        }

        [Fact]
        public async Task PorCerrarPideLaContrasenaSinGuardarlaYLoDice()
        {
            await using var web = new WebDePrueba(rolConSesion: Roles.JefeEjecutor);
            using var cliente = web.Cliente();

            using var respuesta = await cliente.GetAsync("/Encargado/PorCerrar");
            var html = await respuesta.Content.ReadAsStringAsync();
            var texto = WebUtility.HtmlDecode(html);

            // Campo de contraseña de verdad, sin valor precargado, y el aviso de que en la muestra no se revisa ni se guarda
            Assert.Matches("<input(?=[^>]*id=\"claveAccion\")(?=[^>]*type=\"password\")[^>]*autocomplete=\"current-password\"", html);
            Assert.DoesNotMatch("<input[^>]*id=\"claveAccion\"[^>]*value=", html);
            Assert.Contains("tu contraseña no se revisa ni se guarda", texto);
            foreach (var id in new[] { "panelCierre", "cieRealizado", "cieMateriales", "ciePrestamos", "cieAlerta" })
                Assert.Contains($"id=\"{id}\"", html);
        }

        [Fact]
        public async Task ElJefeEjecutorAbrePrestamosConSusPestanasYSuModal()
        {
            await using var web = new WebDePrueba(rolConSesion: Roles.JefeEjecutor);
            using var cliente = web.Cliente();

            using var respuesta = await cliente.GetAsync("/Encargado/Prestamos");
            var html = await respuesta.Content.ReadAsStringAsync();
            var texto = WebUtility.HtmlDecode(html);

            Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
            foreach (var id in new[] { "vistaPrestamos", "franjaEjemplo", "avisoError", "avisoResultado", "resumenPrestamos", "cuerpoPrestamos", "estadoTabla",
                         "modalPrestamo", "formPrestamo", "modalPrestamoTitulo", "pResumen", "campoCondicion", "pCondicion", "pTexto", "pEtiqueta",
                         "pMonto", "errPrestamo", "errPTexto", "btnConfirmarPrestamo" })
                Assert.Contains($"id=\"{id}\"", html);
            foreach (var pestana in new[] { "Solicitada", "Prestada", "Perdida" })
                Assert.Matches("<button[^>]*role=\"tab\"[^>]*data-estado=\"" + pestana + "\"", html);
            Assert.Contains("Vista de muestra: los cambios no se guardan.", texto);
            FranjaDebajoDelEncabezado(html);
            Assert.DoesNotContain("/Proxy/", html);
            Assert.Matches("<form[^>]*id=\"formPrestamo\"[^>]*novalidate", html);
            Assert.DoesNotMatch("<textarea[^>]*id=\"pTexto\"[^>]*maxlength", html);
            var error = System.Text.RegularExpressions.Regex.Match(html, "<div[^>]*id=\"errPrestamo\"[^>]*>").Value;
            Assert.Contains("role=\"alert\"", error);
            Assert.Contains("tabindex=\"-1\"", error);
            foreach (var previo in new[] { "Solicitante/aviso", "JefeArea/resolucion", "Subdirector/vistoBueno", "Encargado/encargado", "Encargado/fuenteEncargado" })
                Assert.Matches("<script src=\"[^\"]*/js/" + previo + "\\.js[^\"]*\"[\\s\\S]*<script src=\"[^\"]*/js/Encargado/Prestamos\\.js", html);
        }

        [Fact]
        public async Task LasAutorizacionesTienenSusDosPestanas()
        {
            await using var web = new WebDePrueba(rolConSesion: Roles.JefeEjecutor);
            using var cliente = web.Cliente();

            using var respuesta = await cliente.GetAsync("/Encargado/Autorizaciones");
            var html = await respuesta.Content.ReadAsStringAsync();

            Assert.Matches("<button[^>]*role=\"tab\"[^>]*data-pestana=\"porValidar\"[^>]*aria-selected=\"true\"", html);
            Assert.Matches("<button[^>]*role=\"tab\"[^>]*data-pestana=\"rechazadas\"[^>]*aria-selected=\"false\"", html);
        }

        [Theory]
        [InlineData("/Encargado/AsignarTecnico", "vistaAsignar")]
        [InlineData("/Encargado/Compras", "vistaCompras")]
        [InlineData("/Encargado/Reportes", "vistaReportes")]
        public async Task ElJefeEjecutorAbreLasPantallasCompartidas(string ruta, string raiz)
        {
            await using var web = new WebDePrueba(rolConSesion: Roles.JefeEjecutor);
            using var cliente = web.Cliente();

            using var respuesta = await cliente.GetAsync(ruta);
            var html = await respuesta.Content.ReadAsStringAsync();

            Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
            Assert.Contains($"id=\"{raiz}\"", html);
        }

        [Theory]
        [InlineData("/Admin/DashBoardPrincipal")]
        [InlineData("/Admin/Usuarios")]
        [InlineData("/Admin/Inventario")]
        [InlineData("/Admin/Bitacora")]
        [InlineData("/Admin/Compras")]
        [InlineData("/JefeOficina/AsignarTecnico")]
        [InlineData("/Finanzas/PorAutorizar")]
        [InlineData("/Subdirector/PorVistoBueno")]
        public async Task ElJefeEjecutorNoEntraALasPantallasDeOtrosRoles(string ruta)
        {
            await using var web = new WebDePrueba(rolConSesion: Roles.JefeEjecutor);
            using var cliente = web.Cliente();

            using var respuesta = await cliente.GetAsync(ruta);

            Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);
            Assert.Equal("/Login/Index", respuesta.Headers.Location!.AbsolutePath);
        }

        public static TheoryData<string, string> RolesYPantallasDelJefeEjecutor()
        {
            var datos = new TheoryData<string, string>();
            foreach (var rol in new[] { Roles.SuperAdmin, Roles.Tecnico, Roles.Solicitante, Roles.JefeAreaSolicitante, Roles.JefeOficina, Roles.SubdirAdmin, Roles.Finanzas })
                foreach (var ruta in new[] { "/Encargado/PorAceptar", "/Encargado/Autorizaciones", "/Encargado/PorCerrar", "/Encargado/Prestamos",
                             "/Encargado/AsignarTecnico", "/Encargado/Compras", "/Encargado/Reportes" })
                    datos.Add(rol, ruta);
            return datos;
        }

        [Theory]
        [MemberData(nameof(RolesYPantallasDelJefeEjecutor))]
        public async Task LosDemasRolesNoEntranALasPantallasDelJefeEjecutor(string rol, string ruta)
        {
            await using var web = new WebDePrueba(rolConSesion: rol);
            using var cliente = web.Cliente();

            using var respuesta = await cliente.GetAsync(ruta);

            Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);
            Assert.Equal("/Login/Index", respuesta.Headers.Location!.AbsolutePath);
        }

        [Fact]
        public async Task UnoDeFinanzasAbrePorAutorizarConSusControles()
        {
            await using var web = new WebDePrueba(rolConSesion: Roles.Finanzas);
            using var cliente = web.Cliente();

            using var respuesta = await cliente.GetAsync("/Finanzas/PorAutorizar");
            var html = await respuesta.Content.ReadAsStringAsync();
            var texto = WebUtility.HtmlDecode(html);

            Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
            foreach (var id in new[] { "vistaPorAutorizar", "franjaEjemplo", "resumenPendientes", "avisoError", "avisoResultado", "listaPendientes",
                         "estadoLista", "btnVolverLista", "detalleVacio", "detalleContenido", "detTitulo", "panelDictamen", "dicCosto", "panelExterna",
                         "panelDecisiones", "formAutorizar", "aPartida", "aMonto", "aDiferencia", "campoMotivo", "aMotivo", "aCotizacion", "errAutorizar",
                         "btnAutorizar", "ranuraRechazo", "btnRechazar", "btnNoRechazar", "bloqueRechazo", "formRechazo", "motivo", "btnConfirmarRechazo" })
                Assert.Contains($"id=\"{id}\"", html);

            Assert.Contains("Vista de muestra: los cambios no se guardan.", texto);
            FranjaDebajoDelEncabezado(html);
            Assert.DoesNotContain("/Proxy/", html);
            Assert.Matches("<form[^>]*id=\"formAutorizar\"[^>]*novalidate", html);
            // La cotización: solo PDF, JPG o PNG; la partida con teclado numérico; sin maxlength en lo que la API recorta
            Assert.Matches("<input(?=[^>]*id=\"aCotizacion\")(?=[^>]*type=\"file\")[^>]*accept=\"[^\"]*application/pdf", html);
            Assert.Matches("<input(?=[^>]*id=\"aPartida\")[^>]*inputmode=\"numeric\"", html);
            Assert.DoesNotMatch("<textarea[^>]*id=\"aMotivo\"[^>]*maxlength", html);
            var error = System.Text.RegularExpressions.Regex.Match(html, "<div[^>]*id=\"errAutorizar\"[^>]*>").Value;
            Assert.Contains("role=\"alert\"", error);
            Assert.Contains("tabindex=\"-1\"", error);

            foreach (var previo in new[] { "Solicitante/aviso", "JefeArea/resolucion", "Subdirector/vistoBueno", "Subdirector/fuenteSubdirector", "Finanzas/autorizacionGasto", "Finanzas/fuenteFinanzas" })
                Assert.Matches("<script src=\"[^\"]*/js/" + previo + "\\.js[^\"]*\"[\\s\\S]*<script src=\"[^\"]*/js/Finanzas/PorAutorizar\\.js", html);
        }

        [Fact]
        public async Task UnoDeFinanzasAbreSuHistorial()
        {
            await using var web = new WebDePrueba(rolConSesion: Roles.Finanzas);
            using var cliente = web.Cliente();

            using var respuesta = await cliente.GetAsync("/Finanzas/Historial");
            var html = await respuesta.Content.ReadAsStringAsync();

            Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
            Assert.Contains("Vista de muestra: los cambios no se guardan.", WebUtility.HtmlDecode(html));
            FranjaDebajoDelEncabezado(html);
            foreach (var id in new[] { "vistaHistorialFinanzas", "franjaEjemplo", "avisoError", "buscarPartida", "ordenHistorial", "tbodyHistorial", "estadoLista", "totalAutorizado" })
                Assert.Contains($"id=\"{id}\"", html);
            Assert.Matches("data-filtro=\"\"[^>]*aria-pressed=\"true\"", html);
            Assert.Contains("data-filtro=\"Aprobada\"", html);
            Assert.Contains("data-filtro=\"Rechazada\"", html);
            Assert.DoesNotContain("/Proxy/", html);
            Assert.Matches("<[^>]*id=\"totalAutorizado\"[^>]*role=\"status\"", html);
        }

        public static TheoryData<string, string> RolesYPantallasDeFinanzas()
        {
            var datos = new TheoryData<string, string>();
            foreach (var rol in new[] { Roles.SuperAdmin, Roles.Tecnico, Roles.JefeEjecutor, Roles.Solicitante, Roles.JefeAreaSolicitante, Roles.JefeOficina, Roles.SubdirAdmin })
                foreach (var ruta in new[] { "/Finanzas/PorAutorizar", "/Finanzas/Historial" })
                    datos.Add(rol, ruta);
            return datos;
        }

        [Theory]
        [MemberData(nameof(RolesYPantallasDeFinanzas))]
        public async Task LosDemasRolesNoEntranALasPantallasDeFinanzas(string rol, string ruta)
        {
            await using var web = new WebDePrueba(rolConSesion: rol);
            using var cliente = web.Cliente();

            using var respuesta = await cliente.GetAsync(ruta);

            Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);
            Assert.Equal("/Login/Index", respuesta.Headers.Location!.AbsolutePath);
        }

        [Theory]
        [InlineData("/Admin/DashBoardPrincipal")]
        [InlineData("/Admin/Reportes")]
        [InlineData("/Subdirector/PorVistoBueno")]
        [InlineData("/JefeOficina/AsignarTecnico")]
        [InlineData("/Tecnico/MisOrdenes")]
        [InlineData("/Solicitante/MisSolicitudes")]
        [InlineData("/JefeArea/PorAprobar")]
        public async Task FinanzasNoEntraALasPantallasDeOtrosRoles(string ruta)
        {
            await using var web = new WebDePrueba(rolConSesion: Roles.Finanzas);
            using var cliente = web.Cliente();

            using var respuesta = await cliente.GetAsync(ruta);

            Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);
            Assert.Equal("/Login/Index", respuesta.Headers.Location!.AbsolutePath);
        }

        [Fact]
        public async Task UnSubdirectorAbreElHistorialConSuTabla()
        {
            await using var web = new WebDePrueba(rolConSesion: Roles.SubdirAdmin);
            using var cliente = web.Cliente();

            using var respuesta = await cliente.GetAsync("/Subdirector/Historial");
            var html = await respuesta.Content.ReadAsStringAsync();
            var texto = WebUtility.HtmlDecode(html);

            Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
            foreach (var id in new[] { "vistaHistorialSD", "franjaEjemplo", "ordenHistorial", "avisoError", "tbodyHistorial",
                         "estadoLista", "paginacion", "paginacionTexto", "btnAnterior", "btnSiguiente", "modalDetalle", "modalDetalleTitulo",
                         "detNumero", "detCargando", "detError", "detDatos", "detDictamen", "detExterna", "detDecisiones", "detGasto", "btnCotizacion" })
                Assert.Contains($"id=\"{id}\"", html);

            Assert.Contains("Vista de muestra: los cambios no se guardan.", texto);
            FranjaDebajoDelEncabezado(html);
            Assert.DoesNotContain("/Proxy/", html);
            // Tres filtros; "Todas" es el predeterminado
            Assert.Matches("data-filtro=\"\"[^>]*aria-pressed=\"true\"", html);
            Assert.Contains("data-filtro=\"Aprobada\"", html);
            Assert.Contains("data-filtro=\"Rechazada\"", html);
            // La tabla se puede recorrer con teclado cuando se desborda
            Assert.Matches("<div class=\"Sol-Tabla\"[^>]*tabindex=\"0\"[^>]*role=\"region\"|<div class=\"Sol-Tabla\"[^>]*role=\"region\"[^>]*tabindex=\"0\"", html);
            // El único aviso de esta pantalla (la cotización) vive dentro del modal: no queda una región de avisos sin uso
            Assert.DoesNotContain("id=\"avisoResultado\"", html);
            Assert.Matches("<p[^>]*id=\"detAviso\"[^>]*role=\"status\"", html);

            foreach (var previo in new[] { "Solicitante/aviso", "Solicitante/paginacion", "Subdirector/vistoBueno", "Subdirector/fuenteSubdirector" })
                Assert.Matches("<script src=\"[^\"]*/js/" + previo + "\\.js[^\"]*\"[\\s\\S]*<script src=\"[^\"]*/js/Subdirector/Historial\\.js", html);
        }

        [Theory]
        [InlineData(Roles.SuperAdmin)]
        [InlineData(Roles.Tecnico)]
        [InlineData(Roles.JefeEjecutor)]
        [InlineData(Roles.Solicitante)]
        [InlineData(Roles.JefeAreaSolicitante)]
        [InlineData(Roles.JefeOficina)]
        [InlineData(Roles.Finanzas)]
        public async Task LosDemasRolesNoEntranAlHistorialDelSubdirector(string rol)
        {
            await using var web = new WebDePrueba(rolConSesion: rol);
            using var cliente = web.Cliente();

            using var respuesta = await cliente.GetAsync("/Subdirector/Historial");

            Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);
            Assert.Equal("/Login/Index", respuesta.Headers.Location!.AbsolutePath);
        }
    }
}
