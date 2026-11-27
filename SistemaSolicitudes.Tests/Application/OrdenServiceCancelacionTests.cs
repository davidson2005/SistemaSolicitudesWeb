using Microsoft.EntityFrameworkCore;
using SistemaSolicitudesApplication.Common;
using SistemaSolicitudesApplication.Ordenes;
using SistemaSolicitudesCore.Entidades.Auditoria;
using SistemaSolicitudesCore.Entidades.Ordenes;
using SistemaSolicitudesCore.Entidades.Usuarios;
using SistemaSolicitudesInfrastructure.Data;

namespace SistemaSolicitudes.Tests.Application
{
    public class OrdenServiceCancelacionTests
    {
        private const int NumControl = 1;
        private const int SuperAdminId = 1, JefeEjecutorId = 2, TecnicoId = 3, SolicitanteId = 4, JefeAreaId = 5;
        private static readonly DateTime Ahora = RelojDePrueba.Ahora;

        private static (OrdenService Servicio, AplicacionDbContext Contexto) Preparar(EstadoOrden estado = EstadoOrden.EnProceso,
            int? usuarioId = JefeEjecutorId, string? rol = Rol.JefeEjecutor, string? rolEnLaBase = null, bool activo = true,
            EstadoPrestamo? prestamo = null, AplicacionDbContext? contexto = null)
        {
            contexto ??= BaseDePrueba.Nueva();
            var roles = new Dictionary<string, Rol>();
            foreach (var nombre in new[] { Rol.SuperAdmin, Rol.JefeEjecutor, Rol.Tecnico, Rol.Solicitante, Rol.JefeAreaSolicitante })
            {
                roles[nombre] = new Rol { Id = roles.Count + 1, RolNombre = nombre };
                contexto.Roles.Add(roles[nombre]);
            }
            foreach (var (id, nombre) in new[] { (SuperAdminId, Rol.SuperAdmin), (JefeEjecutorId, Rol.JefeEjecutor), (TecnicoId, Rol.Tecnico),
                (SolicitanteId, Rol.Solicitante), (JefeAreaId, Rol.JefeAreaSolicitante) })
            {
                var rolDelUsuario = roles[id == usuarioId && rolEnLaBase is not null ? rolEnLaBase : nombre];
                contexto.Usuarios.Add(new Usuario
                {
                    Id = id, Nombre = $"U{id}", Apellido = "Prueba", Rol = rolDelUsuario, RolId = rolDelUsuario.Id,
                    FechaCreacion = Ahora, activo = id != usuarioId || activo
                });
            }
            contexto.OrdenesDeTrabajo.Add(new OrdenDePrueba
            {
                Num_control = NumControl, Folio_Solicitud = "SOL-26-001", TipoServicioId = 1, TecnicoIdAsignado = TecnicoId,
                FechaRealizacion = Ahora, TrabajoARealizar = "Reparar", Estado = estado
            });
            if (prestamo is { } estadoPrestamo)
                contexto.OrdenHerramientas.Add(new OrdenHerramienta
                {
                    Num_Control = NumControl, Cod_Herramientas = 1, Cantidad_Utilizada = 1, TecnicoId = TecnicoId, FechaPrestamo = Ahora, Estado = estadoPrestamo
                });
            contexto.SaveChanges();
            return (new OrdenService(contexto, new RelojDePrueba(), new UsuarioDePrueba(usuarioId, rol)), contexto);
        }

        private static OrdenDeTrabajo Orden(AplicacionDbContext c) => c.OrdenesDeTrabajo.AsNoTracking().Single(o => o.Num_control == NumControl);

        [Fact]
        public async Task AlCancelarLasPeticionesDeHerramientaSinEntregarSeRechazan()
        {
            var (servicio, contexto) = Preparar(EstadoOrden.EnProceso);
            contexto.OrdenHerramientas.Add(OrdenHerramienta.Solicitar(NumControl, 1, 1, TecnicoId, Ahora));
            await contexto.SaveChangesAsync();

            Assert.True((await servicio.CancelarAsync(NumControl, "Ya no se necesita")).Exito);

            var peticion = await contexto.OrdenHerramientas.AsNoTracking().SingleAsync();
            Assert.Equal((EstadoPrestamo.Rechazada, "La orden se canceló antes de la entrega."), (peticion.Estado, peticion.Observaciones));
        }

        [Theory]
        [InlineData(EstadoOrden.PorAsignar)]
        [InlineData(EstadoOrden.Asignada)]
        [InlineData(EstadoOrden.EnDiagnostico)]
        [InlineData(EstadoOrden.EnProceso)]
        [InlineData(EstadoOrden.EnPausa)]
        [InlineData(EstadoOrden.FinalizadaTecnico)]
        public async Task ElJefeEjecutorCancelaCualquierOrdenAbiertaConSuMotivoEnLaBitacora(EstadoOrden estado)
        {
            var (servicio, contexto) = Preparar(estado);

            var resultado = await servicio.CancelarAsync(NumControl, "  Ya no se necesita  ");

            Assert.True(resultado.Exito);
            Assert.Equal(EstadoOrden.Cancelada, Orden(contexto).Estado);
            var registro = Assert.Single(contexto.Bitacora);
            Assert.Equal(AccionBitacora.OrdenCancelada, registro.Accion);
            Assert.Equal("Ya no se necesita", registro.Detalle);
            Assert.Equal(JefeEjecutorId, registro.UsuarioId);
            Assert.Equal(EntidadBitacora.Orden, registro.Entidad);
            Assert.Equal("1", registro.Clave);
            Assert.Equal(Ahora, registro.Fecha);
        }

        [Fact]
        public async Task SuperAdminTambienPuedeCancelar()
        {
            var (servicio, contexto) = Preparar(usuarioId: SuperAdminId, rol: Rol.SuperAdmin);

            Assert.True((await servicio.CancelarAsync(NumControl, "Duplicada")).Exito);
            Assert.Equal(EstadoOrden.Cancelada, Orden(contexto).Estado);
        }

        [Theory]
        [InlineData(EstadoOrden.Cerrada)]
        [InlineData(EstadoOrden.Cancelada)]
        public async Task UnaOrdenCerradaOYaCanceladaDaConflicto(EstadoOrden estado)
        {
            var (servicio, contexto) = Preparar(estado);

            Assert.Equal(TipoError.Conflicto, (await servicio.CancelarAsync(NumControl, "No")).Error);
            Assert.Equal(estado, Orden(contexto).Estado);
            Assert.Empty(contexto.Bitacora);
        }

        [Theory]
        [InlineData(EstadoPrestamo.Prestada)]
        public async Task ConHerramientasPrestadasSinDevolverNoSeCancela(EstadoPrestamo prestamo)
        {
            var (servicio, contexto) = Preparar(prestamo: prestamo);

            var resultado = await servicio.CancelarAsync(NumControl, "No");

            Assert.Equal(TipoError.Conflicto, resultado.Error);
            Assert.Contains("herramientas prestadas", resultado.Mensaje);
            Assert.Equal(EstadoOrden.EnProceso, Orden(contexto).Estado);
        }

        [Theory]
        [InlineData(EstadoPrestamo.Devuelta)]
        [InlineData(EstadoPrestamo.Perdida)]
        [InlineData(EstadoPrestamo.Cobrada)]
        public async Task UnPrestamoYaCerradoNoImpideCancelar(EstadoPrestamo prestamo)
        {
            var (servicio, contexto) = Preparar(prestamo: prestamo);

            Assert.True((await servicio.CancelarAsync(NumControl, "No")).Exito);
            Assert.Equal(EstadoOrden.Cancelada, Orden(contexto).Estado);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("    ")]
        public async Task SinMotivoEsInvalidoYNoTocaLaOrden(string? motivo)
        {
            var (servicio, contexto) = Preparar();

            Assert.Equal(TipoError.Invalido, (await servicio.CancelarAsync(NumControl, motivo)).Error);
            Assert.Equal(EstadoOrden.EnProceso, Orden(contexto).Estado);
            Assert.Empty(contexto.Bitacora);
        }

        [Fact]
        public async Task AceptaMotivoDe500PeroNoDe501()
        {
            var (servicio, contexto) = Preparar();

            Assert.Equal(TipoError.Invalido, (await servicio.CancelarAsync(NumControl, new string('a', 501))).Error);
            Assert.Equal(EstadoOrden.EnProceso, Orden(contexto).Estado);
            Assert.True((await servicio.CancelarAsync(NumControl, " " + new string('a', 500) + " ")).Exito);
        }

        [Theory]
        [InlineData(SolicitanteId, Rol.Solicitante)]
        [InlineData(JefeAreaId, Rol.JefeAreaSolicitante)]
        [InlineData(TecnicoId, Rol.Tecnico)]
        public async Task SoloElJefeEjecutorOElAdministradorCancelan(int usuarioId, string rol)
        {
            var (servicio, contexto) = Preparar(usuarioId: usuarioId, rol: rol);

            Assert.Equal(TipoError.Prohibido, (await servicio.CancelarAsync(NumControl, "No")).Error);
            Assert.Equal(EstadoOrden.EnProceso, Orden(contexto).Estado);
        }

        [Fact]
        public async Task UnTokenSinIdPideVolverAIniciarSesion()
        {
            var (servicio, _) = Preparar(usuarioId: null);

            Assert.Equal(TipoError.NoAutorizado, (await servicio.CancelarAsync(NumControl, "No")).Error);
        }

        [Fact]
        public async Task UnaCuentaDadaDeBajaOConElRolCambiadoEnLaBaseNoCancelaConUnTokenVigente()
        {
            var (inactiva, contextoInactiva) = Preparar(activo: false);
            Assert.Equal(TipoError.NoAutorizado, (await inactiva.CancelarAsync(NumControl, "No")).Error);
            Assert.Equal(EstadoOrden.EnProceso, Orden(contextoInactiva).Estado);

            var (otroRol, contextoOtroRol) = Preparar(rolEnLaBase: Rol.Tecnico);
            Assert.Equal(TipoError.NoAutorizado, (await otroRol.CancelarAsync(NumControl, "No")).Error);
            Assert.Equal(EstadoOrden.EnProceso, Orden(contextoOtroRol).Estado);
        }

        [Fact]
        public async Task UnaOrdenQueNoExisteEsNoEncontrada()
        {
            var (servicio, _) = Preparar();

            Assert.Equal(TipoError.NoEncontrado, (await servicio.CancelarAsync(99, "No")).Error);
        }

        [Fact]
        public async Task SiOtraPeticionYaMovioLaOrdenElGuardadoDaConflictoSinLanzar()
        {
            var contexto = new ContextoQueFalla(BaseDePrueba.Opciones());
            var (servicio, _) = Preparar(contexto: contexto);
            contexto.Falla = new DbUpdateConcurrencyException("otra petición");

            var resultado = await servicio.CancelarAsync(NumControl, "No");

            Assert.Equal(TipoError.Conflicto, resultado.Error);
            Assert.Contains("cambió", resultado.Mensaje);
        }
    }
}
