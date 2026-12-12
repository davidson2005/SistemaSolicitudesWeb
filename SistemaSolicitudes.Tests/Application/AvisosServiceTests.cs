using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using SistemaSolicitudesApplication.Avisos;
using SistemaSolicitudesCore.Entidades.Auditoria;
using SistemaSolicitudesCore.Entidades.Catalogos;
using SistemaSolicitudesCore.Entidades.Ordenes;
using SistemaSolicitudesCore.Entidades.Solicitudes;
using SistemaSolicitudesCore.Entidades.Usuarios;
using SistemaSolicitudesInfrastructure.Correo;
using SistemaSolicitudesInfrastructure.Data;

namespace SistemaSolicitudes.Tests.Application
{
    // Los correos de RF-018: quién recibe cada aviso y cuándo no se manda
    public class AvisosServiceTests
    {
        private const int Admin = 1, Encargado = 2, Perez = 3, Ana = 5, JefeArea = 6, Subdir = 7, Finanzas = 8, JefeInactivo = 9, Abuelo = 10;
        private static readonly DateTime Ahora = RelojDePrueba.Ahora;

        private static string Correo(int id) => $"u{id}@t.mx";

        private static (AvisosService Servicio, AplicacionDbContext Contexto) Preparar(bool solicitudPorAprobar = true, TipoEjecucion ejecucion = TipoEjecucion.Interno,
            AutorizacionOrden autorizacion = AutorizacionOrden.NoRequiere, bool ordenConTecnico = true)
        {
            var c = BaseDePrueba.Nueva();
            var roles = new Dictionary<int, string>
            {
                [1] = Rol.SuperAdmin, [2] = Rol.JefeEjecutor, [3] = Rol.Tecnico, [4] = Rol.Solicitante,
                [5] = Rol.JefeAreaSolicitante, [6] = Rol.SubdirAdmin, [7] = Rol.Finanzas
            };
            foreach (var (id, nombre) in roles) c.Roles.Add(new Rol { Id = id, RolNombre = nombre });
            void Usuario(int id, int rolId, bool activo = true) => c.Usuarios.Add(new Usuario
            {
                Id = id, Nombre = "U" + id, Apellido = "A", Correo = Correo(id), Contrasena = "x", RolId = rolId, FechaCreacion = Ahora, activo = activo
            });
            Usuario(Admin, 1); Usuario(Encargado, 2); Usuario(Perez, 3); Usuario(Ana, 4); Usuario(JefeArea, 5);
            Usuario(Subdir, 6); Usuario(Finanzas, 7); Usuario(JefeInactivo, 5, activo: false); Usuario(Abuelo, 5);
            // Otro Encargado inactivo y otro activo: solo el activo recibe
            c.Usuarios.Add(new Usuario { Id = 20, Nombre = "E2", Apellido = "A", Correo = "e2@t.mx", Contrasena = "x", RolId = 2, FechaCreacion = Ahora });
            c.Usuarios.Add(new Usuario { Id = 21, Nombre = "E3", Apellido = "A", Correo = "e3@t.mx", Contrasena = "x", RolId = 2, FechaCreacion = Ahora, activo = false });
            // Área 1 tiene jefe; área 2 tiene un jefe desactivado y depende del área 3, cuyo jefe es el Abuelo
            c.Areas.Add(new Area { Id = 1, Nombre = "Mantenimiento", JefeId = JefeArea });
            c.Areas.Add(new Area { Id = 3, Nombre = "Dirección", JefeId = Abuelo });
            c.Areas.Add(new Area { Id = 2, Nombre = "Taller", JefeId = JefeInactivo, AreaPadreId = 3 });
            c.TiposDeServicio.Add(new TipoServicio { Id = 1, Nombre = "Eléctrico" });
            c.Solicitudes.Add(Solicitud.Crear("SOL-26-001", "Falla", 1, Ana, ejecucion, Ahora, solicitudPorAprobar));
            c.Solicitudes.Add(Solicitud.Crear("SOL-26-002", "Falla del taller", 2, Ana, TipoEjecucion.Interno, Ahora, true));
            c.OrdenesDeTrabajo.Add(new OrdenDePrueba
            {
                Num_control = 1, Folio_Solicitud = "SOL-26-001", TipoServicioId = 1, TecnicoIdAsignado = ordenConTecnico ? Perez : null,
                Ejecucion = ejecucion, Autorizacion = autorizacion, FechaRealizacion = Ahora
            });
            c.SaveChanges();
            return (new AvisosService(c), c);
        }

        private static async Task<MensajeCorreo?> Avisar(AplicacionDbContext c, AvisosService s, string entidad, string clave, string accion, int actor = Admin, string? detalle = null)
        {
            var registro = RegistroBitacora.Crear(entidad, clave, accion, actor, Ahora, detalle);
            c.Bitacora.Add(registro);
            await c.SaveChangesAsync();
            return (await s.ConstruirAsync(registro.Id)).SingleOrDefault();
        }

        private static string[] Para(MensajeCorreo? m) => m is null ? [] : m.Destinatarios.OrderBy(x => x).ToArray();

        // ---------- Solicitudes ----------

        [Fact]
        public async Task UnaSolicitudPorAprobarAvisaAlJefeDelArea()
        {
            var (s, c) = Preparar();

            var mensaje = await Avisar(c, s, EntidadBitacora.Solicitud, "SOL-26-001", AccionBitacora.Creada, Ana);

            Assert.Equal([Correo(JefeArea)], Para(mensaje));
            Assert.Contains("SOL-26-001", mensaje!.Asunto);
            Assert.StartsWith("[Solicitudes de mantenimiento]", mensaje.Asunto);
        }

        [Fact]
        public async Task SiElJefeDelAreaEstaInactivoAvisaAlDelAreaDeLaQueDepende()
        {
            var (s, c) = Preparar();

            var mensaje = await Avisar(c, s, EntidadBitacora.Solicitud, "SOL-26-002", AccionBitacora.Creada, Ana);

            Assert.Equal([Correo(Abuelo)], Para(mensaje));
        }

        [Fact]
        public async Task UnaSolicitudQueNoRequiereAprobacionNoAvisaAlJefeDeArea()
        {
            var (s, c) = Preparar(solicitudPorAprobar: false);

            Assert.Null(await Avisar(c, s, EntidadBitacora.Solicitud, "SOL-26-001", AccionBitacora.Creada, Ana));
        }

        [Fact]
        public async Task UnaSolicitudAprobadaAvisaALosEncargadosActivos()
        {
            var (s, c) = Preparar();

            var mensaje = await Avisar(c, s, EntidadBitacora.Solicitud, "SOL-26-001", AccionBitacora.AprobadaPorJefe, JefeArea);

            Assert.Equal(["e2@t.mx", Correo(Encargado)], Para(mensaje));
        }

        [Fact]
        public async Task UnaSolicitudRechazadaAvisaAlSolicitanteConElMotivo()
        {
            var (s, c) = Preparar();

            var mensaje = await Avisar(c, s, EntidadBitacora.Solicitud, "SOL-26-001", AccionBitacora.Rechazada, Encargado, "No procede");

            Assert.Equal([Correo(Ana)], Para(mensaje));
            Assert.Contains("Motivo: No procede", mensaje!.Cuerpo);
        }

        [Theory]
        [InlineData(AccionBitacora.Aceptada)]
        [InlineData(AccionBitacora.Cancelada)]
        public async Task LasSolicitudesAceptadasOCanceladasNoAvisan(string accion)
        {
            var (s, c) = Preparar();

            Assert.Null(await Avisar(c, s, EntidadBitacora.Solicitud, "SOL-26-001", accion, Encargado));
        }

        // ---------- Órdenes ----------

        [Fact]
        public async Task UnaOrdenCreadaConTecnicoAvisaAlSolicitanteYAlTecnico()
        {
            var (s, c) = Preparar();

            Assert.Equal(new[] { Correo(Perez), Correo(Ana) }.OrderBy(x => x), Para(await Avisar(c, s, EntidadBitacora.Orden, "1", AccionBitacora.Creada, Encargado)));
            Assert.Equal(new[] { Correo(Perez), Correo(Ana) }.OrderBy(x => x), Para(await Avisar(c, s, EntidadBitacora.Orden, "1", AccionBitacora.TecnicoAsignado, Encargado)));
        }

        [Fact]
        public async Task UnaOrdenQueNacioSinTecnicoNoAvisaAlCrearseAunqueYaTengaUnoAlRevisarElRegistro()
        {
            var (s, c) = Preparar();   // la orden ya tiene técnico (se le asignó después)

            Assert.Null(await Avisar(c, s, EntidadBitacora.Orden, "1", AccionBitacora.Creada, Encargado, DetalleBitacora.EsperaTecnico));
            Assert.NotNull(await Avisar(c, s, EntidadBitacora.Orden, "1", AccionBitacora.TecnicoAsignado, Encargado));
        }

        [Fact]
        public async Task UnaOrdenSinTecnicoNoAvisaHastaAsignarlo()
        {
            var (s, c) = Preparar(ordenConTecnico: false);

            Assert.Null(await Avisar(c, s, EntidadBitacora.Orden, "1", AccionBitacora.Creada, Encargado));
        }

        [Fact]
        public async Task UnDictamenQueRequiereValidacionAvisaALosEncargados()
        {
            var (s, c) = Preparar(autorizacion: AutorizacionOrden.PorValidar);

            Assert.Equal(["e2@t.mx", Correo(Encargado)], Para(await Avisar(c, s, EntidadBitacora.Orden, "1", AccionBitacora.DictamenEmitido, Perez)));
        }

        [Fact]
        public async Task UnDictamenSinGastoNoAvisa()
        {
            var (s, c) = Preparar(autorizacion: AutorizacionOrden.NoRequiere);

            Assert.Null(await Avisar(c, s, EntidadBitacora.Orden, "1", AccionBitacora.DictamenEmitido, Perez));
        }

        [Fact]
        public async Task LaCadenaDeAutorizacionAvisaAlSiguientePaso()
        {
            var (s, c) = Preparar();

            Assert.Equal([Correo(Subdir)], Para(await Avisar(c, s, EntidadBitacora.Orden, "1", AccionBitacora.AutorizacionValidada, Encargado)));
            Assert.Equal([Correo(Finanzas)], Para(await Avisar(c, s, EntidadBitacora.Orden, "1", AccionBitacora.VistoBuenoDado, Subdir)));
            Assert.Equal([Correo(Perez)], Para(await Avisar(c, s, EntidadBitacora.Orden, "1", AccionBitacora.OrdenAutorizada, Finanzas)));
            Assert.Equal(["e2@t.mx", Correo(Encargado)], Para(await Avisar(c, s, EntidadBitacora.Orden, "1", AccionBitacora.AutorizacionRechazada, Finanzas, "Sin presupuesto")));
        }

        [Fact]
        public async Task ElGastoAutorizadoDeUnaOrdenExternaAvisaAlEncargadoYNoAlTecnico()
        {
            var (s, c) = Preparar(ejecucion: TipoEjecucion.Externo, ordenConTecnico: false);

            Assert.Equal(["e2@t.mx", Correo(Encargado)], Para(await Avisar(c, s, EntidadBitacora.Orden, "1", AccionBitacora.OrdenAutorizada, Finanzas)));
        }

        [Fact]
        public async Task FinalizarAvisaAlEncargadoYRechazarElCierreAlTecnico()
        {
            var (s, c) = Preparar();

            Assert.Equal(["e2@t.mx", Correo(Encargado)], Para(await Avisar(c, s, EntidadBitacora.Orden, "1", AccionBitacora.TrabajoFinalizado, Perez)));
            var rechazo = await Avisar(c, s, EntidadBitacora.Orden, "1", AccionBitacora.CierreRechazado, Encargado, "Falta limpiar");
            Assert.Equal([Correo(Perez)], Para(rechazo));
            Assert.Contains("Falta limpiar", rechazo!.Cuerpo);
        }

        [Theory]
        [InlineData(AccionBitacora.OrdenCerrada)]
        [InlineData(AccionBitacora.OrdenCancelada)]
        [InlineData(AccionBitacora.OrdenCanceladaPorRechazo)]
        public async Task CerrarOCancelarAvisaAlSolicitanteYAlTecnico(string accion)
        {
            var (s, c) = Preparar();

            Assert.Equal(new[] { Correo(Perez), Correo(Ana) }.OrderBy(x => x), Para(await Avisar(c, s, EntidadBitacora.Orden, "1", accion, Encargado)));
        }

        // ---------- Reglas generales ----------

        [Fact]
        public async Task UnSolicitanteODeTecnicoDesactivadoNoRecibeCorreo()
        {
            var (s, c) = Preparar();
            (await c.Usuarios.FindAsync(Ana))!.Desactivar();
            (await c.Usuarios.FindAsync(Perez))!.Desactivar();
            await c.SaveChangesAsync();

            Assert.Null(await Avisar(c, s, EntidadBitacora.Orden, "1", AccionBitacora.OrdenCerrada, Encargado));
            Assert.Null(await Avisar(c, s, EntidadBitacora.Solicitud, "SOL-26-001", AccionBitacora.Rechazada, Encargado));
        }

        [Fact]
        public async Task QuienHizoLaAccionNoRecibeElCorreo()
        {
            var (s, c) = Preparar();

            // El Encargado rechaza el cierre y a la vez es... el único destinatario sería el técnico; aquí el técnico finaliza y avisa a los Encargados
            var mensaje = await Avisar(c, s, EntidadBitacora.Orden, "1", AccionBitacora.OrdenCerrada, actor: Ana);

            Assert.Equal([Correo(Perez)], Para(mensaje));
        }

        [Fact]
        public async Task LosEventosQueNoAvisanYLosRegistrosAjenosDanVacio()
        {
            var (s, c) = Preparar();

            Assert.Null(await Avisar(c, s, EntidadBitacora.Orden, "1", AccionBitacora.ReparacionPausada, Perez));
            Assert.Null(await Avisar(c, s, EntidadBitacora.Usuario, "3", AccionBitacora.UsuarioCreado, Admin));
            Assert.Null(await Avisar(c, s, EntidadBitacora.Orden, "99", AccionBitacora.OrdenCerrada, Admin));
            Assert.Null(await Avisar(c, s, EntidadBitacora.Orden, "x", AccionBitacora.OrdenCerrada, Admin));
            Assert.Null(await Avisar(c, s, EntidadBitacora.Solicitud, "SOL-26-099", AccionBitacora.Rechazada, Admin));
            Assert.Empty(await s.ConstruirAsync(9999));
        }

        // ---------- Infraestructura ----------

        [Fact]
        public async Task ElInterceptorDespiertaAlServicioSoloCuandoSeGuardaBitacora()
        {
            var cola = new ColaDeAvisos();
            var opciones = new DbContextOptionsBuilder<AplicacionDbContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString())
                .AddInterceptors(new AvisosDeBitacoraInterceptor(cola))
                .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))
                .Options;
            await using var contexto = new AplicacionDbContext(opciones);
            contexto.Roles.Add(new Rol { Id = 1, RolNombre = Rol.SuperAdmin });
            contexto.Usuarios.Add(new Usuario { Id = 1, Nombre = "A", Apellido = "B", Correo = "a@t.mx", Contrasena = "x", RolId = 1, FechaCreacion = Ahora });
            await contexto.SaveChangesAsync();
            Assert.False(await cola.EsperarAsync(TimeSpan.Zero, CancellationToken.None));   // sin registros de bitácora no se avisa

            contexto.Bitacora.Add(RegistroBitacora.Crear(EntidadBitacora.Orden, "1", AccionBitacora.OrdenCerrada, 1, Ahora));
            await contexto.SaveChangesAsync();

            Assert.True(await cola.EsperarAsync(TimeSpan.Zero, CancellationToken.None));
            Assert.False(await cola.EsperarAsync(TimeSpan.Zero, CancellationToken.None));   // la señal se consume
            await contexto.SaveChangesAsync();
            Assert.False(await cola.EsperarAsync(TimeSpan.Zero, CancellationToken.None));   // un guardado sin cambios no despierta
        }

        [Fact]
        public async Task ConLosCorreosApagadosElNotificadorNoEnviaNiFalla()
        {
            var notificador = new NotificadorCorreo(Options.Create(new OpcionesCorreo { Habilitado = false }), NullLogger<NotificadorCorreo>.Instance);

            await notificador.EnviarAsync(new MensajeCorreo(["a@t.mx"], "Asunto", "Cuerpo"), CancellationToken.None);
        }

        [Fact]
        public async Task ConLosCorreosEncendidosPeroSinServidorTampocoFalla()
        {
            var notificador = new NotificadorCorreo(Options.Create(new OpcionesCorreo { Habilitado = true }), NullLogger<NotificadorCorreo>.Instance);

            await notificador.EnviarAsync(new MensajeCorreo(["a@t.mx"], "Asunto", "Cuerpo"), CancellationToken.None);
        }
    }
}
