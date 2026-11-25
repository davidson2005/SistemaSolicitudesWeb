using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using SistemaSolicitudesApplication.Common;
using SistemaSolicitudesApplication.Common.Interfaces;
using SistemaSolicitudesApplication.Ordenes;
using SistemaSolicitudesCore.Entidades.Auditoria;
using SistemaSolicitudesCore.Entidades.Ordenes;
using SistemaSolicitudesCore.Entidades.Usuarios;
using SistemaSolicitudesInfrastructure.Data;

namespace SistemaSolicitudes.Tests.Application
{
    public class EjecucionServiceTests
    {
        private const int TecnicoId = 5;
        private const int OtroTecnicoId = 6;
        private const int NumControl = 1;
        private static readonly DateTime Ahora = new(2026, 11, 25, 10, 30, 0);

        private sealed class UsuarioFalso(int? id, string? rol) : IUsuarioActual
        {
            public int? Id { get; } = id;
            public string? Rol { get; } = rol;
        }

        // Reloj fijo en UTC para que la fecha de la bitácora sea exacta
        private sealed class RelojFijo : TimeProvider
        {
            public override DateTimeOffset GetUtcNow() => new(Ahora, TimeSpan.Zero);
            public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
        }

        private static AplicacionDbContext NuevoContexto() =>
            new(new DbContextOptionsBuilder<AplicacionDbContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString())
                .Options);

        // Una orden interna del TecnicoId en el estado pedido, y un servicio que actúa como el usuario dado
        private static (EjecucionService Servicio, AplicacionDbContext Contexto) Preparar(
            EstadoOrden estado, int? usuarioId = TecnicoId, string? rol = Rol.Tecnico, int? tecnicoAsignado = TecnicoId)
        {
            var contexto = NuevoContexto();
            contexto.OrdenesDeTrabajo.Add(new OrdenDeTrabajo
            {
                Num_control = NumControl,
                Folio_Solicitud = "SOL-26-001",
                TipoServicioId = 1,
                TecnicoIdAsignado = tecnicoAsignado,
                FechaRealizacion = Ahora,
                TrabajoARealizar = "Reparar la puerta",
                Estado = estado
            });
            contexto.SaveChanges();
            var servicio = new EjecucionService(contexto, new RelojFijo(), new UsuarioFalso(usuarioId, rol),
                NullLogger<EjecucionService>.Instance);
            return (servicio, contexto);
        }

        private static OrdenDeTrabajo Orden(AplicacionDbContext contexto) =>
            contexto.OrdenesDeTrabajo.AsNoTracking().Single(o => o.Num_control == NumControl);

        // ---------- Pausar ----------

        [Fact]
        public async Task PausarPasaEnProcesoAEnPausaYRegistraElMotivo()
        {
            var (servicio, contexto) = Preparar(EstadoOrden.EnProceso);

            var resultado = await servicio.PausarAsync(NumControl, "  Falta la bisagra  ");

            Assert.True(resultado.Exito);
            Assert.Equal(EstadoOrden.EnPausa, Orden(contexto).Estado);
            var registro = Assert.Single(contexto.Bitacora);
            Assert.Equal(AccionBitacora.ReparacionPausada, registro.Accion);
            Assert.Equal("Falta la bisagra", registro.Detalle);
            Assert.Equal(TecnicoId, registro.UsuarioId);
            Assert.Equal(Ahora, registro.Fecha);
            Assert.Equal(EntidadBitacora.Orden, registro.Entidad);
            Assert.Equal("1", registro.Clave);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("     ")]
        public async Task PausarSinMotivoEsInvalidoYNoTocaLaOrden(string? motivo)
        {
            var (servicio, contexto) = Preparar(EstadoOrden.EnProceso);

            var resultado = await servicio.PausarAsync(NumControl, motivo);

            Assert.Equal(TipoError.Invalido, resultado.Error);
            Assert.Equal(EstadoOrden.EnProceso, Orden(contexto).Estado);
            Assert.Empty(contexto.Bitacora);
        }

        [Fact]
        public async Task PausarAceptaMotivoDe500PeroNoDe501()
        {
            var (servicio, contexto) = Preparar(EstadoOrden.EnProceso);

            var largo = await servicio.PausarAsync(NumControl, new string('a', 501));
            Assert.Equal(TipoError.Invalido, largo.Error);
            Assert.Equal(EstadoOrden.EnProceso, Orden(contexto).Estado);

            // Los espacios de los extremos no cuentan: se mide ya recortado
            var justo = await servicio.PausarAsync(NumControl, " " + new string('a', 500) + " ");
            Assert.True(justo.Exito);
        }

        [Theory]
        [InlineData(EstadoOrden.PorAsignar)]
        [InlineData(EstadoOrden.Asignada)]
        [InlineData(EstadoOrden.EnDiagnostico)]
        [InlineData(EstadoOrden.EnPausa)]
        [InlineData(EstadoOrden.FinalizadaTecnico)]
        public async Task PausarFueraDeEnProcesoEsConflicto(EstadoOrden estado)
        {
            var (servicio, contexto) = Preparar(estado);

            var resultado = await servicio.PausarAsync(NumControl, "Motivo");

            Assert.Equal(TipoError.Conflicto, resultado.Error);
            Assert.Equal(estado, Orden(contexto).Estado);
            Assert.Empty(contexto.Bitacora);
        }

        // ---------- Reanudar ----------

        [Fact]
        public async Task ReanudarPasaEnPausaAEnProcesoYRegistra()
        {
            var (servicio, contexto) = Preparar(EstadoOrden.EnPausa);

            var resultado = await servicio.ReanudarAsync(NumControl);

            Assert.True(resultado.Exito);
            Assert.Equal(EstadoOrden.EnProceso, Orden(contexto).Estado);
            var registro = Assert.Single(contexto.Bitacora);
            Assert.Equal(AccionBitacora.ReparacionReanudada, registro.Accion);
            Assert.Null(registro.Detalle);
            Assert.Equal(TecnicoId, registro.UsuarioId);
        }

        [Theory]
        [InlineData(EstadoOrden.EnProceso)]
        [InlineData(EstadoOrden.EnDiagnostico)]
        [InlineData(EstadoOrden.FinalizadaTecnico)]
        public async Task ReanudarFueraDeEnPausaEsConflicto(EstadoOrden estado)
        {
            var (servicio, contexto) = Preparar(estado);

            var resultado = await servicio.ReanudarAsync(NumControl);

            Assert.Equal(TipoError.Conflicto, resultado.Error);
            Assert.Equal(estado, Orden(contexto).Estado);
            Assert.Empty(contexto.Bitacora);
        }

        // ---------- Finalizar ----------

        [Fact]
        public async Task FinalizarGuardaElInformeYPasaAFinalizadaTecnico()
        {
            var (servicio, contexto) = Preparar(EstadoOrden.EnProceso);

            var resultado = await servicio.FinalizarAsync(NumControl, "  Se cambió la bisagra y se ajustó la puerta  ");

            Assert.True(resultado.Exito);
            var orden = Orden(contexto);
            Assert.Equal(EstadoOrden.FinalizadaTecnico, orden.Estado);
            Assert.Equal("Se cambió la bisagra y se ajustó la puerta", orden.TrabajoRealizado);
            var registro = Assert.Single(contexto.Bitacora);
            Assert.Equal(AccionBitacora.TrabajoFinalizado, registro.Accion);
            // El informe puede medir 1000 y Detalle solo 500: no se copia a la bitácora
            Assert.Null(registro.Detalle);
        }

        [Fact]
        public async Task FinalizarAceptaInformeDe1000PeroNoDe1001()
        {
            var (servicio, contexto) = Preparar(EstadoOrden.EnProceso);

            var largo = await servicio.FinalizarAsync(NumControl, new string('a', 1001));
            Assert.Equal(TipoError.Invalido, largo.Error);
            Assert.Equal(EstadoOrden.EnProceso, Orden(contexto).Estado);
            Assert.Null(Orden(contexto).TrabajoRealizado);

            var justo = await servicio.FinalizarAsync(NumControl, new string('a', 1000));
            Assert.True(justo.Exito);
            Assert.Equal(1000, Orden(contexto).TrabajoRealizado!.Length);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        public async Task FinalizarSinInformeEsInvalidoYNoTocaLaOrden(string? informe)
        {
            var (servicio, contexto) = Preparar(EstadoOrden.EnProceso);

            var resultado = await servicio.FinalizarAsync(NumControl, informe);

            Assert.Equal(TipoError.Invalido, resultado.Error);
            Assert.Equal(EstadoOrden.EnProceso, Orden(contexto).Estado);
            Assert.Empty(contexto.Bitacora);
        }

        [Fact]
        public async Task FinalizarEnPausaEsConflictoYPideReanudarPrimero()
        {
            var (servicio, contexto) = Preparar(EstadoOrden.EnPausa);

            var resultado = await servicio.FinalizarAsync(NumControl, "Terminado");

            Assert.Equal(TipoError.Conflicto, resultado.Error);
            Assert.Contains("reanúdala primero", resultado.Mensaje);
            Assert.Equal(EstadoOrden.EnPausa, Orden(contexto).Estado);
            Assert.Null(Orden(contexto).TrabajoRealizado);
            Assert.Empty(contexto.Bitacora);
        }

        [Theory]
        [InlineData(EstadoOrden.Asignada)]
        [InlineData(EstadoOrden.EnDiagnostico)]
        public async Task FinalizarSinHaberEntradoAEnProcesoEsConflicto(EstadoOrden estado)
        {
            var (servicio, contexto) = Preparar(estado);

            var resultado = await servicio.FinalizarAsync(NumControl, "Terminado");

            Assert.Equal(TipoError.Conflicto, resultado.Error);
            Assert.Equal(estado, Orden(contexto).Estado);
        }

        // ---------- Quién puede ----------

        [Fact]
        public async Task OtroTecnicoNoEncuentraLaOrdenYNoLaCambia()
        {
            var (servicio, contexto) = Preparar(EstadoOrden.EnProceso, usuarioId: OtroTecnicoId);

            var pausa = await servicio.PausarAsync(NumControl, "Motivo");
            var final = await servicio.FinalizarAsync(NumControl, "Terminado");

            // Mismo resultado que una orden que no existe: no se revela que la orden es de otro técnico
            Assert.Equal(TipoError.NoEncontrado, pausa.Error);
            Assert.Equal(TipoError.NoEncontrado, final.Error);
            Assert.Equal(EstadoOrden.EnProceso, Orden(contexto).Estado);
            Assert.Empty(contexto.Bitacora);
        }

        [Fact]
        public async Task UnaOrdenSinTecnicoNoSeEncuentra()
        {
            var (servicio, contexto) = Preparar(EstadoOrden.EnProceso, tecnicoAsignado: null);

            var resultado = await servicio.PausarAsync(NumControl, "Motivo");

            Assert.Equal(TipoError.NoEncontrado, resultado.Error);
            Assert.Equal(EstadoOrden.EnProceso, Orden(contexto).Estado);
        }

        [Theory]
        [InlineData(Rol.JefeEjecutor)]
        [InlineData(Rol.SuperAdmin)]
        [InlineData(Rol.Solicitante)]
        public async Task SoloElTecnicoPuedeEjecutarLasAcciones(string rol)
        {
            var (servicio, contexto) = Preparar(EstadoOrden.EnProceso, rol: rol);

            Assert.Equal(TipoError.Prohibido, (await servicio.PausarAsync(NumControl, "Motivo")).Error);
            Assert.Equal(TipoError.Prohibido, (await servicio.ReanudarAsync(NumControl)).Error);
            Assert.Equal(TipoError.Prohibido, (await servicio.FinalizarAsync(NumControl, "Terminado")).Error);
            Assert.Equal(EstadoOrden.EnProceso, Orden(contexto).Estado);
            Assert.Empty(contexto.Bitacora);
        }

        [Fact]
        public async Task SinIdEnLaSesionPideIniciarSesionDeNuevo()
        {
            var (servicio, contexto) = Preparar(EstadoOrden.EnProceso, usuarioId: null);

            var resultado = await servicio.PausarAsync(NumControl, "Motivo");

            Assert.Equal(TipoError.NoAutorizado, resultado.Error);
            Assert.Equal(EstadoOrden.EnProceso, Orden(contexto).Estado);
        }

        [Fact]
        public async Task UnaOrdenInexistenteEsNoEncontrada()
        {
            var (servicio, _) = Preparar(EstadoOrden.EnProceso);

            var resultado = await servicio.ReanudarAsync(999);

            Assert.Equal(TipoError.NoEncontrado, resultado.Error);
        }

        // ---------- Recorrido completo ----------

        [Fact]
        public async Task PausarReanudarYFinalizarDejanTresRegistrosEnOrden()
        {
            var (servicio, contexto) = Preparar(EstadoOrden.EnProceso);

            Assert.True((await servicio.PausarAsync(NumControl, "Falta material")).Exito);
            Assert.True((await servicio.ReanudarAsync(NumControl)).Exito);
            Assert.True((await servicio.FinalizarAsync(NumControl, "Terminado")).Exito);

            Assert.Equal(EstadoOrden.FinalizadaTecnico, Orden(contexto).Estado);
            Assert.Equal(
                [AccionBitacora.ReparacionPausada, AccionBitacora.ReparacionReanudada, AccionBitacora.TrabajoFinalizado],
                contexto.Bitacora.OrderBy(r => r.Id).Select(r => r.Accion).ToArray());
        }
    }
}
