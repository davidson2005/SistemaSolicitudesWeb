using System.ComponentModel.DataAnnotations;
using System.Net;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using SistemaSolicitudesWeb.Controllers.Cuenta;
using SistemaSolicitudesWeb.Services.Api;
using SistemaSolicitudesWeb.ViewModels.CuentaViewModels;

namespace SistemaSolicitudes.Tests.Web
{
    // Cambiar contraseña (voluntario o temporal) y recuperarla sin sesión
    public class CuentaYRecuperacionTests
    {
        private static ControllerContext Contexto() => new() { HttpContext = new DefaultHttpContext() };

        private static CuentaController CrearCuenta(ApiServiceDePrueba api, LoginServiceDePrueba login) =>
            new(api, login) { ControllerContext = Contexto() };

        private static RecuperacionController CrearRecuperacion(ApiServiceDePrueba api) =>
            new(api) { ControllerContext = Contexto() };

        private static CambiarContrasenaViewModel Cambio(string nueva = "NuevaSegura1", string? confirmacion = null) =>
            new() { ContrasenaActual = "Actual123", ContrasenaNueva = nueva, Confirmacion = confirmacion ?? nueva };

        private static IList<ValidationResult> Validar(object modelo)
        {
            var errores = new List<ValidationResult>();
            Validator.TryValidateObject(modelo, new ValidationContext(modelo), errores, validateAllProperties: true);
            return errores;
        }

        private static string[] Mensajes(Controller controlador) =>
            controlador.ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage).ToArray();

        // ---- Reglas del formulario: la API vuelve a validar, pero aquí se evita la llamada ----

        [Fact]
        public void LaContrasenaNuevaAceptaDe8A256Caracteres()
        {
            Assert.Empty(Validar(Cambio(new string('a', 8))));
            Assert.Empty(Validar(Cambio(new string('a', 256))));
        }

        [Theory]
        [InlineData(7)]
        [InlineData(257)]
        public void LaContrasenaNuevaFueraDeRangoSeRechaza(int largo)
        {
            Assert.NotEmpty(Validar(Cambio(new string('a', largo))));
        }

        [Fact]
        public void UnaConfirmacionDistintaSeRechaza()
        {
            Assert.NotEmpty(Validar(Cambio("NuevaSegura1", "OtraDistinta1")));
        }

        // ---- Cuenta/CambiarContraseña ----

        [Fact]
        public async Task ConUnModeloInvalidoNoSeLlamaALaApi()
        {
            var api = new ApiServiceDePrueba();
            var controlador = CrearCuenta(api, new LoginServiceDePrueba());
            controlador.ModelState.AddModelError("Confirmacion", "No coincide.");

            var resultado = await controlador.CambiarContraseña(Cambio(), CancellationToken.None);

            Assert.Empty(api.Llamadas);
            // Las contraseñas escritas no vuelven a la vista
            var vista = Assert.IsType<ViewResult>(resultado);
            Assert.Equal(string.Empty, Assert.IsType<CambiarContrasenaViewModel>(vista.Model).ContrasenaNueva);
        }

        [Fact]
        public async Task SiLaApiAcepta_CierraLaSesionYPideEntrarDeNuevo()
        {
            var api = new ApiServiceDePrueba { Resultado = ApiResultado.Respuesta(HttpStatusCode.NoContent, string.Empty) };
            var login = new LoginServiceDePrueba();
            var controlador = CrearCuenta(api, login);

            var resultado = await controlador.CambiarContraseña(Cambio(), CancellationToken.None);

            var llamada = Assert.Single(api.Llamadas);
            Assert.Equal(("PUT", "api/Cuenta/Contrasena"), (llamada.Metodo, llamada.Ruta));
            Assert.Equal(1, login.SesionesCerradas);
            var redireccion = Assert.IsType<RedirectToActionResult>(resultado);
            Assert.Equal(("Index", "Login"), (redireccion.ActionName, redireccion.ControllerName));
            Assert.Equal(true, redireccion.RouteValues!["contrasenaCambiada"]);
        }

        [Fact]
        public async Task SiLaApiRechazaLaContrasenaActual_MuestraSuMensajeYNoCierraLaSesion()
        {
            var api = new ApiServiceDePrueba { Resultado = ApiResultado.Respuesta(HttpStatusCode.BadRequest, "{\"mensaje\":\"La contraseña actual es incorrecta.\"}") };
            var login = new LoginServiceDePrueba();
            var controlador = CrearCuenta(api, login);

            var resultado = await controlador.CambiarContraseña(Cambio(), CancellationToken.None);

            Assert.IsType<ViewResult>(resultado);
            Assert.Contains("La contraseña actual es incorrecta.", Mensajes(controlador));
            Assert.Equal(0, login.SesionesCerradas);
        }

        [Fact]
        public async Task SinConexionMuestraUnAvisoNoUnaExcepcion()
        {
            var api = new ApiServiceDePrueba { Resultado = ApiResultado.ErrorConexion() };
            var controlador = CrearCuenta(api, new LoginServiceDePrueba());

            var resultado = await controlador.CambiarContraseña(Cambio(), CancellationToken.None);

            Assert.IsType<ViewResult>(resultado);
            Assert.Contains("Sin conexión con el servidor, intenta más tarde.", Mensajes(controlador));
        }

        [Fact]
        public async Task SiElTokenVencioSeVuelveAEntrar()
        {
            var api = new ApiServiceDePrueba { Resultado = ApiResultado.Respuesta(HttpStatusCode.Unauthorized, string.Empty) };
            var login = new LoginServiceDePrueba();
            var controlador = CrearCuenta(api, login);

            var resultado = await controlador.CambiarContraseña(Cambio(), CancellationToken.None);

            Assert.Equal(1, login.SesionesCerradas);
            Assert.Equal("Index", Assert.IsType<RedirectToActionResult>(resultado).ActionName);
        }

        // ---- Recuperacion/RecuperarContraseña: el mismo aviso exista o no el correo ----

        [Fact]
        public async Task LaSolicitudDeRecuperacionAvisaLoMismoSiLaApiAcepta()
        {
            var api = new ApiServiceDePrueba { Resultado = ApiResultado.Respuesta(HttpStatusCode.NoContent, string.Empty) };
            var controlador = CrearRecuperacion(api);

            var resultado = await controlador.RecuperarContraseña(new RecuperarContrasenaViewModel { Correo = "ana@campeche.tecnm.mx" }, CancellationToken.None);

            Assert.IsType<ViewResult>(resultado);
            Assert.NotNull(controlador.ViewData["Aviso"]);
            Assert.Equal(("POST", "api/Recuperacion/Solicitud"), (api.Llamadas[0].Metodo, api.Llamadas[0].Ruta));
        }

        [Fact]
        public async Task ElLimiteDeLaApiSeMuestraConSuMensaje()
        {
            var api = new ApiServiceDePrueba { Resultado = ApiResultado.Respuesta(HttpStatusCode.TooManyRequests, "{\"mensaje\":\"Demasiadas solicitudes.\"}") };
            var controlador = CrearRecuperacion(api);

            await controlador.RecuperarContraseña(new RecuperarContrasenaViewModel { Correo = "ana@campeche.tecnm.mx" }, CancellationToken.None);

            Assert.Contains("Demasiadas solicitudes.", Mensajes(controlador));
            Assert.Null(controlador.ViewData["Aviso"]);
        }

        // Un error interno de la API no se explica: podría delatar si la cuenta existe
        [Fact]
        public async Task UnErrorInternoNoRepiteElMensajeDeLaApi()
        {
            var api = new ApiServiceDePrueba { Resultado = ApiResultado.Respuesta(HttpStatusCode.InternalServerError, "{\"mensaje\":\"detalle interno\"}") };
            var controlador = CrearRecuperacion(api);

            await controlador.RecuperarContraseña(new RecuperarContrasenaViewModel { Correo = "ana@campeche.tecnm.mx" }, CancellationToken.None);

            Assert.DoesNotContain("detalle interno", Mensajes(controlador));
            Assert.NotEmpty(Mensajes(controlador));
        }

        [Fact]
        public async Task SinConexionLaRecuperacionAvisaSinExcepcion()
        {
            var controlador = CrearRecuperacion(new ApiServiceDePrueba { Resultado = ApiResultado.ErrorConexion() });

            await controlador.RecuperarContraseña(new RecuperarContrasenaViewModel { Correo = "ana@campeche.tecnm.mx" }, CancellationToken.None);

            Assert.Contains("Sin conexión con el servidor, intenta más tarde.", Mensajes(controlador));
        }

        [Fact]
        public void LaPantallaDeRecuperacionMuestraElAvisoDeDemasiadosIntentos()
        {
            var controlador = CrearRecuperacion(new ApiServiceDePrueba());

            controlador.RecuperarContraseña(demasiadosIntentos: true);

            Assert.NotEmpty(Mensajes(controlador));
        }

        // ---- Recuperacion/Restablecer: el token no debe quedar en caché ni en el Referer ----

        [Fact]
        public void RestablecerNoSeGuardaEnCacheNiMandaReferer()
        {
            var controlador = CrearRecuperacion(new ApiServiceDePrueba());

            controlador.Restablecer();

            var cabeceras = controlador.Response.Headers;
            Assert.Equal("no-store", cabeceras.CacheControl.ToString());
            Assert.Equal("no-referrer", cabeceras["Referrer-Policy"].ToString());
        }

        [Fact]
        public async Task RestablecerReenviaElTokenEnElCuerpoYDevuelve204()
        {
            var api = new ApiServiceDePrueba { Resultado = ApiResultado.Respuesta(HttpStatusCode.NoContent, string.Empty) };
            var controlador = CrearRecuperacion(api);

            var resultado = await controlador.RestablecerContrasena(
                new RestablecerContrasenaPeticion { Token = "abc123", ContrasenaNueva = "NuevaSegura1" }, CancellationToken.None);

            Assert.IsType<NoContentResult>(resultado);
            var llamada = Assert.Single(api.Llamadas);
            Assert.Equal("api/Recuperacion/Contrasena", llamada.Ruta);
            Assert.DoesNotContain("abc123", llamada.Ruta);
        }

        [Fact]
        public async Task RestablecerSinCuerpoOConDatosInvalidosDa400SinLlamarALaApi()
        {
            var api = new ApiServiceDePrueba();
            var controlador = CrearRecuperacion(api);

            Assert.IsType<BadRequestObjectResult>(await controlador.RestablecerContrasena(null, CancellationToken.None));

            controlador.ModelState.AddModelError("ContrasenaNueva", "Muy corta.");
            Assert.IsType<BadRequestObjectResult>(await controlador.RestablecerContrasena(
                new RestablecerContrasenaPeticion { Token = "abc123", ContrasenaNueva = "corta" }, CancellationToken.None));

            Assert.Empty(api.Llamadas);
        }

        [Fact]
        public async Task RestablecerConUnEnlaceVencidoMuestraElMensajeDeLaApi()
        {
            var api = new ApiServiceDePrueba { Resultado = ApiResultado.Respuesta(HttpStatusCode.BadRequest, "{\"mensaje\":\"El enlace no es válido o ya venció. Pide uno nuevo.\"}") };
            var controlador = CrearRecuperacion(api);

            var resultado = await controlador.RestablecerContrasena(
                new RestablecerContrasenaPeticion { Token = "viejo", ContrasenaNueva = "NuevaSegura1" }, CancellationToken.None);

            var objeto = Assert.IsType<ObjectResult>(resultado);
            Assert.Equal(400, objeto.StatusCode);
            Assert.Equal("El enlace no es válido o ya venció. Pide uno nuevo.", objeto.Value!.GetType().GetProperty("mensaje")!.GetValue(objeto.Value));
        }
    }
}
