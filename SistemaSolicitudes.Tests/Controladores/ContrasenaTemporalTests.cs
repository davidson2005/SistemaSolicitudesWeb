using Microsoft.AspNetCore.Http;
using SolicitudesApiWeb;

namespace SistemaSolicitudes.Tests.Controladores
{
    // Con una contraseña temporal lo único permitido es cambiarla (RF-025)
    public class ContrasenaTemporalTests
    {
        private static async Task<(int Estado, bool SiguioElCamino)> Llamar(string metodo, string ruta, bool temporal)
        {
            var siguio = false;
            var middleware = new ContrasenaTemporal(_ => { siguio = true; return Task.CompletedTask; });
            var contexto = new DefaultHttpContext();
            contexto.Request.Method = metodo;
            contexto.Request.Path = ruta;
            contexto.Response.Body = new MemoryStream();
            if (temporal) contexto.Items[ContrasenaTemporal.ClaveEnLaPeticion] = true;

            await middleware.InvokeAsync(contexto);

            return (contexto.Response.StatusCode, siguio);
        }

        [Fact]
        public async Task ConContrasenaTemporalSoloPasaElCambioDeContrasena()
        {
            Assert.Equal((200, true), await Llamar("PUT", "/api/Cuenta/Contrasena", temporal: true));
            Assert.Equal((200, true), await Llamar("PUT", "/api/cuenta/contrasena/", temporal: true));
        }

        [Theory]
        [InlineData("GET", "/api/Cuenta/Contrasena")]
        [InlineData("POST", "/api/Cuenta/Contrasena")]
        [InlineData("GET", "/api/Ordenes")]
        [InlineData("PUT", "/api/Usuarios/1/Contrasena")]
        [InlineData("PUT", "/api/Cuenta/Contrasena/otra")]
        public async Task ConContrasenaTemporalTodoLoDemasEsProhibido(string metodo, string ruta)
        {
            Assert.Equal((403, false), await Llamar(metodo, ruta, temporal: true));
        }

        [Fact]
        public async Task SinContrasenaTemporalTodoPasa()
        {
            Assert.Equal((200, true), await Llamar("GET", "/api/Ordenes", temporal: false));
        }
    }
}
