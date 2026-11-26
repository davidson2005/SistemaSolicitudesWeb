using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using SistemaSolicitudesApplication.Common;
using SistemaSolicitudesApplication.Ordenes;
using SistemaSolicitudesCore.Entidades.Ordenes;
using SistemaSolicitudesCore.Entidades.Usuarios;
using SistemaSolicitudesInfrastructure.Data;

namespace SistemaSolicitudes.Tests.Application
{
    // Ninguna orden entra a EnProceso ni corre una acción de ejecución con el gasto pendiente, rechazado o ajeno al técnico
    public class AutorizacionGuardasTests
    {
        private const int TecnicoId = 5;
        private const int NumControl = 1;
        private static readonly DateTime Ahora = RelojDePrueba.Ahora;

        public static TheoryData<AutorizacionOrden> GastoAbierto => new()
        {
            AutorizacionOrden.PorValidar, AutorizacionOrden.PorVoBo, AutorizacionOrden.PorPresupuesto, AutorizacionOrden.Rechazada
        };

        private static AplicacionDbContext Orden(EstadoOrden estado, AutorizacionOrden autorizacion, TipoEjecucion ejecucion = TipoEjecucion.Interno)
        {
            var contexto = BaseDePrueba.Nueva();
            contexto.OrdenesDeTrabajo.Add(new OrdenDeTrabajo
            {
                Num_control = NumControl,
                Folio_Solicitud = "SOL-26-001",
                TipoServicioId = 1,
                // Una externa con técnico es el dato heredado de antes de las reglas de autorización
                TecnicoIdAsignado = TecnicoId,
                FechaRealizacion = Ahora,
                TrabajoARealizar = "Trabajo",
                Ejecucion = ejecucion,
                Estado = estado,
                Autorizacion = autorizacion
            });
            contexto.SaveChanges();
            return contexto;
        }

        private static DictamenService Dictamen(AplicacionDbContext contexto) =>
            new(contexto, new RelojDePrueba(), new UsuarioDePrueba(TecnicoId, Rol.Tecnico), new AlmacenDePrueba(),
                NullLogger<DictamenService>.Instance);

        private static EjecucionService Ejecucion(AplicacionDbContext contexto) =>
            new(contexto, new RelojDePrueba(), new UsuarioDePrueba(TecnicoId, Rol.Tecnico), NullLogger<EjecucionService>.Instance);

        private static OrdenDeTrabajo Leer(AplicacionDbContext contexto) =>
            contexto.OrdenesDeTrabajo.AsNoTracking().Single();

        // ---------- Diagnóstico ----------

        [Fact]
        public async Task UnaInternaSinGastoIniciaElDiagnosticoNormalmente()
        {
            var contexto = Orden(EstadoOrden.Asignada, AutorizacionOrden.NoRequiere);

            Assert.True((await Dictamen(contexto).IniciarDiagnosticoAsync(NumControl)).Exito);
            Assert.Equal(EstadoOrden.EnDiagnostico, Leer(contexto).Estado);
        }

        [Fact]
        public async Task UnaExternaConTecnicoHeredadoNoPasaPorDiagnostico()
        {
            var contexto = Orden(EstadoOrden.Asignada, AutorizacionOrden.NoRequiere, TipoEjecucion.Externo);

            var resultado = await Dictamen(contexto).IniciarDiagnosticoAsync(NumControl);

            Assert.Equal(TipoError.Conflicto, resultado.Error);
            Assert.Equal(EstadoOrden.Asignada, Leer(contexto).Estado);
            Assert.Empty(contexto.Bitacora);
        }

        [Theory]
        [MemberData(nameof(GastoAbierto))]
        public async Task UnaInternaConElGastoAbiertoNoIniciaElDiagnostico(AutorizacionOrden autorizacion)
        {
            var contexto = Orden(EstadoOrden.Asignada, autorizacion);

            Assert.Equal(TipoError.Conflicto, (await Dictamen(contexto).IniciarDiagnosticoAsync(NumControl)).Error);
            Assert.Equal(EstadoOrden.Asignada, Leer(contexto).Estado);
        }

        // ---------- Dictamen ----------

        [Fact]
        public async Task UnaInternaEnDiagnosticoSinGastoPuedeEmitirElDictamen()
        {
            var contexto = Orden(EstadoOrden.EnDiagnostico, AutorizacionOrden.NoRequiere);

            Assert.True((await Dictamen(contexto).PuedeEmitirDictamenAsync(NumControl)).Exito);
        }

        [Fact]
        public async Task UnaExternaNoPuedeEmitirDictamenAunqueEsteEnDiagnostico()
        {
            var contexto = Orden(EstadoOrden.EnDiagnostico, AutorizacionOrden.NoRequiere, TipoEjecucion.Externo);

            Assert.Equal(TipoError.Conflicto, (await Dictamen(contexto).PuedeEmitirDictamenAsync(NumControl)).Error);
        }

        [Theory]
        [MemberData(nameof(GastoAbierto))]
        public async Task ConElGastoAbiertoNoSePuedeEmitirDictamenQueMandariaLaOrdenAEnProceso(AutorizacionOrden autorizacion)
        {
            var contexto = Orden(EstadoOrden.EnDiagnostico, autorizacion);

            Assert.Equal(TipoError.Conflicto, (await Dictamen(contexto).PuedeEmitirDictamenAsync(NumControl)).Error);
        }

        // ---------- Acciones de ejecución ----------

        [Theory]
        [MemberData(nameof(GastoAbierto))]
        public async Task PausarConElGastoAbiertoEsConflicto(AutorizacionOrden autorizacion)
        {
            var contexto = Orden(EstadoOrden.EnProceso, autorizacion);

            Assert.Equal(TipoError.Conflicto, (await Ejecucion(contexto).PausarAsync(NumControl, "x")).Error);
            Assert.Equal(EstadoOrden.EnProceso, Leer(contexto).Estado);
        }

        [Theory]
        [MemberData(nameof(GastoAbierto))]
        public async Task ReanudarConElGastoAbiertoEsConflicto(AutorizacionOrden autorizacion)
        {
            var contexto = Orden(EstadoOrden.EnPausa, autorizacion);

            Assert.Equal(TipoError.Conflicto, (await Ejecucion(contexto).ReanudarAsync(NumControl)).Error);
            Assert.Equal(EstadoOrden.EnPausa, Leer(contexto).Estado);
        }

        [Theory]
        [MemberData(nameof(GastoAbierto))]
        public async Task FinalizarConElGastoAbiertoEsConflicto(AutorizacionOrden autorizacion)
        {
            var contexto = Orden(EstadoOrden.EnProceso, autorizacion);

            Assert.Equal(TipoError.Conflicto, (await Ejecucion(contexto).FinalizarAsync(NumControl, "Listo")).Error);
            Assert.Equal(EstadoOrden.EnProceso, Leer(contexto).Estado);
        }

        [Theory]
        [InlineData(AutorizacionOrden.NoRequiere)]
        [InlineData(AutorizacionOrden.Autorizada)]
        public async Task ConElGastoResueltoLasAccionesDeEjecucionSiFuncionan(AutorizacionOrden autorizacion)
        {
            var contexto = Orden(EstadoOrden.EnProceso, autorizacion);

            Assert.True((await Ejecucion(contexto).PausarAsync(NumControl, "Falta material")).Exito);
            Assert.True((await Ejecucion(contexto).ReanudarAsync(NumControl)).Exito);
            Assert.True((await Ejecucion(contexto).FinalizarAsync(NumControl, "Listo")).Exito);
            Assert.Equal(EstadoOrden.FinalizadaTecnico, Leer(contexto).Estado);
        }
    }
}
