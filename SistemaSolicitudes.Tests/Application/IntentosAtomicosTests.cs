using Microsoft.Extensions.Caching.Memory;
using SistemaSolicitudesApplication.Auth;

namespace SistemaSolicitudes.Tests.Application
{
    // Comprobar el bloqueo y contar el intento es un solo paso: las peticiones simultáneas no pueden pasar todas el límite
    public class IntentosAtomicosTests
    {
        private static IntentosLoginService Crear() => new(new MemoryCache(new MemoryCacheOptions()));

        // Hilos propios (no del pool) que llegan juntos a cada ronda con una barrera: sin atomicidad, todos pasan la comprobación antes de que
        // alguno cuente el intento y en alguna ronda pasarían más del máximo
        [Fact]
        public void PeticionesSimultaneasSoloDejanPasarElMaximoEnCadaRonda()
        {
            const int hilos = 8, rondas = 400;
            var servicio = Crear();
            var pasaron = new int[rondas];
            using var barrera = new Barrier(hilos);
            var trabajadores = Enumerable.Range(0, hilos).Select(_ => new Thread(() =>
            {
                for (var ronda = 0; ronda < rondas; ronda++)
                {
                    barrera.SignalAndWait();
                    if (servicio.TryRegistrarSiLibre($"ronda{ronda}@t.mx", "recuperacion"))
                        Interlocked.Increment(ref pasaron[ronda]);
                }
            })).ToList();
            trabajadores.ForEach(h => h.Start());
            trabajadores.ForEach(h => h.Join());

            Assert.All(pasaron, n => Assert.Equal(IntentosLoginService.MaximoIntentos, n));
        }

        [Fact]
        public void YaBloqueadoNoCuentaNiDejaPasar()
        {
            var servicio = Crear();
            for (var i = 0; i < IntentosLoginService.MaximoIntentos; i++)
                Assert.True(servicio.TryRegistrarSiLibre("ana@t.mx", "recuperacion"));

            Assert.False(servicio.TryRegistrarSiLibre("ana@t.mx", "recuperacion"));
            Assert.NotNull(servicio.TiempoBloqueoRestante("ana@t.mx", "recuperacion"));
        }

        [Fact]
        public void CadaAmbitoYCorreoLlevaSuPropiaCuenta()
        {
            var servicio = Crear();
            for (var i = 0; i < IntentosLoginService.MaximoIntentos; i++)
                servicio.TryRegistrarSiLibre("ana@t.mx", "recuperacion");

            Assert.True(servicio.TryRegistrarSiLibre("ana@t.mx", "login"));
            Assert.True(servicio.TryRegistrarSiLibre("otra@t.mx", "recuperacion"));
        }
    }
}
