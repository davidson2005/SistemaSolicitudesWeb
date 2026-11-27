using SistemaSolicitudes.Tests.Application;
using SistemaSolicitudesCore.Entidades.Ordenes;

namespace SistemaSolicitudes.Tests.Core
{
    // Las transiciones de la orden viven en la propia entidad: ningún servicio puede dejarla en un estado imposible
    public class OrdenDeTrabajoTests
    {
        private static readonly DateTime Ahora = new(2026, 11, 26, 10, 0, 0);

        private static OrdenDeTrabajo Interna(int? tecnico = null) =>
            OrdenDeTrabajo.Crear("SOL-26-001", 1, tecnico, Ahora, "Cambiar la lámpara", TipoEjecucion.Interno, null, null,
                GestionMantenimiento.Correctivo, null, PrioridadOrden.Normal);

        private static OrdenDeTrabajo Externa() =>
            OrdenDeTrabajo.Crear("SOL-26-001", 1, null, Ahora, "Reparar el transformador", TipoEjecucion.Externo, "Proveedor SA", "981 555 0100",
                GestionMantenimiento.Correctivo, null, PrioridadOrden.Urgente);

        // Una orden en el estado y la autorización pedidos, sin pasar por todos los métodos (solo para preparar la prueba)
        private static OrdenDeTrabajo En(EstadoOrden estado, AutorizacionOrden autorizacion = AutorizacionOrden.NoRequiere,
            TipoEjecucion ejecucion = TipoEjecucion.Interno) =>
            new OrdenDePrueba { Num_control = 7, Estado = estado, Autorizacion = autorizacion, Ejecucion = ejecucion };

        // ---------- Crear ----------

        [Fact]
        public void UnaInternaSinTecnicoNacePorAsignarYSinGasto()
        {
            var o = Interna();

            Assert.Equal(EstadoOrden.PorAsignar, o.Estado);
            Assert.Equal(AutorizacionOrden.NoRequiere, o.Autorizacion);
            Assert.Null(o.TecnicoIdAsignado);
            Assert.Equal(Ahora, o.FechaRealizacion);
        }

        [Fact]
        public void UnaInternaConTecnicoNaceAsignada()
        {
            var o = Interna(tecnico: 5);

            Assert.Equal(EstadoOrden.Asignada, o.Estado);
            Assert.Equal(5, o.TecnicoIdAsignado);
        }

        [Fact]
        public void UnaExternaNaceAsignadaConElVistoBuenoPendienteYSinTecnico()
        {
            var o = Externa();

            Assert.Equal(EstadoOrden.Asignada, o.Estado);
            Assert.Equal(AutorizacionOrden.PorVoBo, o.Autorizacion);
            Assert.Null(o.TecnicoIdAsignado);
            Assert.Equal("Proveedor SA", o.ProveedorExterno);
            Assert.Equal(PrioridadOrden.Urgente, o.Prioridad);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        public void CrearSinFolioOSinTrabajoLanza(string? texto)
        {
            Assert.Throws<ArgumentException>(() => OrdenDeTrabajo.Crear(texto!, 1, null, Ahora, "Trabajo", TipoEjecucion.Interno, null, null,
                GestionMantenimiento.Correctivo, null, PrioridadOrden.Normal));
            Assert.Throws<ArgumentException>(() => OrdenDeTrabajo.Crear("SOL-26-001", 1, null, Ahora, texto!, TipoEjecucion.Interno, null, null,
                GestionMantenimiento.Correctivo, null, PrioridadOrden.Normal));
        }

        [Fact]
        public void ElTrabajoARealizarAceptaHasta200CaracteresPeroNoMas()
        {
            OrdenDeTrabajo.Crear("SOL-26-001", 1, null, Ahora, new string('a', 200), TipoEjecucion.Interno, null, null,
                GestionMantenimiento.Correctivo, null, PrioridadOrden.Normal);

            Assert.Throws<ArgumentException>(() => OrdenDeTrabajo.Crear("SOL-26-001", 1, null, Ahora, new string('a', 201), TipoEjecucion.Interno, null, null,
                GestionMantenimiento.Correctivo, null, PrioridadOrden.Normal));
        }

        [Fact]
        public void UnaExternaConTecnicoNoSeCrea()
        {
            Assert.Throws<ArgumentException>(() => OrdenDeTrabajo.Crear("SOL-26-001", 1, 5, Ahora, "Trabajo", TipoEjecucion.Externo, "Proveedor", "981 555 0100",
                GestionMantenimiento.Correctivo, null, PrioridadOrden.Normal));
        }

        [Fact]
        public void UnaExternaGuardaElContactoDelProveedor()
        {
            Assert.Equal("981 555 0100", Externa().ContactoProveedor);
            Assert.Null(Interna().ContactoProveedor);
        }

        [Theory]
        [InlineData(null, "981 555 0100")]
        [InlineData("Proveedor SA", null)]
        [InlineData("Proveedor SA", "   ")]
        [InlineData("  ", "981 555 0100")]
        public void UnaExternaSinNombreOSinContactoDelProveedorNoSeCrea(string? proveedor, string? contacto)
        {
            Assert.Throws<ArgumentException>(() => OrdenDeTrabajo.Crear("SOL-26-001", 1, null, Ahora, "Trabajo", TipoEjecucion.Externo, proveedor, contacto,
                GestionMantenimiento.Correctivo, null, PrioridadOrden.Normal));
        }

        [Fact]
        public void ElProveedorYSuContactoAceptanHasta100CaracteresPeroNoMas()
        {
            OrdenDeTrabajo.Crear("SOL-26-001", 1, null, Ahora, "Trabajo", TipoEjecucion.Externo, new string('a', 100), new string('b', 100),
                GestionMantenimiento.Correctivo, null, PrioridadOrden.Normal);

            Assert.Throws<ArgumentException>(() => OrdenDeTrabajo.Crear("SOL-26-001", 1, null, Ahora, "Trabajo", TipoEjecucion.Externo, new string('a', 101), "x",
                GestionMantenimiento.Correctivo, null, PrioridadOrden.Normal));
            Assert.Throws<ArgumentException>(() => OrdenDeTrabajo.Crear("SOL-26-001", 1, null, Ahora, "Trabajo", TipoEjecucion.Externo, "x", new string('b', 101),
                GestionMantenimiento.Correctivo, null, PrioridadOrden.Normal));
        }

        // ---------- Asignar y diagnosticar ----------

        [Theory]
        [InlineData(EstadoOrden.PorAsignar)]
        [InlineData(EstadoOrden.Asignada)]
        public void AsignarTecnicoDejaLaOrdenAsignadaConEseTecnico(EstadoOrden origen)
        {
            var o = En(origen);

            o.AsignarTecnico(9);

            Assert.Equal(EstadoOrden.Asignada, o.Estado);
            Assert.Equal(9, o.TecnicoIdAsignado);
        }

        [Theory]
        [InlineData(EstadoOrden.EnDiagnostico)]
        [InlineData(EstadoOrden.EnProceso)]
        [InlineData(EstadoOrden.EnPausa)]
        [InlineData(EstadoOrden.FinalizadaTecnico)]
        [InlineData(EstadoOrden.Cerrada)]
        [InlineData(EstadoOrden.Cancelada)]
        public void AsignarTecnicoDespuesDelDiagnosticoLanza(EstadoOrden origen)
        {
            var o = En(origen);

            Assert.Throws<InvalidOperationException>(() => o.AsignarTecnico(9));
            Assert.Equal(origen, o.Estado);
            Assert.Null(o.TecnicoIdAsignado);
        }

        [Fact]
        public void UnaExternaNoLlevaTecnico()
        {
            Assert.Throws<InvalidOperationException>(() => En(EstadoOrden.Asignada, ejecucion: TipoEjecucion.Externo).AsignarTecnico(9));
        }

        [Fact]
        public void IniciarDiagnosticoSoloDesdeAsignada()
        {
            var o = En(EstadoOrden.Asignada);
            o.IniciarDiagnostico();
            Assert.Equal(EstadoOrden.EnDiagnostico, o.Estado);

            foreach (var origen in Enum.GetValues<EstadoOrden>().Where(e => e != EstadoOrden.Asignada))
                Assert.Throws<InvalidOperationException>(() => En(origen).IniciarDiagnostico());
        }

        // ---------- Dictamen ----------

        [Fact]
        public void UnDictamenSinCompraEntraAEnProcesoSinGastoYFijaLosDias()
        {
            var o = En(EstadoOrden.EnDiagnostico);

            o.RegistrarDictamen(requiereCompra: false, diasEstimados: 4);

            Assert.Equal(EstadoOrden.EnProceso, o.Estado);
            Assert.Equal(AutorizacionOrden.NoRequiere, o.Autorizacion);
            Assert.Equal(4, o.DiasEstimados);
        }

        [Fact]
        public void UnDictamenConCompraPasaElGastoAValidarYLaOrdenEspera()
        {
            var o = En(EstadoOrden.EnDiagnostico);

            o.RegistrarDictamen(requiereCompra: true, diasEstimados: 10);

            Assert.Equal(EstadoOrden.EnDiagnostico, o.Estado);
            Assert.Equal(AutorizacionOrden.PorValidar, o.Autorizacion);
            Assert.Equal(10, o.DiasEstimados);
        }

        [Theory]
        [InlineData(0)]
        [InlineData(-1)]
        [InlineData(366)]
        public void LosDiasEstimadosVanDe1A365(int dias)
        {
            var o = En(EstadoOrden.EnDiagnostico);

            Assert.Throws<ArgumentOutOfRangeException>(() => o.RegistrarDictamen(false, dias));
            Assert.Equal(EstadoOrden.EnDiagnostico, o.Estado);
            Assert.Null(o.DiasEstimados);
        }

        [Theory]
        [InlineData(EstadoOrden.PorAsignar)]
        [InlineData(EstadoOrden.Asignada)]
        [InlineData(EstadoOrden.EnProceso)]
        [InlineData(EstadoOrden.FinalizadaTecnico)]
        [InlineData(EstadoOrden.Cerrada)]
        public void UnDictamenFueraDelDiagnosticoLanza(EstadoOrden origen)
        {
            Assert.Throws<InvalidOperationException>(() => En(origen).RegistrarDictamen(false, 2));
        }

        // ---------- Ejecución ----------

        [Fact]
        public void PausarYReanudarAlternanEnProcesoYEnPausa()
        {
            var o = En(EstadoOrden.EnProceso);

            o.Pausar();
            Assert.Equal(EstadoOrden.EnPausa, o.Estado);
            o.Reanudar();
            Assert.Equal(EstadoOrden.EnProceso, o.Estado);
        }

        [Fact]
        public void PausarSoloEnProcesoYReanudarSoloEnPausa()
        {
            foreach (var origen in Enum.GetValues<EstadoOrden>().Where(e => e != EstadoOrden.EnProceso))
                Assert.Throws<InvalidOperationException>(() => En(origen).Pausar());
            foreach (var origen in Enum.GetValues<EstadoOrden>().Where(e => e != EstadoOrden.EnPausa))
                Assert.Throws<InvalidOperationException>(() => En(origen).Reanudar());
        }

        [Theory]
        [InlineData(AutorizacionOrden.NoRequiere)]
        [InlineData(AutorizacionOrden.Autorizada)]
        public void FinalizarGuardaLoQueSeHizoYPasaAFinalizadaTecnico(AutorizacionOrden autorizacion)
        {
            var o = En(EstadoOrden.EnProceso, autorizacion);

            o.Finalizar("Se cambió la lámpara");

            Assert.Equal(EstadoOrden.FinalizadaTecnico, o.Estado);
            Assert.Equal("Se cambió la lámpara", o.TrabajoRealizado);
        }

        [Theory]
        [InlineData(AutorizacionOrden.PorValidar)]
        [InlineData(AutorizacionOrden.PorVoBo)]
        [InlineData(AutorizacionOrden.PorPresupuesto)]
        [InlineData(AutorizacionOrden.Rechazada)]
        public void FinalizarConElGastoPendienteORechazadoLanza(AutorizacionOrden autorizacion)
        {
            var o = En(EstadoOrden.EnProceso, autorizacion);

            Assert.Throws<InvalidOperationException>(() => o.Finalizar("Hecho"));
            Assert.Equal(EstadoOrden.EnProceso, o.Estado);
            Assert.Null(o.TrabajoRealizado);
        }

        [Fact]
        public void FinalizarFueraDeEnProcesoOSinTextoOPasadoDe1000Lanza()
        {
            foreach (var origen in Enum.GetValues<EstadoOrden>().Where(e => e != EstadoOrden.EnProceso))
                Assert.Throws<InvalidOperationException>(() => En(origen).Finalizar("Hecho"));
            Assert.Throws<ArgumentException>(() => En(EstadoOrden.EnProceso).Finalizar("  "));
            Assert.Throws<ArgumentException>(() => En(EstadoOrden.EnProceso).Finalizar(new string('a', 1001)));
            En(EstadoOrden.EnProceso).Finalizar(new string('a', 1000));
        }

        // ---------- Autorización del gasto ----------

        [Fact]
        public void LaAutorizacionAvanzaPasoAPaso()
        {
            var o = En(EstadoOrden.EnDiagnostico, AutorizacionOrden.PorValidar);

            o.AvanzarAutorizacion(AutorizacionOrden.PorValidar, AutorizacionOrden.PorVoBo);
            Assert.Equal(AutorizacionOrden.PorVoBo, o.Autorizacion);
            o.AvanzarAutorizacion(AutorizacionOrden.PorVoBo, AutorizacionOrden.PorPresupuesto);
            Assert.Equal(AutorizacionOrden.PorPresupuesto, o.Autorizacion);
        }

        [Fact]
        public void LaAutorizacionNoSalta()
        {
            var o = En(EstadoOrden.EnDiagnostico, AutorizacionOrden.PorValidar);

            // De validar no se puede ir directo a presupuesto ni a autorizada, ni avanzar desde un paso en el que no está
            Assert.Throws<ArgumentException>(() => o.AvanzarAutorizacion(AutorizacionOrden.PorValidar, AutorizacionOrden.PorPresupuesto));
            Assert.Throws<ArgumentException>(() => o.AvanzarAutorizacion(AutorizacionOrden.PorValidar, AutorizacionOrden.Autorizada));
            Assert.Throws<InvalidOperationException>(() => o.AvanzarAutorizacion(AutorizacionOrden.PorVoBo, AutorizacionOrden.PorPresupuesto));
            Assert.Equal(AutorizacionOrden.PorValidar, o.Autorizacion);
        }

        [Fact]
        public void AutorizarFijaPartidaMontoYMandaLaOrdenAEnProceso()
        {
            var o = En(EstadoOrden.EnDiagnostico, AutorizacionOrden.PorPresupuesto);

            o.Autorizar("35101", 1500.50m);

            Assert.Equal(AutorizacionOrden.Autorizada, o.Autorizacion);
            Assert.Equal(EstadoOrden.EnProceso, o.Estado);
            Assert.Equal("35101", o.Partida);
            Assert.Equal(1500.50m, o.MontoAutorizado);
        }

        [Theory]
        [InlineData("1234")]
        [InlineData("123456")]
        [InlineData("12a45")]
        [InlineData("")]
        [InlineData(null)]
        public void AutorizarConPartidaInvalidaLanzaYNoCambiaNada(string? partida)
        {
            var o = En(EstadoOrden.EnDiagnostico, AutorizacionOrden.PorPresupuesto);

            Assert.Throws<ArgumentException>(() => o.Autorizar(partida!, 100m));
            Assert.Equal(AutorizacionOrden.PorPresupuesto, o.Autorizacion);
            Assert.Null(o.Partida);
        }

        [Theory]
        [InlineData(0)]
        [InlineData(-5)]
        public void AutorizarConMontoNoPositivoLanza(int monto)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => En(EstadoOrden.EnDiagnostico, AutorizacionOrden.PorPresupuesto).Autorizar("35101", monto));
        }

        [Theory]
        [InlineData(AutorizacionOrden.NoRequiere)]
        [InlineData(AutorizacionOrden.PorValidar)]
        [InlineData(AutorizacionOrden.PorVoBo)]
        [InlineData(AutorizacionOrden.Autorizada)]
        [InlineData(AutorizacionOrden.Rechazada)]
        public void AutorizarFueraDelPasoDePresupuestoLanza(AutorizacionOrden autorizacion)
        {
            var o = En(EstadoOrden.EnDiagnostico, autorizacion);

            Assert.Throws<InvalidOperationException>(() => o.Autorizar("35101", 100m));
            Assert.Null(o.Partida);
        }

        [Theory]
        [InlineData(AutorizacionOrden.PorValidar)]
        [InlineData(AutorizacionOrden.PorVoBo)]
        [InlineData(AutorizacionOrden.PorPresupuesto)]
        public void CualquieraDeLosTresPasosPuedeRechazar(AutorizacionOrden paso)
        {
            var o = En(EstadoOrden.EnDiagnostico, paso);

            o.RechazarAutorizacion();

            Assert.Equal(AutorizacionOrden.Rechazada, o.Autorizacion);
        }

        [Theory]
        [InlineData(AutorizacionOrden.NoRequiere)]
        [InlineData(AutorizacionOrden.Autorizada)]
        [InlineData(AutorizacionOrden.Rechazada)]
        public void RechazarFueraDeUnPasoLanza(AutorizacionOrden autorizacion)
        {
            Assert.Throws<InvalidOperationException>(() => En(EstadoOrden.EnDiagnostico, autorizacion).RechazarAutorizacion());
        }

        [Theory]
        [InlineData(TipoEjecucion.Interno, AutorizacionOrden.PorValidar)]
        [InlineData(TipoEjecucion.Externo, AutorizacionOrden.PorVoBo)]
        public void ReabrirVuelveAlPrincipioSegunSeaInternaOExterna(TipoEjecucion ejecucion, AutorizacionOrden esperado)
        {
            var o = En(EstadoOrden.EnDiagnostico, AutorizacionOrden.Rechazada, ejecucion);

            o.ReabrirAutorizacion();

            Assert.Equal(esperado, o.Autorizacion);
        }

        [Fact]
        public void CancelarPorRechazoCancelaLaOrdenYDejaLaAutorizacionRechazada()
        {
            var o = En(EstadoOrden.EnDiagnostico, AutorizacionOrden.Rechazada);

            o.CancelarPorRechazo();

            Assert.Equal(EstadoOrden.Cancelada, o.Estado);
            Assert.Equal(AutorizacionOrden.Rechazada, o.Autorizacion);
        }

        [Theory]
        [InlineData(AutorizacionOrden.NoRequiere)]
        [InlineData(AutorizacionOrden.PorValidar)]
        [InlineData(AutorizacionOrden.Autorizada)]
        public void ReabrirYCancelarSoloConLaAutorizacionRechazada(AutorizacionOrden autorizacion)
        {
            var o = En(EstadoOrden.EnDiagnostico, autorizacion);

            Assert.Throws<InvalidOperationException>(() => o.ReabrirAutorizacion());
            Assert.Throws<InvalidOperationException>(() => o.CancelarPorRechazo());
            Assert.Equal(EstadoOrden.EnDiagnostico, o.Estado);
        }

        [Theory]
        [InlineData(EstadoOrden.PorAsignar)]
        [InlineData(EstadoOrden.EnProceso)]
        [InlineData(EstadoOrden.EnPausa)]
        [InlineData(EstadoOrden.FinalizadaTecnico)]
        [InlineData(EstadoOrden.Cerrada)]
        [InlineData(EstadoOrden.Cancelada)]
        public void LaAutorizacionNoSeMueveSiLaOrdenYaNoEsperaElGasto(EstadoOrden estado)
        {
            // Una orden cancelada o en marcha no se puede reabrir ni autorizar: volvería a EnProceso sin pasar por el gasto
            Assert.Throws<InvalidOperationException>(() => En(estado, AutorizacionOrden.PorValidar).AvanzarAutorizacion(AutorizacionOrden.PorValidar, AutorizacionOrden.PorVoBo));
            Assert.Throws<InvalidOperationException>(() => En(estado, AutorizacionOrden.PorPresupuesto).Autorizar("35101", 100m));
            Assert.Throws<InvalidOperationException>(() => En(estado, AutorizacionOrden.PorValidar).RechazarAutorizacion());
            Assert.Throws<InvalidOperationException>(() => En(estado, AutorizacionOrden.Rechazada).ReabrirAutorizacion());
            Assert.Throws<InvalidOperationException>(() => En(estado, AutorizacionOrden.Rechazada).CancelarPorRechazo());
        }

        // ---------- Cierre ----------

        [Fact]
        public void CerrarGuardaQuienFirmoYCuando()
        {
            var o = En(EstadoOrden.FinalizadaTecnico);

            o.Cerrar(10, Ahora);

            Assert.Equal(EstadoOrden.Cerrada, o.Estado);
            Assert.Equal(10, o.UsuarioId_Verificador);
            Assert.Equal(Ahora, o.FechaVerificacion);
        }

        [Fact]
        public void RechazarElCierreDevuelveLaOrdenAEnProcesoSinFirma()
        {
            var o = En(EstadoOrden.FinalizadaTecnico);

            o.RechazarCierre();

            Assert.Equal(EstadoOrden.EnProceso, o.Estado);
            Assert.Null(o.FechaVerificacion);
            Assert.Null(o.UsuarioId_Verificador);
        }

        [Fact]
        public void CerrarYRechazarElCierreSoloDesdeFinalizadaTecnico()
        {
            foreach (var origen in Enum.GetValues<EstadoOrden>().Where(e => e != EstadoOrden.FinalizadaTecnico))
            {
                var o = En(origen);
                Assert.Throws<InvalidOperationException>(() => o.Cerrar(10, Ahora));
                Assert.Throws<InvalidOperationException>(() => o.RechazarCierre());
                Assert.Equal(origen, o.Estado);
                Assert.Null(o.UsuarioId_Verificador);
            }
        }

        // ---------- Ciclo completo ----------

        [Fact]
        public void UnaOrdenInternaRecorreTodoElCaminoConCompraHastaCerrarse()
        {
            var o = Interna();

            o.AsignarTecnico(5);
            o.IniciarDiagnostico();
            o.RegistrarDictamen(requiereCompra: true, diasEstimados: 3);
            o.AvanzarAutorizacion(AutorizacionOrden.PorValidar, AutorizacionOrden.PorVoBo);
            o.AvanzarAutorizacion(AutorizacionOrden.PorVoBo, AutorizacionOrden.PorPresupuesto);
            o.Autorizar("35101", 900m);
            o.Pausar();
            o.Reanudar();
            o.Finalizar("Listo");
            o.RechazarCierre();
            o.Finalizar("Corregido");
            o.Cerrar(10, Ahora);

            Assert.Equal(EstadoOrden.Cerrada, o.Estado);
            Assert.Equal(AutorizacionOrden.Autorizada, o.Autorizacion);
            Assert.Equal("Corregido", o.TrabajoRealizado);
        }

        [Fact]
        public void LaEntidadNoExponeSettersPublicosParaElEstadoNiLaAutorizacion()
        {
            // Si alguien vuelve a abrir un setter, un servicio podría saltarse las reglas de arriba
            foreach (var nombre in new[] { nameof(OrdenDeTrabajo.Estado), nameof(OrdenDeTrabajo.Autorizacion), nameof(OrdenDeTrabajo.Partida),
                nameof(OrdenDeTrabajo.MontoAutorizado), nameof(OrdenDeTrabajo.TecnicoIdAsignado), nameof(OrdenDeTrabajo.TrabajoRealizado),
                nameof(OrdenDeTrabajo.FechaVerificacion), nameof(OrdenDeTrabajo.UsuarioId_Verificador), nameof(OrdenDeTrabajo.DiasEstimados) })
                Assert.False(typeof(OrdenDeTrabajo).GetProperty(nombre)!.GetSetMethod(nonPublic: false) is not null, nombre);
        }

        // ---------- Cancelación ----------

        [Theory]
        [InlineData(EstadoOrden.PorAsignar)]
        [InlineData(EstadoOrden.Asignada)]
        [InlineData(EstadoOrden.EnDiagnostico)]
        [InlineData(EstadoOrden.EnProceso)]
        [InlineData(EstadoOrden.EnPausa)]
        [InlineData(EstadoOrden.FinalizadaTecnico)]
        public void UnaOrdenAbiertaSePuedeCancelar(EstadoOrden origen)
        {
            var o = En(origen);

            o.Cancelar();

            Assert.Equal(EstadoOrden.Cancelada, o.Estado);
        }

        [Theory]
        [InlineData(EstadoOrden.Cerrada)]
        [InlineData(EstadoOrden.Cancelada)]
        public void UnaOrdenCerradaOYaCanceladaNoSePuedeCancelar(EstadoOrden origen)
        {
            var o = En(origen);

            Assert.Throws<InvalidOperationException>(() => o.Cancelar());
            Assert.Equal(origen, o.Estado);
        }
    }
}
