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

        [Fact]
        public void CadaAmbitoLlevaSusPropiosContadores()
        {
            var intentos = new IntentosLoginService(new MemoryCache(new MemoryCacheOptions()));
            const string correo = "ana@t.mx";

            for (var i = 0; i < IntentosLoginService.MaximoIntentos; i++)
                intentos.RegistrarFallo(correo, IIntentosLoginService.AmbitoConformidad);

            Assert.NotNull(intentos.TiempoBloqueoRestante(correo, IIntentosLoginService.AmbitoConformidad));
            // El login del mismo correo no se enteró
            Assert.Null(intentos.TiempoBloqueoRestante(correo));
            Assert.False(intentos.RegistrarFallo(correo));

            // Reiniciar un ámbito no toca el otro
            intentos.Reiniciar(correo, IIntentosLoginService.AmbitoConformidad);
            Assert.Null(intentos.TiempoBloqueoRestante(correo, IIntentosLoginService.AmbitoConformidad));
        }

        [Fact]
        public void UnCorreoEscritoEnElLoginQueImitaLaClaveDeOtroAmbitoNoLaBloquea()
        {
            var intentos = new IntentosLoginService(new MemoryCache(new MemoryCacheOptions()));

            // Alguien teclea en el login el "correo" conformidad:ana@t.mx para tratar de bloquear la firma de ana@t.mx
            for (var i = 0; i < IntentosLoginService.MaximoIntentos; i++)
                intentos.RegistrarFallo("conformidad:ana@t.mx");

            Assert.Null(intentos.TiempoBloqueoRestante("ana@t.mx", IIntentosLoginService.AmbitoConformidad));
            Assert.Null(intentos.TiempoBloqueoRestante("ana@t.mx"));
        }

        [Theory]
        [InlineData(0, "1 minuto")]
        [InlineData(61, "2 minutos")]
        [InlineData(900, "15 minutos")]
        public void ElMensajeDeBloqueoRedondeaLosMinutosHaciaArribaYNuncaDiceCero(int segundos, string esperado)
        {
            Assert.Contains(esperado, IntentosLoginService.MensajeBloqueo(TimeSpan.FromSeconds(segundos)));
        }
    }
}
