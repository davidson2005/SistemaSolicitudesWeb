using SistemaSolicitudesApplication.Common;

namespace SistemaSolicitudes.Tests.Application
{
    public class DiasHabilesTests
    {
        [Theory]
        [InlineData("2026-11-25 10:30", 3, "2026-11-20 10:30")]   // miércoles -> viernes: salta sábado y domingo
        [InlineData("2026-11-24 10:00", 3, "2026-11-19 10:00")]   // martes -> jueves de la semana anterior
        [InlineData("2026-11-23 08:15", 3, "2026-11-18 08:15")]   // lunes -> miércoles de la semana anterior
        [InlineData("2026-11-27 10:00", 3, "2026-11-24 10:00")]   // viernes -> martes, sin fin de semana de por medio
        [InlineData("2026-11-28 12:00", 1, "2026-11-27 12:00")]   // sábado: el primer día hábil hacia atrás es el viernes
        [InlineData("2026-11-29 12:00", 1, "2026-11-27 12:00")]   // domingo
        [InlineData("2026-11-25 10:30", 0, "2026-11-25 10:30")]   // cero días: la misma fecha y hora
        [InlineData("2026-11-25 10:30", 10, "2026-11-11 10:30")]  // dos semanas hábiles
        public void RestaSoloDiasDeLunesAViernes(string ahora, int dias, string esperado)
        {
            var resultado = DiasHabiles.HaceDiasHabiles(DateTime.Parse(ahora), dias);

            Assert.Equal(DateTime.Parse(esperado), resultado);
        }

        [Fact]
        public void ConservaLaHoraDelEventoQueInicioElPlazo()
        {
            var resultado = DiasHabiles.HaceDiasHabiles(new DateTime(2026, 11, 25, 17, 45, 30), 3);

            Assert.Equal(new TimeSpan(17, 45, 30), resultado.TimeOfDay);
        }

        [Fact]
        public void UnPlazoNegativoLanza()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => DiasHabiles.HaceDiasHabiles(DateTime.Now, -1));
        }
    }
}
