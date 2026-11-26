using SistemaSolicitudesCore.Entidades.Ordenes;

namespace SistemaSolicitudes.Tests.Core
{
    public class DecisionAutorizacionTests
    {
        private static readonly DateTime Fecha = new(2026, 11, 25, 10, 30, 0);

        [Fact]
        public void CrearGuardaTodosLosDatosYRecortaElMotivo()
        {
            var decision = DecisionAutorizacion.Crear(7, AutorizacionOrden.PorPresupuesto, ResolucionAutorizacion.Aprobada,
                4, Fecha, "  Cotización real  ", "35101", 2000.50m);

            Assert.Equal(7, decision.Num_Control);
            Assert.Equal(AutorizacionOrden.PorPresupuesto, decision.Paso);
            Assert.Equal(ResolucionAutorizacion.Aprobada, decision.Resolucion);
            Assert.Equal(4, decision.UsuarioId);
            Assert.Equal(Fecha, decision.Fecha);
            Assert.Equal("Cotización real", decision.Motivo);
            Assert.Equal("35101", decision.Partida);
            Assert.Equal(2000.50m, decision.MontoAutorizado);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        public void UnMotivoVacioQuedaNulo(string? motivo)
        {
            var decision = DecisionAutorizacion.Crear(1, AutorizacionOrden.PorValidar, ResolucionAutorizacion.Aprobada, 2, Fecha, motivo);

            Assert.Null(decision.Motivo);
        }

        [Theory]
        [InlineData(AutorizacionOrden.PorValidar)]
        [InlineData(AutorizacionOrden.PorVoBo)]
        [InlineData(AutorizacionOrden.PorPresupuesto)]
        [InlineData(AutorizacionOrden.Rechazada)]
        public void AceptaLosCuatroPasosValidos(AutorizacionOrden paso)
        {
            Assert.Equal(paso, DecisionAutorizacion.Crear(1, paso, ResolucionAutorizacion.Aprobada, 2, Fecha).Paso);
        }

        [Theory]
        [InlineData(AutorizacionOrden.NoRequiere)]
        [InlineData(AutorizacionOrden.Autorizada)]
        [InlineData((AutorizacionOrden)99)]
        public void UnPasoQueNoEsDeAutorizacionSeRechaza(AutorizacionOrden paso)
        {
            Assert.Throws<ArgumentException>(() =>
                DecisionAutorizacion.Crear(1, paso, ResolucionAutorizacion.Aprobada, 2, Fecha));
        }

        [Fact]
        public void UnaResolucionInexistenteSeRechaza()
        {
            Assert.Throws<ArgumentException>(() =>
                DecisionAutorizacion.Crear(1, AutorizacionOrden.PorValidar, (ResolucionAutorizacion)0, 2, Fecha));
        }

        [Fact]
        public void ElMotivoDe500CaracteresSeAceptaYElDe501No()
        {
            Assert.NotNull(DecisionAutorizacion.Crear(1, AutorizacionOrden.PorValidar, ResolucionAutorizacion.Rechazada,
                2, Fecha, new string('a', 500)).Motivo);
            Assert.Throws<ArgumentException>(() => DecisionAutorizacion.Crear(1, AutorizacionOrden.PorValidar,
                ResolucionAutorizacion.Rechazada, 2, Fecha, new string('a', 501)));
        }
    }

    public class CotizacionOrdenTests
    {
        private static readonly DateTime Fecha = new(2026, 11, 25, 10, 30, 0);
        private static readonly string Hash = new('a', 64);

        [Fact]
        public void ElTopeDeTamanoEsDe5Mb()
        {
            Assert.Equal(5 * 1024 * 1024, CotizacionOrden.MaximoBytes);
        }

        [Theory]
        [InlineData("application/pdf")]
        [InlineData("image/jpeg")]
        [InlineData("image/png")]
        public void AceptaPdfJpgYPng(string tipo)
        {
            var cotizacion = CotizacionOrden.Crear(3, 4, "archivo.bin", tipo, 1000, Hash, Fecha);

            Assert.Equal(tipo, cotizacion.TipoContenido);
            Assert.Equal(3, cotizacion.Num_Control);
            Assert.Equal(4, cotizacion.UsuarioId);
            Assert.Equal(Hash, cotizacion.HashSha256);
        }

        [Theory]
        [InlineData("text/html")]
        [InlineData("application/zip")]
        [InlineData("")]
        public void UnTipoQueNoEsPdfNiImagenSeRechaza(string tipo)
        {
            Assert.Throws<ArgumentException>(() => CotizacionOrden.Crear(1, 2, "a.bin", tipo, 10, Hash, Fecha));
        }

        [Theory]
        [InlineData(0)]
        [InlineData(-1)]
        [InlineData(5 * 1024 * 1024 + 1)]
        public void UnTamanoFueraDeRangoSeRechaza(int tamano)
        {
            Assert.Throws<ArgumentException>(() => CotizacionOrden.Crear(1, 2, "a.bin", "application/pdf", tamano, Hash, Fecha));
        }

        [Fact]
        public void ElTamanoExactoDelTopeSeAcepta()
        {
            Assert.Equal(CotizacionOrden.MaximoBytes,
                CotizacionOrden.Crear(1, 2, "a.bin", "application/pdf", CotizacionOrden.MaximoBytes, Hash, Fecha).Tamano);
        }

        [Fact]
        public void ElHashDebeSerSha256EnHexadecimal()
        {
            Assert.Throws<ArgumentException>(() => CotizacionOrden.Crear(1, 2, "a.bin", "application/pdf", 10, "abc", Fecha));
        }

        [Fact]
        public void ElNombreDeArchivoEsObligatorio()
        {
            Assert.Throws<ArgumentException>(() => CotizacionOrden.Crear(1, 2, " ", "application/pdf", 10, Hash, Fecha));
        }
    }
}
