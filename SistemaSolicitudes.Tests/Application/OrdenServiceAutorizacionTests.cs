using Microsoft.EntityFrameworkCore;
using SistemaSolicitudesApplication.Common;
using SistemaSolicitudesApplication.Ordenes;
using SistemaSolicitudesCore.Entidades.Auditoria;
using SistemaSolicitudesCore.Entidades.Catalogos;
using SistemaSolicitudesCore.Entidades.Ordenes;
using SistemaSolicitudesCore.Entidades.Solicitudes;
using SistemaSolicitudesCore.Entidades.Usuarios;
using SistemaSolicitudesInfrastructure.Data;

namespace SistemaSolicitudes.Tests.Application
{
    // Cómo nace la orden según el gasto: la externa siempre pasa por la autorización completa
    public class OrdenServiceAutorizacionTests
    {
        private const int JefeId = 2;
        private static readonly DateTime Ahora = RelojDePrueba.Ahora;

        private static (OrdenService Servicio, AplicacionDbContext Contexto) Preparar()
        {
            var contexto = BaseDePrueba.Nueva();
            contexto.TiposDeServicio.Add(new TipoServicio { Id = 1, Nombre = "Electricidad", Activo = true });
            var solicitud = Solicitud.Crear("SOL-26-001", "Falla de prueba", 1, 6, TipoEjecucion.Externo, Ahora, requiereAprobacion: false);
            solicitud.Aceptar(Ahora);
            contexto.Solicitudes.Add(solicitud);
            contexto.SaveChanges();
            return (new OrdenService(contexto, new RelojDePrueba(), new UsuarioDePrueba(JefeId, Rol.JefeEjecutor)), contexto);
        }

        private static CrearOrdenDto Datos(string ejecucion, string? proveedor = null, string? contacto = "981 555 0100") => new()
        {
            FolioSolicitud = "SOL-26-001",
            TipoServicioId = 1,
            TrabajoARealizar = "Cambiar el compresor",
            TipoGestion = "Correctivo",
            Ejecucion = ejecucion,
            ProveedorExterno = proveedor,
            ContactoProveedor = contacto
        };

        [Fact]
        public async Task UnaOrdenExternaNaceAsignadaEnPorVoBoConLaValidacionDeQuienLaCrea()
        {
            var (servicio, contexto) = Preparar();

            var resultado = await servicio.CrearAsync(Datos("Externo", "ACME"));

            Assert.True(resultado.Exito);
            var orden = await contexto.OrdenesDeTrabajo.AsNoTracking().SingleAsync();
            Assert.Equal(EstadoOrden.Asignada, orden.Estado);
            Assert.Equal(AutorizacionOrden.PorVoBo, orden.Autorizacion);
            Assert.Null(orden.TecnicoIdAsignado);

            var decision = await contexto.DecisionesAutorizacion.AsNoTracking().SingleAsync();
            Assert.Equal(orden.Num_control, decision.Num_Control);
            Assert.Equal(AutorizacionOrden.PorValidar, decision.Paso);
            Assert.Equal(ResolucionAutorizacion.Aprobada, decision.Resolucion);
            Assert.Equal(JefeId, decision.UsuarioId);
            Assert.Equal(Ahora, decision.Fecha);

            var registro = await contexto.Bitacora.AsNoTracking().SingleAsync();
            Assert.Equal(AccionBitacora.Creada, registro.Accion);
            Assert.Contains("visto bueno", registro.Detalle);
        }

        [Fact]
        public async Task UnaOrdenInternaNaceSinGastoYSinDecisiones()
        {
            var (servicio, contexto) = Preparar();

            Assert.True((await servicio.CrearAsync(Datos("Interno"))).Exito);

            var orden = await contexto.OrdenesDeTrabajo.AsNoTracking().SingleAsync();
            Assert.Equal(EstadoOrden.PorAsignar, orden.Estado);
            Assert.Equal(AutorizacionOrden.NoRequiere, orden.Autorizacion);
            Assert.Empty(contexto.DecisionesAutorizacion);
        }

        [Fact]
        public async Task UnaExternaSinProveedorNoCreaNadaNiDecision()
        {
            var (servicio, contexto) = Preparar();

            var resultado = await servicio.CrearAsync(Datos("Externo", "  "));

            Assert.Equal(TipoError.Invalido, resultado.Error);
            Assert.Empty(contexto.OrdenesDeTrabajo);
            Assert.Empty(contexto.DecisionesAutorizacion);
        }
    }
}
