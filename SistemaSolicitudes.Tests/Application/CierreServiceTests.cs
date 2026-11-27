using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using SistemaSolicitudesApplication.Auth;
using SistemaSolicitudesApplication.Common;
using SistemaSolicitudesApplication.Ordenes;
using SistemaSolicitudesCore.Entidades.Auditoria;
using SistemaSolicitudesCore.Entidades.Ordenes;
using SistemaSolicitudesCore.Entidades.Usuarios;
using SistemaSolicitudesInfrastructure.Data;

namespace SistemaSolicitudes.Tests.Application
{
    public class CierreServiceTests
    {
        private const int NumControl = 1;
        private const int SuperAdminId = 1;
        private const int SolicitanteId = 10;
        private const int JefeAreaId = 20;
        private const int TecnicoId = 30;
        private const int JefeEjecutorId = 40;
        private const int SubdirId = 50;
        private const int FinanzasId = 60;
        private const string Contrasena = "Secreta1";

        // Hash de mentira: "hash:" más la contraseña
        private sealed class HasherDePrueba : IContrasenaHasher
        {
            public string Hashear(string contrasena) => "hash:" + contrasena;

            public VerificacionContrasena Verificar(string hash, string contrasena) =>
                hash == "hash:" + contrasena ? VerificacionContrasena.Correcta : VerificacionContrasena.Incorrecta;

            public bool EsHash(string valor) => valor.StartsWith("hash:");
        }

        private sealed record Escenario(CierreService Servicio, AplicacionDbContext Contexto, IntentosLoginService Intentos);

        private static string CorreoDe(int usuarioId) => $"u{usuarioId}@t.mx";

        // Una orden en el estado pedido y un usuario de cada rol; el servicio actúa como el usuario dado
        private static Escenario Preparar(EstadoOrden estado = EstadoOrden.FinalizadaTecnico, int? usuarioId = JefeEjecutorId,
            string? rolDelToken = Rol.JefeEjecutor, string? rolEnLaBase = null, bool activo = true, AplicacionDbContext? contexto = null)
        {
            contexto ??= BaseDePrueba.Nueva();
            var roles = new Dictionary<string, Rol>();
            int rolId = 1;
            foreach (var nombre in new[] { Rol.SuperAdmin, Rol.Solicitante, Rol.JefeAreaSolicitante, Rol.Tecnico, Rol.JefeEjecutor, Rol.SubdirAdmin, Rol.Finanzas })
            {
                roles[nombre] = new Rol { Id = rolId++, RolNombre = nombre };
                contexto.Roles.Add(roles[nombre]);
            }

            void Usuario(int id, string rol) => contexto.Usuarios.Add(new Usuario
            {
                Id = id,
                Nombre = $"Usuario{id}",
                Apellido = "Prueba",
                Correo = CorreoDe(id),
                Contrasena = "hash:" + Contrasena,
                RolId = roles[rol].Id,
                Rol = roles[rol],
                FechaCreacion = RelojDePrueba.Ahora
            });
            Usuario(SuperAdminId, Rol.SuperAdmin);
            Usuario(SolicitanteId, Rol.Solicitante);
            Usuario(JefeAreaId, Rol.JefeAreaSolicitante);
            Usuario(TecnicoId, Rol.Tecnico);
            Usuario(JefeEjecutorId, Rol.JefeEjecutor);
            Usuario(SubdirId, Rol.SubdirAdmin);
            Usuario(FinanzasId, Rol.Finanzas);

            // El que actúa puede tener en la base un rol distinto al de su token (se lo cambiaron) o estar dado de baja
            if (usuarioId is { } actua)
            {
                var existente = contexto.Usuarios.Local.Single(u => u.Id == actua);
                existente.activo = activo;
                if (rolEnLaBase is not null)
                {
                    existente.Rol = roles[rolEnLaBase];
                    existente.RolId = roles[rolEnLaBase].Id;
                }
            }

            contexto.OrdenesDeTrabajo.Add(new OrdenDePrueba
            {
                Num_control = NumControl,
                Folio_Solicitud = "SOL-26-001",
                TipoServicioId = 1,
                TecnicoIdAsignado = TecnicoId,
                FechaRealizacion = RelojDePrueba.Ahora,
                TrabajoARealizar = "Cambiar la lámpara",
                Estado = estado
            });
            contexto.SaveChanges();

            var intentos = new IntentosLoginService(new MemoryCache(new MemoryCacheOptions()));
            var servicio = new CierreService(contexto, new RelojDePrueba(), new UsuarioDePrueba(usuarioId, rolDelToken),
                new HasherDePrueba(), intentos, NullLogger<CierreService>.Instance);
            return new Escenario(servicio, contexto, intentos);
        }

        private static OrdenDeTrabajo Orden(AplicacionDbContext contexto) =>
            contexto.OrdenesDeTrabajo.AsNoTracking().Single(o => o.Num_control == NumControl);

        // ---------- Cerrar ----------

        [Fact]
        public async Task ElJefeEjecutorCierraLaOrdenConSuFirmaYSuRegistro()
        {
            var e = Preparar();

            var resultado = await e.Servicio.CerrarAsync(NumControl, Contrasena);

            Assert.True(resultado.Exito);
            var orden = Orden(e.Contexto);
            Assert.Equal(EstadoOrden.Cerrada, orden.Estado);
            Assert.Equal(RelojDePrueba.Ahora, orden.FechaVerificacion);
            Assert.Equal(JefeEjecutorId, orden.UsuarioId_Verificador);
            var registro = Assert.Single(e.Contexto.Bitacora);
            Assert.Equal(AccionBitacora.OrdenCerrada, registro.Accion);
            Assert.Equal(JefeEjecutorId, registro.UsuarioId);
            Assert.Equal(EntidadBitacora.Orden, registro.Entidad);
            Assert.Equal("1", registro.Clave);
            Assert.Equal(RelojDePrueba.Ahora, registro.Fecha);
            Assert.Null(registro.Detalle);
        }

        [Fact]
        public async Task NoSeCierraLaOrdenConHerramientasPrestadasSinDevolver()
        {
            var e = Preparar();
            e.Contexto.OrdenHerramientas.Add(OrdenHerramienta.Prestar(NumControl, 1, 1, TecnicoId, RelojDePrueba.Ahora));
            await e.Contexto.SaveChangesAsync();

            var resultado = await e.Servicio.CerrarAsync(NumControl, Contrasena);

            Assert.Equal(TipoError.Conflicto, resultado.Error);
            Assert.Equal(EstadoOrden.FinalizadaTecnico, (await e.Contexto.OrdenesDeTrabajo.AsNoTracking().SingleAsync()).Estado);

            // Devuelta o perdida ya no estorban: la pérdida queda pendiente de cobro por su lado
            var prestamo = await e.Contexto.OrdenHerramientas.SingleAsync();
            prestamo.ReportarPerdida("Se perdió", 100m);
            await e.Contexto.SaveChangesAsync();
            Assert.True((await e.Servicio.CerrarAsync(NumControl, Contrasena)).Exito);
        }

        [Fact]
        public async Task AlCerrarLasPeticionesDeHerramientaSinEntregarSeRechazan()
        {
            var e = Preparar();
            e.Contexto.OrdenHerramientas.Add(OrdenHerramienta.Solicitar(NumControl, 1, 1, TecnicoId, RelojDePrueba.Ahora));
            await e.Contexto.SaveChangesAsync();

            Assert.True((await e.Servicio.CerrarAsync(NumControl, Contrasena)).Exito);

            var peticion = await e.Contexto.OrdenHerramientas.AsNoTracking().SingleAsync();
            Assert.Equal((EstadoPrestamo.Rechazada, "La orden se cerró antes de la entrega."), (peticion.Estado, peticion.Observaciones));
        }

        [Fact]
        public async Task SuperAdminTambienPuedeCerrar()
        {
            var e = Preparar(usuarioId: SuperAdminId, rolDelToken: Rol.SuperAdmin);

            Assert.True((await e.Servicio.CerrarAsync(NumControl, Contrasena)).Exito);
            Assert.Equal(SuperAdminId, Orden(e.Contexto).UsuarioId_Verificador);
        }

        [Theory]
        [InlineData(SolicitanteId, Rol.Solicitante)]            // el solicitante ya no cierra (David, 2026-11-26)
        [InlineData(JefeAreaId, Rol.JefeAreaSolicitante)]       // ni el jefe de su área
        [InlineData(TecnicoId, Rol.Tecnico)]                    // ni el técnico: no cierra su propio trabajo
        [InlineData(SubdirId, Rol.SubdirAdmin)]
        [InlineData(FinanzasId, Rol.Finanzas)]
        public async Task QuienNoEsJefeEjecutorNiAdministradorEsProhibidoYNadaCambia(int usuarioId, string rol)
        {
            var e = Preparar(usuarioId: usuarioId, rolDelToken: rol);

            var resultado = await e.Servicio.CerrarAsync(NumControl, Contrasena);

            Assert.Equal(TipoError.Prohibido, resultado.Error);
            Assert.Equal(EstadoOrden.FinalizadaTecnico, Orden(e.Contexto).Estado);
            Assert.Null(Orden(e.Contexto).FechaVerificacion);
            Assert.Empty(e.Contexto.Bitacora);
        }

        [Fact]
        public async Task UnTokenSinIdPideVolverAIniciarSesion()
        {
            var e = Preparar(usuarioId: null);

            Assert.Equal(TipoError.NoAutorizado, (await e.Servicio.CerrarAsync(NumControl, Contrasena)).Error);
        }

        [Fact]
        public async Task SiLaCuentaYaNoEstaActivaNoPuedeCerrarConUnTokenVigente()
        {
            var e = Preparar(activo: false);

            Assert.Equal(TipoError.NoAutorizado, (await e.Servicio.CerrarAsync(NumControl, Contrasena)).Error);
            Assert.Equal(EstadoOrden.FinalizadaTecnico, Orden(e.Contexto).Estado);
        }

        [Fact]
        public async Task SiLeCambiaronElRolEnLaBaseSuTokenViejoNoSirve()
        {
            // El token dice JEFE_EJECUTOR pero en la base ya es TECNICO
            var e = Preparar(rolDelToken: Rol.JefeEjecutor, rolEnLaBase: Rol.Tecnico);

            Assert.Equal(TipoError.NoAutorizado, (await e.Servicio.CerrarAsync(NumControl, Contrasena)).Error);
            Assert.Equal(EstadoOrden.FinalizadaTecnico, Orden(e.Contexto).Estado);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        public async Task SinContrasenaEsInvalidoYNoTocaLaOrden(string? contrasena)
        {
            var e = Preparar();

            Assert.Equal(TipoError.Invalido, (await e.Servicio.CerrarAsync(NumControl, contrasena)).Error);
            Assert.Equal(EstadoOrden.FinalizadaTecnico, Orden(e.Contexto).Estado);
        }

        [Fact]
        public async Task UnaContrasenaGigantePasaDe256CaracteresSeRechazaSinContarComoIntento()
        {
            var e = Preparar();

            var resultado = await e.Servicio.CerrarAsync(NumControl, new string('a', 257));

            Assert.Equal(TipoError.Invalido, resultado.Error);
            Assert.Null(e.Intentos.TiempoBloqueoRestante(CorreoDe(JefeEjecutorId), IIntentosLoginService.AmbitoCierre));
            // Pasarse de largo no cuenta como intento: con muchos así el cierre correcto sigue funcionando
            // (257 es el primer largo que se rechaza; 256 todavía se compara con la contraseña guardada)
            for (var i = 0; i < 6; i++) await e.Servicio.CerrarAsync(NumControl, new string('a', 257));
            Assert.True((await e.Servicio.CerrarAsync(NumControl, Contrasena)).Exito);
        }

        [Fact]
        public async Task UnaContrasenaIncorrectaEsInvalidaYLaOrdenSigueSinCerrar()
        {
            var e = Preparar();

            var resultado = await e.Servicio.CerrarAsync(NumControl, "otra");

            Assert.Equal(TipoError.Invalido, resultado.Error);
            Assert.Equal("La contraseña no es correcta.", resultado.Mensaje);
            Assert.Equal(EstadoOrden.FinalizadaTecnico, Orden(e.Contexto).Estado);
            Assert.Null(Orden(e.Contexto).UsuarioId_Verificador);
            Assert.Empty(e.Contexto.Bitacora);
        }

        [Fact]
        public async Task AlQuintoFalloSeBloqueaElCierrePeroNoElInicioDeSesion()
        {
            var e = Preparar();

            for (var i = 1; i < IntentosLoginService.MaximoIntentos; i++)
                Assert.Equal(TipoError.Invalido, (await e.Servicio.CerrarAsync(NumControl, "mala")).Error);
            var quinto = await e.Servicio.CerrarAsync(NumControl, "mala");

            Assert.Equal(TipoError.DemasiadosIntentos, quinto.Error);
            // Ya bloqueado: ni siquiera la contraseña correcta cierra
            Assert.Equal(TipoError.DemasiadosIntentos, (await e.Servicio.CerrarAsync(NumControl, Contrasena)).Error);
            Assert.Equal(EstadoOrden.FinalizadaTecnico, Orden(e.Contexto).Estado);
            // El contador del login de la misma cuenta sigue en cero
            Assert.Null(e.Intentos.TiempoBloqueoRestante(CorreoDe(JefeEjecutorId)));
        }

        [Fact]
        public async Task LosFallosDelLoginNoBloqueanElCierre()
        {
            var e = Preparar();

            for (var i = 0; i < IntentosLoginService.MaximoIntentos; i++)
                e.Intentos.RegistrarFallo(CorreoDe(JefeEjecutorId));
            Assert.NotNull(e.Intentos.TiempoBloqueoRestante(CorreoDe(JefeEjecutorId)));

            Assert.True((await e.Servicio.CerrarAsync(NumControl, Contrasena)).Exito);
        }

        [Fact]
        public async Task UnCierreCorrectoReiniciaElContadorDeFallos()
        {
            var e = Preparar();
            var correo = CorreoDe(JefeEjecutorId);
            for (var i = 1; i < IntentosLoginService.MaximoIntentos; i++)
                await e.Servicio.CerrarAsync(NumControl, "mala");
            Assert.True((await e.Servicio.CerrarAsync(NumControl, Contrasena)).Exito);

            // Si el contador no se hubiera reiniciado, el primero de estos ya sería el quinto fallo y bloquearía
            for (var i = 1; i < IntentosLoginService.MaximoIntentos; i++)
                Assert.False(e.Intentos.RegistrarFallo(correo, IIntentosLoginService.AmbitoCierre));
        }

        [Theory]
        [InlineData(EstadoOrden.PorAsignar)]
        [InlineData(EstadoOrden.Asignada)]
        [InlineData(EstadoOrden.EnDiagnostico)]
        [InlineData(EstadoOrden.EnProceso)]
        [InlineData(EstadoOrden.EnPausa)]
        [InlineData(EstadoOrden.Cerrada)]
        [InlineData(EstadoOrden.Cancelada)]
        public async Task CerrarFueraDeFinalizadaTecnicoEsConflicto(EstadoOrden estado)
        {
            var e = Preparar(estado);

            var resultado = await e.Servicio.CerrarAsync(NumControl, Contrasena);

            Assert.Equal(TipoError.Conflicto, resultado.Error);
            Assert.Equal(estado, Orden(e.Contexto).Estado);
            Assert.Empty(e.Contexto.Bitacora);
        }

        [Fact]
        public async Task UnaOrdenQueNoExisteEsNoEncontrada()
        {
            var e = Preparar();

            Assert.Equal(TipoError.NoEncontrado, (await e.Servicio.CerrarAsync(99, Contrasena)).Error);
        }

        [Fact]
        public async Task CerrarDosVecesNoCierraDosVeces()
        {
            var e = Preparar();

            Assert.True((await e.Servicio.CerrarAsync(NumControl, Contrasena)).Exito);
            Assert.Equal(TipoError.Conflicto, (await e.Servicio.CerrarAsync(NumControl, Contrasena)).Error);
            Assert.Single(e.Contexto.Bitacora);
        }

        [Fact]
        public async Task UnaDbUpdateConcurrencyExceptionAlGuardarDaConflictoSinLanzar()
        {
            var contexto = new ContextoQueFalla(BaseDePrueba.Opciones());
            var e = Preparar(contexto: contexto);
            contexto.Falla = new DbUpdateConcurrencyException("otra petición");

            var resultado = await e.Servicio.CerrarAsync(NumControl, Contrasena);

            Assert.Equal(TipoError.Conflicto, resultado.Error);
            Assert.Contains("cambió", resultado.Mensaje);
        }

        [Fact]
        public async Task UnaFallaDeLaBaseAlGuardarSeVuelveConflictoConMensajeGeneral()
        {
            var contexto = new ContextoQueFalla(BaseDePrueba.Opciones());
            var e = Preparar(contexto: contexto);
            contexto.Falla = new DbUpdateException("timeout", new Exception("detalle interno"));

            var resultado = await e.Servicio.CerrarAsync(NumControl, Contrasena);

            Assert.Equal(TipoError.Conflicto, resultado.Error);
            Assert.DoesNotContain("detalle interno", resultado.Mensaje);
        }

        // ---------- Rechazar ----------

        [Fact]
        public async Task RechazarDevuelveLaOrdenAEnProcesoConElMotivoEnLaBitacora()
        {
            var e = Preparar();

            var resultado = await e.Servicio.RechazarAsync(NumControl, "  Sigue sin prender  ");

            Assert.True(resultado.Exito);
            var orden = Orden(e.Contexto);
            Assert.Equal(EstadoOrden.EnProceso, orden.Estado);
            Assert.Null(orden.FechaVerificacion);
            Assert.Null(orden.UsuarioId_Verificador);
            var registro = Assert.Single(e.Contexto.Bitacora);
            Assert.Equal(AccionBitacora.CierreRechazado, registro.Accion);
            Assert.Equal("Sigue sin prender", registro.Detalle);
            Assert.Equal(JefeEjecutorId, registro.UsuarioId);
            Assert.Equal(RelojDePrueba.Ahora, registro.Fecha);
        }

        [Fact]
        public async Task RechazarNoPideContrasenaYSuperAdminTambienPuede()
        {
            var e = Preparar(usuarioId: SuperAdminId, rolDelToken: Rol.SuperAdmin);

            Assert.True((await e.Servicio.RechazarAsync(NumControl, "Mal terminado")).Exito);
            Assert.Equal(EstadoOrden.EnProceso, Orden(e.Contexto).Estado);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("     ")]
        public async Task RechazarSinMotivoEsInvalidoYNoTocaLaOrden(string? motivo)
        {
            var e = Preparar();

            Assert.Equal(TipoError.Invalido, (await e.Servicio.RechazarAsync(NumControl, motivo)).Error);
            Assert.Equal(EstadoOrden.FinalizadaTecnico, Orden(e.Contexto).Estado);
            Assert.Empty(e.Contexto.Bitacora);
        }

        [Fact]
        public async Task RechazarAceptaMotivoDe500PeroNoDe501()
        {
            var e = Preparar();

            Assert.Equal(TipoError.Invalido, (await e.Servicio.RechazarAsync(NumControl, new string('a', 501))).Error);
            Assert.Equal(EstadoOrden.FinalizadaTecnico, Orden(e.Contexto).Estado);

            // Los espacios de los extremos no cuentan: se mide ya recortado
            Assert.True((await e.Servicio.RechazarAsync(NumControl, " " + new string('a', 500) + " ")).Exito);
        }

        [Theory]
        [InlineData(SolicitanteId, Rol.Solicitante)]
        [InlineData(JefeAreaId, Rol.JefeAreaSolicitante)]
        [InlineData(TecnicoId, Rol.Tecnico)]
        public async Task RechazarSinSerJefeEjecutorOAdministradorEsProhibido(int usuarioId, string rol)
        {
            var e = Preparar(usuarioId: usuarioId, rolDelToken: rol);

            Assert.Equal(TipoError.Prohibido, (await e.Servicio.RechazarAsync(NumControl, "No")).Error);
            Assert.Equal(EstadoOrden.FinalizadaTecnico, Orden(e.Contexto).Estado);
        }

        [Fact]
        public async Task RechazarConElRolCambiadoEnLaBaseNoSirve()
        {
            var e = Preparar(rolDelToken: Rol.JefeEjecutor, rolEnLaBase: Rol.Tecnico);

            Assert.Equal(TipoError.NoAutorizado, (await e.Servicio.RechazarAsync(NumControl, "No")).Error);
        }

        [Theory]
        [InlineData(EstadoOrden.EnProceso)]
        [InlineData(EstadoOrden.EnPausa)]
        [InlineData(EstadoOrden.Cerrada)]
        [InlineData(EstadoOrden.Cancelada)]
        public async Task RechazarFueraDeFinalizadaTecnicoEsConflicto(EstadoOrden estado)
        {
            var e = Preparar(estado);

            Assert.Equal(TipoError.Conflicto, (await e.Servicio.RechazarAsync(NumControl, "No")).Error);
            Assert.Equal(estado, Orden(e.Contexto).Estado);
        }

        [Fact]
        public async Task TrasUnRechazoElTecnicoPuedeVolverAFinalizarYElJefeEjecutorCerrar()
        {
            var e = Preparar();

            await e.Servicio.RechazarAsync(NumControl, "Falta pintar");
            Assert.Equal(EstadoOrden.EnProceso, Orden(e.Contexto).Estado);
            // El técnico vuelve a finalizar (lo hace EjecucionService; aquí se usa el mismo método de la entidad)
            var orden = e.Contexto.OrdenesDeTrabajo.Single();
            orden.Finalizar("Corregido");
            await e.Contexto.SaveChangesAsync();

            Assert.True((await e.Servicio.CerrarAsync(NumControl, Contrasena)).Exito);
            Assert.Equal(EstadoOrden.Cerrada, Orden(e.Contexto).Estado);
            Assert.Equal(2, e.Contexto.Bitacora.Count());
        }
    }
}
