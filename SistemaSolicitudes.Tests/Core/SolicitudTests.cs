using SistemaSolicitudesCore.Entidades.Ordenes;
using SistemaSolicitudesCore.Entidades.Solicitudes;

namespace SistemaSolicitudes.Tests.Core
{
    public class SolicitudTests
    {
        private static readonly DateTime Elaboracion = new(2026, 10, 20, 9, 0, 0);

        private static Solicitud NuevaSolicitud(string folio = "SOL-26-001") =>
            Solicitud.Crear(folio, "  Reparar la puerta del aula 3  ", areaId: 1, solicitanteId: 7, TipoEjecucion.Interno, Elaboracion, requiereAprobacion: false);

        [Fact]
        public void CrearDejaLaSolicitudPendienteConLosDatosRecibidos()
        {
            var solicitud = NuevaSolicitud();

            Assert.Equal("SOL-26-001", solicitud.Folio);
            Assert.Equal("Reparar la puerta del aula 3", solicitud.Descripcion_Servicio);
            Assert.Equal(1, solicitud.AreaID_Solicitante);
            Assert.Equal(7, solicitud.UsuarioId_Solicitante);
            Assert.Equal(TipoEjecucion.Interno, solicitud.Ejecucion);
            Assert.Equal(Elaboracion, solicitud.Fecha_Elaboracion);
            Assert.Equal(EstadoSolicitud.Pendiente, solicitud.Estado);
            Assert.True(solicitud.EstaPendiente);
            Assert.Null(solicitud.FechaRespuesta);
        }

        [Fact]
        public void CrearGuardaElLugarDelCatalogo()
        {
            var solicitud = Solicitud.Crear("SOL-26-001", "x", 1, 7, TipoEjecucion.Interno, Elaboracion, requiereAprobacion: false,
                edificioId: 1, lugarFalla: "Aula B-101", lugarId: 7);

            Assert.Equal(7, solicitud.LugarId);
            Assert.Equal("Aula B-101", solicitud.LugarFalla);
        }

        [Fact]
        public void SinLugarDelCatalogoElLugarIdEsNulo()
        {
            var solicitud = Solicitud.Crear("SOL-26-001", "x", 1, 7, TipoEjecucion.Interno, Elaboracion, requiereAprobacion: false,
                edificioId: 1, lugarFalla: "Pasillo");

            Assert.Null(solicitud.LugarId);
        }

        [Theory]
        [InlineData("")]
        [InlineData("   ")]
        public void CrearSinDescripcionFalla(string descripcion)
        {
            Assert.Throws<ArgumentException>(() =>
                Solicitud.Crear("SOL-26-001", descripcion, 1, 7, TipoEjecucion.Interno, Elaboracion, requiereAprobacion: false));
        }

        [Theory]
        [InlineData("hola")]
        [InlineData("SOL-26-1")]
        [InlineData("SOL-26-000")]
        [InlineData("SOL-2A-001")]
        [InlineData("XYZ-26-001")]
        public void CrearConFolioInvalidoFalla(string folio)
        {
            Assert.Throws<ArgumentException>(() => NuevaSolicitud(folio));
        }

        [Fact]
        public void AceptarCambiaElEstadoYGuardaLaFecha()
        {
            var solicitud = NuevaSolicitud();
            var fecha = Elaboracion.AddHours(2);

            solicitud.Aceptar(fecha);

            Assert.Equal(EstadoSolicitud.Aceptada, solicitud.Estado);
            Assert.Equal(fecha, solicitud.FechaRespuesta);
            Assert.Null(solicitud.MotivoRechazo);
            Assert.False(solicitud.EstaPendiente);
        }

        [Fact]
        public void RechazarGuardaElMotivoSinEspacios()
        {
            var solicitud = NuevaSolicitud();

            solicitud.Rechazar("  No corresponde a mantenimiento  ", Elaboracion.AddDays(1));

            Assert.Equal(EstadoSolicitud.Rechazada, solicitud.Estado);
            Assert.Equal("No corresponde a mantenimiento", solicitud.MotivoRechazo);
            Assert.Equal(Elaboracion.AddDays(1), solicitud.FechaRespuesta);
        }

        [Theory]
        [InlineData("")]
        [InlineData("   ")]
        public void RechazarSinMotivoFallaYNoCambiaNada(string motivo)
        {
            var solicitud = NuevaSolicitud();

            Assert.Throws<ArgumentException>(() => solicitud.Rechazar(motivo, Elaboracion));
            Assert.Equal(EstadoSolicitud.Pendiente, solicitud.Estado);
        }

        [Fact]
        public void NoSePuedeResponderDosVeces()
        {
            var aceptada = NuevaSolicitud();
            aceptada.Aceptar(Elaboracion);
            Assert.Throws<InvalidOperationException>(() => aceptada.Aceptar(Elaboracion));
            Assert.Throws<InvalidOperationException>(() => aceptada.Rechazar("motivo", Elaboracion));

            var rechazada = NuevaSolicitud();
            rechazada.Rechazar("motivo", Elaboracion);
            Assert.Throws<InvalidOperationException>(() => rechazada.Aceptar(Elaboracion));
            Assert.Equal("motivo", rechazada.MotivoRechazo);
        }

        [Theory]
        [InlineData(2026, null, "SOL-26-001")]
        [InlineData(2026, "SOL-26-001", "SOL-26-002")]
        [InlineData(2026, "SOL-26-099", "SOL-26-100")]
        [InlineData(2027, "SOL-26-045", "SOL-27-001")] // un folio de otro año no cuenta
        [InlineData(2030, null, "SOL-30-001")]
        public void SiguienteFolioSigueElConsecutivoDelAnio(int anio, string? ultimo, string esperado)
        {
            Assert.Equal(esperado, Solicitud.SiguienteFolio(anio, ultimo));
        }

        [Fact]
        public void SiguienteFolioDevuelveNullAlLlegarAlMaximoDelAnio()
        {
            Assert.Equal("SOL-26-999", Solicitud.SiguienteFolio(2026, "SOL-26-998"));
            Assert.Null(Solicitud.SiguienteFolio(2026, "SOL-26-999"));
        }

        [Fact]
        public void LosFoliosGeneradosSonValidos()
        {
            Assert.True(Solicitud.EsFolioValido(Solicitud.SiguienteFolio(2026, null)));
            Assert.True(Solicitud.EsFolioValido(Solicitud.SiguienteFolio(2026, "SOL-26-998")));
        }
    }
}
