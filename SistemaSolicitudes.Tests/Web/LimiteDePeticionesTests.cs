using Microsoft.AspNetCore.Http;
using SistemaSolicitudesWeb.Middleware;

namespace SistemaSolicitudes.Tests.Web
{
    // A dónde vuelve quien pasó el límite de peticiones; con "ñ" sin codificar en Location, Kestrel responde 500
    public class LimiteDePeticionesTests
    {
        [Theory]
        [InlineData("/Recuperacion/RecuperarContraseña")]
        [InlineData("/recuperacion/restablecercontrasena")]
        public void LaRecuperacionVuelveASiMisma(string ruta)
        {
            Assert.Equal("/Recuperacion/RecuperarContrase%C3%B1a?demasiadosIntentos=true", LimiteDePeticiones.DestinoDeRechazo(ruta));
        }

        [Theory]
        [InlineData("/Login/Index")]
        [InlineData("/")]
        public void LosDemasVuelvenAlLogin(string ruta)
        {
            Assert.Equal("/Login/Index?demasiadosIntentos=true", LimiteDePeticiones.DestinoDeRechazo(ruta));
        }

        [Fact]
        public void NingunDestinoLlevaCaracteresNoAscii()
        {
            Assert.All(new[] { LimiteDePeticiones.DestinoLogin, LimiteDePeticiones.DestinoRecuperacion }, destino => Assert.All(destino, c => Assert.True(c < 128)));
        }
    }
}
