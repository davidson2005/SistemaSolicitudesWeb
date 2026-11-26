using Microsoft.Extensions.Caching.Memory;
using SistemaSolicitudesApplication.Auth;

namespace SistemaSolicitudes.Tests.Application
{
    public class IntentosLoginServiceTests
    {
        [Fact]
        public void BloqueaAlQuintoFalloYSeDesbloqueaAlReiniciar()
        {
            var intentos = new IntentosLoginService(new MemoryCache(new MemoryCacheOptions()));
            const string correo = "admin@sistemas.edu.mx";

            for (var i = 1; i < IntentosLoginService.MaximoIntentos; i++)
                Assert.False(intentos.RegistrarFallo(correo));
            Assert.Null(intentos.TiempoBloqueoRestante(correo));

            Assert.True(intentos.RegistrarFallo(correo));
            // El correo se compara sin importar mayúsculas ni espacios
            Assert.NotNull(intentos.TiempoBloqueoRestante(" ADMIN@sistemas.edu.mx "));

            intentos.Reiniciar(correo);
            Assert.Null(intentos.TiempoBloqueoRestante(correo));
        }
    }
}
