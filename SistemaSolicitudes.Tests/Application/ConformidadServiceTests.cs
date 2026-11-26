using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using SistemaSolicitudesApplication.Auth;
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
    public class ConformidadServiceTests
    {
        private const int NumControl = 1;
        private const int SolicitanteId = 10;
        private const int OtroSolicitanteId = 11;
        private const int JefeDelAreaId = 20;
        private const int JefeDeOtraAreaId = 21;
        private const int TecnicoId = 30;
        private const int SuperAdminId = 1;
        private const int JefeEjecutorId = 40;
        private const int AreaDelSolicitanteId = 2;      // subárea del área 1, que dirige JefeDelAreaId
        private const string Contrasena = "Secreta1";

        // Hash de mentira: "hash:" más la contraseña
        private sealed class HasherDePrueba : IContrasenaHasher
        {
            public string Hashear(string contrasena) => "hash:" + contrasena;

            public VerificacionContrasena Verificar(string hash, string contrasena) =>
                hash == "hash:" + contrasena ? VerificacionContrasena.Correcta : VerificacionContrasena.Incorrecta;

            public bool EsHash(string valor) => valor.StartsWith("hash:");
        }

        private sealed record Escenario(ConformidadService Servicio, AplicacionDbContext Contexto, IntentosLoginService Intentos);

        private static string CorreoDe(int usuarioId) => $"u{usuarioId}@t.mx";

        // Los usuarios de la tabla de arriba, el árbol de áreas (1 -> 2) y una solicitud del SolicitanteId en la subárea 2
        // con su orden en el estado pedido. El servicio actúa como el usuario dado
        private static Escenario Preparar(EstadoOrden estado = EstadoOrden.FinalizadaTecnico, int? usuarioId = SolicitanteId,
            string? rolDelToken = Rol.Solicitante, string? rolEnLaBase = null, bool activo = true, AplicacionDbContext? contexto = null)
        {
            contexto ??= BaseDePrueba.Nueva();
            var roles = new Dictionary<string, Rol>();
            int rolId = 1;
            foreach (var nombre in new[] { Rol.SuperAdmin, Rol.Solicitante, Rol.JefeAreaSolicitante, Rol.Tecnico, Rol.JefeEjecutor })
            {
                roles[nombre] = new Rol { Id = rolId++, RolNombre = nombre };
                contexto.Roles.Add(roles[nombre]);
            }

            void Usuario(int id, string rol, bool estaActivo = true) => contexto.Usuarios.Add(new Usuario
            {
                Id = id,
                Nombre = $"Usuario{id}",
                Apellido = "Prueba",
                Correo = CorreoDe(id),
                Contrasena = "hash:" + Contrasena,
                RolId = roles[rol].Id,
                Rol = roles[rol],
                activo = estaActivo,
                FechaCreacion = RelojDePrueba.Ahora
            });

            // El que actúa puede tener en la base un rol distinto al de su token (se lo cambiaron) o estar dado de baja
            Usuario(SuperAdminId, Rol.SuperAdmin);
            Usuario(SolicitanteId, Rol.Solicitante);
            Usuario(OtroSolicitanteId, Rol.Solicitante);
            Usuario(JefeDelAreaId, Rol.JefeAreaSolicitante);
            Usuario(JefeDeOtraAreaId, Rol.JefeAreaSolicitante);
            Usuario(TecnicoId, Rol.Tecnico);
            Usuario(JefeEjecutorId, Rol.JefeEjecutor);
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

            contexto.Areas.Add(new Area { Id = 1, Nombre = "Dirección", JefeId = JefeDelAreaId });
            contexto.Areas.Add(new Area { Id = AreaDelSolicitanteId, Nombre = "Sistemas", AreaPadreId = 1 });
            contexto.Areas.Add(new Area { Id = 3, Nombre = "Finanzas", JefeId = JefeDeOtraAreaId });

            var solicitud = Solicitud.Crear("SOL-26-001", "No hay luz", AreaDelSolicitanteId, SolicitanteId,
                TipoEjecucion.Interno, RelojDePrueba.Ahora, requiereAprobacion: false);
            contexto.Solicitudes.Add(solicitud);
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
            var servicio = new ConformidadService(contexto, new RelojDePrueba(), new UsuarioDePrueba(usuarioId, rolDelToken),
                new HasherDePrueba(), intentos, NullLogger<ConformidadService>.Instance);
            return new Escenario(servicio, contexto, intentos);
        }

        private static OrdenDeTrabajo Orden(AplicacionDbContext contexto) =>
            contexto.OrdenesDeTrabajo.AsNoTracking().Single(o => o.Num_control == NumControl);

        // ---------- Firmar ----------

        [Fact]
        public async Task ElSolicitanteFirmaYLaOrdenQuedaCerradaConSuFirmaYSuRegistro()
        {
            var e = Preparar();

            var resultado = await e.Servicio.FirmarAsync(NumControl, Contrasena);

            Assert.True(resultado.Exito);
            var orden = Orden(e.Contexto);
            Assert.Equal(EstadoOrden.Cerrada, orden.Estado);
            Assert.Equal(RelojDePrueba.Ahora, orden.FechaVerificacion);
            Assert.Equal(SolicitanteId, orden.UsuarioId_Verificador);
            var registro = Assert.Single(e.Contexto.Bitacora);
            Assert.Equal(AccionBitacora.ConformidadFirmada, registro.Accion);
            Assert.Equal(SolicitanteId, registro.UsuarioId);
            Assert.Equal(EntidadBitacora.Orden, registro.Entidad);
            Assert.Equal("1", registro.Clave);
            Assert.Equal(RelojDePrueba.Ahora, registro.Fecha);
            Assert.Null(registro.Detalle);
        }

        [Fact]
        public async Task ElJefeDelAreaDelSolicitanteFirmaYLaBitacoraDiceQueNoFueElSolicitante()
        {
            // JefeDelAreaId dirige el área 1; el solicitante está en la subárea 2
            var e = Preparar(usuarioId: JefeDelAreaId, rolDelToken: Rol.JefeAreaSolicitante);

            var resultado = await e.Servicio.FirmarAsync(NumControl, Contrasena);

            Assert.True(resultado.Exito);
            Assert.Equal(JefeDelAreaId, Orden(e.Contexto).UsuarioId_Verificador);
            var registro = Assert.Single(e.Contexto.Bitacora);
            Assert.Contains(Rol.JefeAreaSolicitante, registro.Detalle);
            Assert.Contains("en lugar del solicitante", registro.Detalle);
        }

        [Fact]
        public async Task SuperAdminTambienPuedeFirmar()
        {
            var e = Preparar(usuarioId: SuperAdminId, rolDelToken: Rol.SuperAdmin);

            Assert.True((await e.Servicio.FirmarAsync(NumControl, Contrasena)).Exito);
            Assert.Equal(EstadoOrden.Cerrada, Orden(e.Contexto).Estado);
        }

        [Theory]
        [InlineData(OtroSolicitanteId, Rol.Solicitante)]          // otra persona sin relación con la orden
        [InlineData(JefeDeOtraAreaId, Rol.JefeAreaSolicitante)]   // jefe de un área que no es la del solicitante
        [InlineData(TecnicoId, Rol.Tecnico)]                      // el técnico de la orden tampoco firma su propio trabajo
        public async Task QuienNoTieneRelacionConLaOrdenRecibeNoExisteYNadaCambia(int usuarioId, string rol)
        {
            var e = Preparar(usuarioId: usuarioId, rolDelToken: rol);

            var resultado = await e.Servicio.FirmarAsync(NumControl, Contrasena);

            Assert.Equal(TipoError.NoEncontrado, resultado.Error);
            Assert.Equal(EstadoOrden.FinalizadaTecnico, Orden(e.Contexto).Estado);
            Assert.Null(Orden(e.Contexto).FechaVerificacion);
            Assert.Empty(e.Contexto.Bitacora);
        }

        [Fact]
        public async Task UnRolQueNoFirmaConformidadEsProhibidoAunqueSeaDeLaMismaCuenta()
        {
            var e = Preparar(usuarioId: JefeEjecutorId, rolDelToken: Rol.JefeEjecutor);

            Assert.Equal(TipoError.Prohibido, (await e.Servicio.FirmarAsync(NumControl, Contrasena)).Error);
            Assert.Equal(EstadoOrden.FinalizadaTecnico, Orden(e.Contexto).Estado);
        }

        [Fact]
        public async Task UnTokenSinIdPideVolverAIniciarSesion()
        {
            var e = Preparar(usuarioId: null);

            Assert.Equal(TipoError.NoAutorizado, (await e.Servicio.FirmarAsync(NumControl, Contrasena)).Error);
        }

        [Fact]
        public async Task SiLaCuentaYaNoEstaActivaNoPuedeFirmarConUnTokenVigente()
        {
            var e = Preparar(activo: false);

            Assert.Equal(TipoError.NoAutorizado, (await e.Servicio.FirmarAsync(NumControl, Contrasena)).Error);
            Assert.Equal(EstadoOrden.FinalizadaTecnico, Orden(e.Contexto).Estado);
        }

        [Fact]
        public async Task SiLeCambiaronElRolEnLaBaseSuTokenViejoNoSirve()
        {
            // El token dice SOLICITANTE pero en la base ya es TECNICO
            var e = Preparar(rolDelToken: Rol.Solicitante, rolEnLaBase: Rol.Tecnico);

            Assert.Equal(TipoError.NoAutorizado, (await e.Servicio.FirmarAsync(NumControl, Contrasena)).Error);
            Assert.Equal(EstadoOrden.FinalizadaTecnico, Orden(e.Contexto).Estado);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        public async Task SinContrasenaEsInvalidoYNoTocaLaOrden(string? contrasena)
        {
            var e = Preparar();

            Assert.Equal(TipoError.Invalido, (await e.Servicio.FirmarAsync(NumControl, contrasena)).Error);
            Assert.Equal(EstadoOrden.FinalizadaTecnico, Orden(e.Contexto).Estado);
        }

        [Fact]
        public async Task UnaContrasenaGigantePasaDe256CaracteresSeRechazaSinContarComoIntento()
        {
            var e = Preparar();

            var resultado = await e.Servicio.FirmarAsync(NumControl, new string('a', 257));

            Assert.Equal(TipoError.Invalido, resultado.Error);
            Assert.Null(e.Intentos.TiempoBloqueoRestante(CorreoDe(SolicitanteId), IIntentosLoginService.AmbitoConformidad));
            // Pasarse de largo no cuenta como intento: con muchos así la firma correcta sigue funcionando
            // (257 es el primer largo que se rechaza; 256 todavía se compara con la contraseña guardada)
            for (var i = 0; i < 6; i++) await e.Servicio.FirmarAsync(NumControl, new string('a', 257));
            Assert.True((await e.Servicio.FirmarAsync(NumControl, Contrasena)).Exito);
        }

        [Fact]
        public async Task UnaContrasenaIncorrectaEsInvalidaYLaOrdenSigueSinCerrar()
        {
            var e = Preparar();

            var resultado = await e.Servicio.FirmarAsync(NumControl, "otra");

            Assert.Equal(TipoError.Invalido, resultado.Error);
            Assert.Equal("La contraseña no es correcta.", resultado.Mensaje);
            Assert.Equal(EstadoOrden.FinalizadaTecnico, Orden(e.Contexto).Estado);
            Assert.Null(Orden(e.Contexto).UsuarioId_Verificador);
            Assert.Empty(e.Contexto.Bitacora);
        }

        [Fact]
        public async Task AlQuintoFalloSeBloqueaLaFirmaPeroNoElInicioDeSesion()
        {
            var e = Preparar();

            for (var i = 1; i < IntentosLoginService.MaximoIntentos; i++)
                Assert.Equal(TipoError.Invalido, (await e.Servicio.FirmarAsync(NumControl, "mala")).Error);
            var quinto = await e.Servicio.FirmarAsync(NumControl, "mala");

            Assert.Equal(TipoError.DemasiadosIntentos, quinto.Error);
            // Ya bloqueada: ni siquiera la contraseña correcta firma
            Assert.Equal(TipoError.DemasiadosIntentos, (await e.Servicio.FirmarAsync(NumControl, Contrasena)).Error);
            Assert.Equal(EstadoOrden.FinalizadaTecnico, Orden(e.Contexto).Estado);
            // El contador del login de la misma cuenta sigue en cero
            Assert.Null(e.Intentos.TiempoBloqueoRestante(CorreoDe(SolicitanteId)));
        }

        [Fact]
        public async Task LosFallosDelLoginNoBloqueanLaFirma()
        {
            var e = Preparar();

            for (var i = 0; i < IntentosLoginService.MaximoIntentos; i++)
                e.Intentos.RegistrarFallo(CorreoDe(SolicitanteId));
            Assert.NotNull(e.Intentos.TiempoBloqueoRestante(CorreoDe(SolicitanteId)));

            Assert.True((await e.Servicio.FirmarAsync(NumControl, Contrasena)).Exito);
        }

        [Fact]
        public async Task UnaFirmaCorrectaReiniciaElContadorDeFallos()
        {
            var e = Preparar();
            var correo = CorreoDe(SolicitanteId);
            for (var i = 1; i < IntentosLoginService.MaximoIntentos; i++)
                await e.Servicio.FirmarAsync(NumControl, "mala");
            Assert.True((await e.Servicio.FirmarAsync(NumControl, Contrasena)).Exito);

            // Si el contador no se hubiera reiniciado, el primero de estos ya sería el quinto fallo y bloquearía
            for (var i = 1; i < IntentosLoginService.MaximoIntentos; i++)
                Assert.False(e.Intentos.RegistrarFallo(correo, IIntentosLoginService.AmbitoConformidad));
        }

        [Theory]
        [InlineData(EstadoOrden.PorAsignar)]
        [InlineData(EstadoOrden.Asignada)]
        [InlineData(EstadoOrden.EnDiagnostico)]
        [InlineData(EstadoOrden.EnProceso)]
        [InlineData(EstadoOrden.EnPausa)]
        [InlineData(EstadoOrden.Cerrada)]
        [InlineData(EstadoOrden.Cancelada)]
        public async Task FirmarFueraDeFinalizadaTecnicoEsConflicto(EstadoOrden estado)
        {
            var e = Preparar(estado);

            var resultado = await e.Servicio.FirmarAsync(NumControl, Contrasena);

            Assert.Equal(TipoError.Conflicto, resultado.Error);
            Assert.Equal(estado, Orden(e.Contexto).Estado);
            Assert.Empty(e.Contexto.Bitacora);
        }

        [Fact]
        public async Task UnaOrdenQueNoExisteEsNoEncontrada()
        {
            var e = Preparar();

            Assert.Equal(TipoError.NoEncontrado, (await e.Servicio.FirmarAsync(99, Contrasena)).Error);
        }

        [Fact]
        public async Task FirmarDosVecesNoCierraDosVeces()
        {
            var e = Preparar();

            Assert.True((await e.Servicio.FirmarAsync(NumControl, Contrasena)).Exito);
            Assert.Equal(TipoError.Conflicto, (await e.Servicio.FirmarAsync(NumControl, Contrasena)).Error);
            Assert.Single(e.Contexto.Bitacora);
        }

        [Fact]
        public async Task SiOtraPeticionYaMovioLaOrdenElGuardadoDaConflictoSinLanzar()
        {
            var contexto = new ContextoQueFalla(BaseDePrueba.Opciones());
            var e = Preparar(contexto: contexto);
            contexto.Falla = new DbUpdateConcurrencyException("otra petición");

            var resultado = await e.Servicio.FirmarAsync(NumControl, Contrasena);

            Assert.Equal(TipoError.Conflicto, resultado.Error);
            Assert.Contains("cambió", resultado.Mensaje);
        }

        [Fact]
        public async Task UnaFallaDeLaBaseAlGuardarSeVuelveConflictoConMensajeGeneral()
        {
            var contexto = new ContextoQueFalla(BaseDePrueba.Opciones());
            var e = Preparar(contexto: contexto);
            contexto.Falla = new DbUpdateException("timeout", new Exception("detalle interno"));

            var resultado = await e.Servicio.FirmarAsync(NumControl, Contrasena);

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
            Assert.Equal(AccionBitacora.ConformidadRechazada, registro.Accion);
            Assert.Equal("Sigue sin prender", registro.Detalle);
            Assert.Equal(SolicitanteId, registro.UsuarioId);
            Assert.Equal(RelojDePrueba.Ahora, registro.Fecha);
        }

        [Fact]
        public async Task RechazarNoPideContrasenaYElJefeDelAreaTambienPuede()
        {
            var e = Preparar(usuarioId: JefeDelAreaId, rolDelToken: Rol.JefeAreaSolicitante);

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
        [InlineData(OtroSolicitanteId, Rol.Solicitante)]
        [InlineData(JefeDeOtraAreaId, Rol.JefeAreaSolicitante)]
        public async Task RechazarSinRelacionConLaOrdenEsNoEncontrado(int usuarioId, string rol)
        {
            var e = Preparar(usuarioId: usuarioId, rolDelToken: rol);

            Assert.Equal(TipoError.NoEncontrado, (await e.Servicio.RechazarAsync(NumControl, "No")).Error);
            Assert.Equal(EstadoOrden.FinalizadaTecnico, Orden(e.Contexto).Estado);
        }

        [Fact]
        public async Task RechazarConElRolCambiadoEnLaBaseNoSirve()
        {
            var e = Preparar(rolDelToken: Rol.Solicitante, rolEnLaBase: Rol.Tecnico);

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
        public async Task TrasUnRechazoElTecnicoPuedeVolverAFinalizarYElSolicitanteFirmar()
        {
            var e = Preparar();

            await e.Servicio.RechazarAsync(NumControl, "Falta pintar");
            Assert.Equal(EstadoOrden.EnProceso, Orden(e.Contexto).Estado);
            // El técnico vuelve a finalizar (lo hace EjecucionService; aquí se usa el mismo método de la entidad)
            var orden = e.Contexto.OrdenesDeTrabajo.Single();
            orden.Finalizar("Corregido");
            await e.Contexto.SaveChangesAsync();

            Assert.True((await e.Servicio.FirmarAsync(NumControl, Contrasena)).Exito);
            Assert.Equal(EstadoOrden.Cerrada, Orden(e.Contexto).Estado);
            Assert.Equal(2, e.Contexto.Bitacora.Count());
        }
    }
}
