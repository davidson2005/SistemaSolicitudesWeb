using SistemaSolicitudesApplication.Ordenes;
using SistemaSolicitudesCore.Entidades.Ordenes;
using SistemaSolicitudesCore.Entidades.Usuarios;
using SistemaSolicitudesInfrastructure.Data;

namespace SistemaSolicitudes.Tests.Application
{
    public class OrdenesVisiblesTests
    {
        private static readonly DateTime Ahora = RelojDePrueba.Ahora;

        private static void AgregarOrden(AplicacionDbContext contexto, int numControl, AutorizacionOrden autorizacion,
            int? tecnico, TipoEjecucion ejecucion = TipoEjecucion.Interno, params (AutorizacionOrden Paso, ResolucionAutorizacion Resolucion)[] decisiones)
        {
            contexto.OrdenesDeTrabajo.Add(new OrdenDeTrabajo
            {
                Num_control = numControl,
                Folio_Solicitud = $"SOL-26-{numControl:D3}",
                TipoServicioId = 1,
                TecnicoIdAsignado = tecnico,
                FechaRealizacion = Ahora,
                TrabajoARealizar = "Trabajo",
                Ejecucion = ejecucion,
                Autorizacion = autorizacion
            });
            foreach (var (paso, resolucion) in decisiones)
                contexto.DecisionesAutorizacion.Add(DecisionAutorizacion.Crear(numControl, paso, resolucion, 2, Ahora));
        }

        // 1 interna por validar (técnico 5); 2 externa por visto bueno; 3 en Finanzas (técnico 5); 4 autorizada;
        // 5 rechazada por el subdirector; 6 sin gasto
        private static AplicacionDbContext Escenario()
        {
            var contexto = BaseDePrueba.Nueva();
            AgregarOrden(contexto, 1, AutorizacionOrden.PorValidar, 5);
            AgregarOrden(contexto, 2, AutorizacionOrden.PorVoBo, null, TipoEjecucion.Externo,
                (AutorizacionOrden.PorValidar, ResolucionAutorizacion.Aprobada));
            AgregarOrden(contexto, 3, AutorizacionOrden.PorPresupuesto, 5, TipoEjecucion.Interno,
                (AutorizacionOrden.PorValidar, ResolucionAutorizacion.Aprobada), (AutorizacionOrden.PorVoBo, ResolucionAutorizacion.Aprobada));
            AgregarOrden(contexto, 4, AutorizacionOrden.Autorizada, 7, TipoEjecucion.Interno,
                (AutorizacionOrden.PorValidar, ResolucionAutorizacion.Aprobada), (AutorizacionOrden.PorVoBo, ResolucionAutorizacion.Aprobada),
                (AutorizacionOrden.PorPresupuesto, ResolucionAutorizacion.Aprobada));
            AgregarOrden(contexto, 5, AutorizacionOrden.Rechazada, 7, TipoEjecucion.Interno,
                (AutorizacionOrden.PorValidar, ResolucionAutorizacion.Aprobada), (AutorizacionOrden.PorVoBo, ResolucionAutorizacion.Rechazada));
            AgregarOrden(contexto, 6, AutorizacionOrden.NoRequiere, 8);
            contexto.SaveChanges();
            return contexto;
        }

        private static int[] Ve(AplicacionDbContext contexto, int? id, string? rol) =>
            OrdenesVisibles.Para(contexto, new UsuarioDePrueba(id, rol)).Select(o => o.Num_control).OrderBy(n => n).ToArray();

        [Theory]
        [InlineData(Rol.SuperAdmin)]
        [InlineData(Rol.JefeEjecutor)]
        [InlineData(Rol.JefeOficina)]
        public void LosJefesYSuperAdminVenTodas(string rol)
        {
            Assert.Equal([1, 2, 3, 4, 5, 6], Ve(Escenario(), 2, rol));
        }

        [Fact]
        public void ElSubdirectorVeLasQueEstanEnSuPasoYLasQueYaDecidio()
        {
            // 2 está en PorVoBo; 3, 4 y 5 tienen una decisión de ese paso; 1 y 6 no llegaron a él
            Assert.Equal([2, 3, 4, 5], Ve(Escenario(), 3, Rol.SubdirAdmin));
        }

        [Fact]
        public void FinanzasVeLasQueEstanEnSuPasoYLasQueYaDecidio()
        {
            Assert.Equal([3, 4], Ve(Escenario(), 4, Rol.Finanzas));
        }

        [Fact]
        public void ElTecnicoVeSoloLasQueTieneAsignadas()
        {
            Assert.Equal([1, 3], Ve(Escenario(), 5, Rol.Tecnico));
        }

        [Fact]
        public void UnTecnicoSinIdEnElTokenNoVeNada()
        {
            Assert.Empty(Ve(Escenario(), null, Rol.Tecnico));
        }

        [Theory]
        [InlineData(Rol.Solicitante)]
        [InlineData(Rol.JefeAreaSolicitante)]
        [InlineData("OTRO")]
        [InlineData(null)]
        public void LosDemasRolesNoVenNinguna(string? rol)
        {
            Assert.Empty(Ve(Escenario(), 6, rol));
        }
    }
}
