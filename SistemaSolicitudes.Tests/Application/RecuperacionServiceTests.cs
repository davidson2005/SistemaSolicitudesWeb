using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using SistemaSolicitudesApplication.Auth;
using SistemaSolicitudesApplication.Avisos;
using SistemaSolicitudesApplication.Common;
using SistemaSolicitudesApplication.Common.Interfaces;
using SistemaSolicitudesApplication.Usuarios;
using SistemaSolicitudesCore.Entidades.Auditoria;
using SistemaSolicitudesCore.Entidades.Usuarios;
using SistemaSolicitudesInfrastructure.Data;

namespace SistemaSolicitudes.Tests.Application
{
    // "Olvidé mi contraseña" (RF-025) y que el administrador no restablezca al jefe ejecutor cuando el correo funciona. El correo con el enlace
    // lo manda ProcesadorDeRecuperaciones (ver ProcesadorDeRecuperacionesTests): aquí se comprueba lo que queda guardado
    public class RecuperacionServiceTests
    {
        private const string Correo = "ana@t.mx";

        private sealed class CorreoDePrueba(bool habilitado = true, string? url = "https://app.t.mx/Restablecer#token={token}") : ICorreoSaliente
        {
            public bool Habilitado { get; } = habilitado;
            public string? UrlRestablecer { get; } = url;
            public int Despertares { get; private set; }
            public void Despertar() => Despertares++;
        }

        private sealed class CorreoQueFallaAlDespertar : ICorreoSaliente
        {
            public bool Habilitado => true;
            public string? UrlRestablecer => "https://app.t.mx/Restablecer#token={token}";
            public void Despertar() => throw new SemaphoreFullException();
        }

        // Un token reconocible que se calcula del nonce, como lo haría la clave del servidor
        internal sealed class GeneradorDePrueba : IGeneradorTokenRecuperacion
        {
            public string Derivar(byte[] nonce) => "tok-" + Convert.ToHexString(nonce).ToLowerInvariant();
        }

        private sealed class OrigenDePrueba(string? ip = "10.0.0.1") : IOrigen
        {
            public string? Ip { get; set; } = ip;
        }

        private sealed class HasherDePrueba : IContrasenaHasher
        {
            public string Hashear(string contrasena) => "hash:" + contrasena;
            public VerificacionContrasena Verificar(string hash, string contrasena) => hash == "hash:" + contrasena ? VerificacionContrasena.Correcta : VerificacionContrasena.Incorrecta;
            public bool EsHash(string valor) => valor.StartsWith("hash:");
        }

        private sealed class RelojMovible : TimeProvider
        {
            public DateTimeOffset Ahora { get; set; } = new(2026, 11, 28, 10, 0, 0, TimeSpan.Zero);
            public override DateTimeOffset GetUtcNow() => Ahora;
            public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
        }

        private sealed record Escenario(RecuperacionService Servicio, AplicacionDbContext Contexto, CorreoDePrueba Correo, RelojMovible Reloj, IntentosLoginService Intentos, OrigenDePrueba Origen)
        {
            // Los tokens de todas las peticiones, de la más vieja a la más nueva (los que habrían viajado por correo)
            public async Task<List<string>> Tokens() =>
                (await Contexto.RestablecimientosContrasena.AsNoTracking().OrderBy(r => r.Id).ToListAsync()).Select(r => new GeneradorDePrueba().Derivar(r.Nonce!)).ToList();
        }

        private static Escenario Preparar(bool correoHabilitado = true, string? url = "https://app.t.mx/Restablecer#token={token}")
        {
            var c = BaseDePrueba.Nueva();
            c.Roles.AddRange(new Rol { Id = 1, RolNombre = Rol.SuperAdmin }, new Rol { Id = 2, RolNombre = Rol.JefeEjecutor }, new Rol { Id = 3, RolNombre = Rol.Solicitante });
            c.Usuarios.AddRange(
                Persona(1, "admin@t.mx", 1), Persona(2, "jefe@t.mx", 2), Persona(5, Correo, 3), Persona(6, "baja@t.mx", 3, activo: false));
            c.SaveChanges();
            var correo = new CorreoDePrueba(correoHabilitado, url);
            var reloj = new RelojMovible();
            var intentos = new IntentosLoginService(new MemoryCache(new MemoryCacheOptions()));
            var origen = new OrigenDePrueba();
            return new Escenario(new RecuperacionService(c, reloj, new HasherDePrueba(), intentos, correo, origen, new GeneradorDePrueba(), TimeSpan.Zero), c, correo, reloj, intentos, origen);
        }

        private static Usuario Persona(int id, string correo, int rolId, bool activo = true) => new()
        {
            Id = id, Nombre = "U" + id, Apellido = "A", Correo = correo, Contrasena = "hash:Vieja1234", RolId = rolId, FechaCreacion = RelojDePrueba.Ahora, activo = activo
        };

        // ---------- Solicitar ----------

        // Si el correo existe se escribe en la base y si no, no: ambas peticiones tardan lo mismo para no delatar si la cuenta existe
        [Theory]
        [InlineData(Correo)]
        [InlineData("nadie@t.mx")]
        public async Task PedirElEnlaceTardaAlMenosElPisoExistaONoElCorreo(string correo)
        {
            var e = Preparar();
            var piso = TimeSpan.FromMilliseconds(150);
            var servicio = new RecuperacionService(e.Contexto, new RelojMovible(), new HasherDePrueba(), e.Intentos, e.Correo, e.Origen, new GeneradorDePrueba(), piso);

            var inicio = System.Diagnostics.Stopwatch.GetTimestamp();
            await servicio.SolicitarAsync(correo);

            Assert.True(System.Diagnostics.Stopwatch.GetElapsedTime(inicio) >= piso - TimeSpan.FromMilliseconds(20));
        }

        [Fact]
        public async Task PedirElEnlaceGuardaLaPeticionSinElTokenYAvisaAlServicioDeEnvios()
        {
            var e = Preparar();

            Assert.True((await e.Servicio.SolicitarAsync(Correo)).Exito);

            var guardada = await e.Contexto.RestablecimientosContrasena.SingleAsync();
            var token = (await e.Tokens()).Single();
            Assert.Equal(5, guardada.UsuarioId);
            Assert.Equal(32, guardada.Nonce!.Length);
            Assert.Null(guardada.EnviadoEn);                       // todavía hay que mandar el correo
            Assert.Equal(64, guardada.HuellaToken.Length);
            Assert.DoesNotContain(token, guardada.HuellaToken);    // la base no guarda el token, solo su huella
            Assert.Equal(guardada.CreadoEn.AddMinutes(30), guardada.VenceEn);
            Assert.Equal(1, e.Correo.Despertares);
        }

        [Theory]
        [InlineData("nadie@t.mx")]
        [InlineData("baja@t.mx")]
        [InlineData("")]
        [InlineData(null)]
        [InlineData("   ")]
        public async Task SiElCorreoNoExisteOEstaDesactivadoSeResponde_IgualYNoSeGuarda_Nada(string? correo)
        {
            var e = Preparar();

            Assert.True((await e.Servicio.SolicitarAsync(correo)).Exito);

            Assert.Empty(e.Contexto.RestablecimientosContrasena);
            Assert.Equal(0, e.Correo.Despertares);
        }

        [Fact]
        public async Task UnaPeticionNuevaNoAnulaElEnlaceQueLaPersonaTodaviaTieneEnElBuzon()
        {
            var e = Preparar();
            await e.Servicio.SolicitarAsync(Correo);
            await e.Servicio.SolicitarAsync(Correo);   // por ejemplo, alguien más pidiendo otro: no debe matar el primero
            var tokens = await e.Tokens();

            Assert.True((await e.Servicio.RestablecerAsync(tokens[0], "Nueva12345")).Exito);
            // Al usar uno, el otro queda sin efecto
            Assert.Equal(TipoError.Invalido, (await e.Servicio.RestablecerAsync(tokens[1], "Otra123456")).Error);
        }

        [Fact]
        public async Task UnCambioDeContrasenaPorOtraViaDejaSinEfectoLosEnlacesPendientes()
        {
            var e = Preparar(correoHabilitado: false);
            await e.Servicio.SolicitarAsync(Correo);
            var token = (await e.Tokens()).Single();

            await Admin(e.Contexto, e.Correo).RestablecerContrasenaAsync(5);
            Assert.Equal(TipoError.Invalido, (await e.Servicio.RestablecerAsync(token, "Nueva12345")).Error);
        }

        [Fact]
        public async Task CambiarLaPropiaContrasenaDejaSinEfectoLosEnlacesPendientes()
        {
            var e = Preparar(correoHabilitado: false);
            await e.Servicio.SolicitarAsync(Correo);
            var token = (await e.Tokens()).Single();
            var propio = new UsuarioService(e.Contexto, new RelojDePrueba(), new UsuarioDePrueba(5, Rol.Solicitante), new HasherDePrueba(), e.Intentos, e.Correo);

            Assert.True((await propio.CambiarContrasenaPropiaAsync("Vieja1234", "Mia1234567")).Exito);

            Assert.Equal(TipoError.Invalido, (await e.Servicio.RestablecerAsync(token, "Nueva12345")).Error);
        }

        [Fact]
        public async Task SoloSeAtiendenCincoPeticionesPorCorreoEnLaVentana()
        {
            var e = Preparar();

            for (var i = 0; i < 8; i++) Assert.True((await e.Servicio.SolicitarAsync(Correo)).Exito);

            Assert.Equal(IntentosLoginService.MaximoIntentos, await e.Contexto.RestablecimientosContrasena.CountAsync());
        }

        [Fact]
        public async Task QuienAgotaSuLimiteDesdeSuIPNoBloqueaALaPersonaQuePideSuEnlaceDesdeOtra()
        {
            var e = Preparar();
            e.Origen.Ip = "203.0.113.9";   // el atacante
            for (var i = 0; i < 10; i++) await e.Servicio.SolicitarAsync(Correo);
            Assert.Equal(IntentosLoginService.MaximoIntentos, await e.Contexto.RestablecimientosContrasena.CountAsync());

            e.Origen.Ip = "10.0.0.1";      // la dueña de la cuenta
            await e.Servicio.SolicitarAsync(Correo);

            Assert.Equal(IntentosLoginService.MaximoIntentos + 1, await e.Contexto.RestablecimientosContrasena.CountAsync());
        }

        [Fact]
        public async Task SinIPConocidaTodosComparteElMismoCupo()
        {
            var e = Preparar();
            e.Origen.Ip = null;

            for (var i = 0; i < 8; i++) await e.Servicio.SolicitarAsync(Correo);

            Assert.Equal(IntentosLoginService.MaximoIntentos, await e.Contexto.RestablecimientosContrasena.CountAsync());
        }

        [Fact]
        public async Task AlRestablecerConExitoSeLimpiaElLimiteDePeticiones()
        {
            var e = Preparar();
            for (var i = 0; i < IntentosLoginService.MaximoIntentos; i++) await e.Servicio.SolicitarAsync(Correo);
            await e.Servicio.SolicitarAsync(Correo);   // ya bloqueado: no guarda
            Assert.Equal(IntentosLoginService.MaximoIntentos, await e.Contexto.RestablecimientosContrasena.CountAsync());

            await e.Servicio.RestablecerAsync((await e.Tokens())[^1], "Nueva12345");
            await e.Servicio.SolicitarAsync(Correo);

            Assert.Equal(IntentosLoginService.MaximoIntentos + 1, await e.Contexto.RestablecimientosContrasena.CountAsync());
        }

        [Fact]
        public void ElCorreoLlevaElEnlaceConElTokenOElCodigoSiNoHayUrl()
        {
            var conUrl = MensajeDeRecuperacion.Armar(Correo, "tok/+x", "https://app.t.mx/R#token={token}");
            var sinUrl = MensajeDeRecuperacion.Armar(Correo, "tok-abc", null);

            Assert.Equal([Correo], conUrl.Destinatarios);
            Assert.StartsWith("[Solicitudes de mantenimiento]", conUrl.Asunto);
            Assert.Contains("https://app.t.mx/R#token=tok%2F%2Bx", conUrl.Cuerpo);   // el token viaja escapado
            Assert.Contains("30 minutos", conUrl.Cuerpo);
            Assert.Contains("Código para restablecerla: tok-abc", sinUrl.Cuerpo);
        }

        // ---------- Restablecer ----------

        [Fact]
        public async Task ElEnlaceFijaLaContrasenaYSirveUnaSolaVez()
        {
            var e = Preparar();
            await e.Servicio.SolicitarAsync(Correo);
            var token = (await e.Tokens()).Single();

            var resultado = await e.Servicio.RestablecerAsync(token, "Nueva12345");

            Assert.True(resultado.Exito);
            var usuario = await e.Contexto.Usuarios.AsNoTracking().SingleAsync(u => u.Id == 5);
            Assert.Equal(("hash:Nueva12345", false), (usuario.Contrasena, usuario.DebeCambiarContrasena));
            Assert.NotNull(usuario.ContrasenaCambiadaEn);
            Assert.Equal(TipoError.Invalido, (await e.Servicio.RestablecerAsync(token, "Otra123456")).Error);
            Assert.Equal("hash:Nueva12345", (await e.Contexto.Usuarios.AsNoTracking().SingleAsync(u => u.Id == 5)).Contrasena);
        }

        [Fact]
        public async Task ElEnlaceVenceALos30Minutos()
        {
            var e = Preparar();
            await e.Servicio.SolicitarAsync(Correo);
            var token = (await e.Tokens()).Single();

            e.Reloj.Ahora = e.Reloj.Ahora.AddMinutes(29).AddSeconds(59);
            Assert.True((await e.Servicio.RestablecerAsync(token, "Nueva12345")).Exito);

            var e2 = Preparar();
            await e2.Servicio.SolicitarAsync(Correo);
            var token2 = (await e2.Tokens()).Single();
            e2.Reloj.Ahora = e2.Reloj.Ahora.AddMinutes(30);
            Assert.Equal(TipoError.Invalido, (await e2.Servicio.RestablecerAsync(token2, "Nueva12345")).Error);
        }

        [Fact]
        public async Task UnTokenInventadoOMalFormadoEsInvalidoConElMismoMensaje()
        {
            var e = Preparar();
            await e.Servicio.SolicitarAsync(Correo);

            var inventado = await e.Servicio.RestablecerAsync("inventado", "Nueva12345");
            var nulo = await e.Servicio.RestablecerAsync(null, "Nueva12345");
            var largo = await e.Servicio.RestablecerAsync(new string('a', 500), "Nueva12345");

            Assert.All([inventado, nulo, largo], r => Assert.Equal(TipoError.Invalido, r.Error));
            Assert.Equal(inventado.Mensaje, nulo.Mensaje);
            Assert.Equal("hash:Vieja1234", (await e.Contexto.Usuarios.AsNoTracking().SingleAsync(u => u.Id == 5)).Contrasena);
        }

        [Fact]
        public async Task LaContrasenaNuevaDebeCumplirLaPolitica()
        {
            var e = Preparar();
            await e.Servicio.SolicitarAsync(Correo);
            var token = (await e.Tokens()).Single();

            Assert.Equal(TipoError.Invalido, (await e.Servicio.RestablecerAsync(token, "corta")).Error);
            Assert.Equal(TipoError.Invalido, (await e.Servicio.RestablecerAsync(token, "        ")).Error);
            Assert.True((await e.Servicio.RestablecerAsync(token, "Nueva12345")).Exito);   // el intento fallido no gastó el enlace
        }

        [Fact]
        public async Task SiLaCuentaSeDesactivaAntesDeUsarElEnlaceYaNoSirve()
        {
            var e = Preparar();
            await e.Servicio.SolicitarAsync(Correo);
            var token = (await e.Tokens()).Single();
            (await e.Contexto.Usuarios.FindAsync(5))!.Desactivar();
            await e.Contexto.SaveChangesAsync();

            Assert.Equal(TipoError.Invalido, (await e.Servicio.RestablecerAsync(token, "Nueva12345")).Error);
        }

        [Fact]
        public async Task RestablecerDejaBitacoraConElUsuarioComoQuienActuoYLimpiaLosBloqueos()
        {
            var e = Preparar();
            for (var i = 0; i < IntentosLoginService.MaximoIntentos; i++) e.Intentos.RegistrarFallo(Correo);
            Assert.NotNull(e.Intentos.TiempoBloqueoRestante(Correo));
            await e.Servicio.SolicitarAsync(Correo);

            await e.Servicio.RestablecerAsync((await e.Tokens()).Single(), "Nueva12345");

            Assert.Null(e.Intentos.TiempoBloqueoRestante(Correo));
            var registro = await e.Contexto.Bitacora.SingleAsync();
            Assert.Equal((EntidadBitacora.Usuario, "5", AccionBitacora.ContrasenaRecuperada, 5), (registro.Entidad, registro.Clave, registro.Accion, registro.UsuarioId));
        }

        private sealed class IntentosQueFallan : IIntentosLoginService
        {
            public TimeSpan? TiempoBloqueoRestante(string correo, string ambito = IIntentosLoginService.AmbitoLogin) => throw new InvalidOperationException("sin memoria");
            public bool RegistrarFallo(string correo, string ambito = IIntentosLoginService.AmbitoLogin) => throw new InvalidOperationException("sin memoria");
            public bool TryRegistrarSiLibre(string correo, string ambito = IIntentosLoginService.AmbitoLogin) => throw new InvalidOperationException("sin memoria");
            public void Reiniciar(string correo, string ambito = IIntentosLoginService.AmbitoLogin) { }
        }

        private sealed class GeneradorQueFalla : IGeneradorTokenRecuperacion
        {
            public string Derivar(byte[] nonce) => throw new InvalidOperationException("falta la clave");
        }

        // Esta rama solo corre con cuentas que existen: cualquier fallo que llegara como 500 delataría cuáles son, y tampoco debe saltarse el piso
        // de duración. Se prueba con un fallo de guardado de la base, uno inesperado y uno del generador de tokens
        [Theory]
        [InlineData("db")]
        [InlineData("inesperado")]
        [InlineData("generador")]
        [InlineData("limite")]
        public async Task SiFallaLaRamaDeLaCuentaExistenteSeResponde_IgualConElPisoYSinAvisarAlServicioDeEnvios(string fallo)
        {
            var falla = new ContextoQueFalla(BaseDePrueba.Opciones());
            falla.Roles.Add(new Rol { Id = 3, RolNombre = Rol.Solicitante });
            falla.Usuarios.Add(Persona(5, Correo, 3));
            falla.SaveChanges();
            var correo = new CorreoDePrueba();
            var piso = TimeSpan.FromMilliseconds(150);
            var servicio = new RecuperacionService(falla, new RelojMovible(), new HasherDePrueba(), new IntentosLoginService(new MemoryCache(new MemoryCacheOptions())), correo,
                new OrigenDePrueba(), fallo == "generador" ? new GeneradorQueFalla() : new GeneradorDePrueba(), piso);
            if (fallo == "limite")
                servicio = new RecuperacionService(falla, new RelojMovible(), new HasherDePrueba(), new IntentosQueFallan(), correo, new OrigenDePrueba(), new GeneradorDePrueba(), piso);
            if (fallo == "db") falla.Falla = new DbUpdateException();
            if (fallo == "inesperado") falla.Falla = new InvalidOperationException("inesperado");

            var inicio = System.Diagnostics.Stopwatch.GetTimestamp();
            var resultado = await servicio.SolicitarAsync(Correo);

            Assert.Equal(TipoError.Ninguno, resultado.Error);
            Assert.Equal(0, correo.Despertares);
            Assert.True(System.Diagnostics.Stopwatch.GetElapsedTime(inicio) >= piso - TimeSpan.FromMilliseconds(20));
            // La petición que no se pudo guardar no se queda pendiente en el contexto (en "limite" y "generador" nunca se llega a agregar)
            Assert.DoesNotContain(falla.ChangeTracker.Entries<RestablecimientoContrasena>(), e => e.State == Microsoft.EntityFrameworkCore.EntityState.Added);
        }

        // Si avisar al servicio de envíos falla, la petición ya está guardada: se responde igual y no se borra en un guardado posterior
        [Fact]
        public async Task SiFallaAvisarAlServicioDeEnviosLaPeticionGuardadaSeConserva()
        {
            var c = BaseDePrueba.Nueva();
            c.Roles.Add(new Rol { Id = 3, RolNombre = Rol.Solicitante });
            c.Usuarios.Add(Persona(5, Correo, 3));
            c.SaveChanges();
            var servicio = new RecuperacionService(c, new RelojMovible(), new HasherDePrueba(), new IntentosLoginService(new MemoryCache(new MemoryCacheOptions())),
                new CorreoQueFallaAlDespertar(), new OrigenDePrueba(), new GeneradorDePrueba(), TimeSpan.Zero);

            var resultado = await servicio.SolicitarAsync(Correo);
            await c.SaveChangesAsync();   // un guardado posterior del mismo scope no debe borrarla

            Assert.Equal(TipoError.Ninguno, resultado.Error);
            Assert.Equal(1, await c.RestablecimientosContrasena.CountAsync());
        }

        [Fact]
        public async Task DosUsosSimultaneosDelMismoEnlaceNoSePisan()
        {
            var falla = new ContextoQueFalla(BaseDePrueba.Opciones());
            falla.Roles.Add(new Rol { Id = 3, RolNombre = Rol.Solicitante });
            falla.Usuarios.Add(Persona(5, Correo, 3));
            falla.SaveChanges();
            var servicio = new RecuperacionService(falla, new RelojMovible(), new HasherDePrueba(), new IntentosLoginService(new MemoryCache(new MemoryCacheOptions())), new CorreoDePrueba(),
                new OrigenDePrueba(), new GeneradorDePrueba(), TimeSpan.Zero);
            await servicio.SolicitarAsync(Correo);
            var token = new GeneradorDePrueba().Derivar((await falla.RestablecimientosContrasena.AsNoTracking().SingleAsync()).Nonce!);
            falla.Falla = new DbUpdateConcurrencyException();   // la otra petición usó el enlace entre la lectura y el guardado

            Assert.Equal(TipoError.Invalido, (await servicio.RestablecerAsync(token, "Nueva12345")).Error);
        }

        // ---------- El administrador y el jefe ejecutor ----------

        private static UsuarioService Admin(AplicacionDbContext c, ICorreoSaliente? correo) =>
            new(c, new RelojDePrueba(), new UsuarioDePrueba(1, Rol.SuperAdmin), new HasherDePrueba(), new IntentosLoginService(new MemoryCache(new MemoryCacheOptions())), correo);

        [Fact]
        public async Task ConElCorreoFuncionandoElAdministradorNoRestableceAlJefeEjecutor()
        {
            var e = Preparar(correoHabilitado: true);

            var resultado = await Admin(e.Contexto, e.Correo).RestablecerContrasenaAsync(2);

            Assert.Equal(TipoError.Prohibido, resultado.Error);
            Assert.Equal("hash:Vieja1234", (await e.Contexto.Usuarios.AsNoTracking().SingleAsync(u => u.Id == 2)).Contrasena);
        }

        [Fact]
        public async Task ConElCorreoFuncionandoElAdministradorTampocoLeQuitaElRolAlJefeEjecutorParaRodearLaRegla()
        {
            var e = Preparar(correoHabilitado: true);

            var resultado = await Admin(e.Contexto, e.Correo).ActualizarAsync(2, new ActualizarUsuarioDto { Nombre = "U2", Apellido = "A", Correo = "jefe@t.mx", RolId = 3 });

            Assert.Equal(TipoError.Prohibido, resultado.Error);
            Assert.Equal(2, (await e.Contexto.Usuarios.AsNoTracking().SingleAsync(u => u.Id == 2)).RolId);
            // Sin correo (todavía no hay SMTP) sí se puede
            var sinCorreo = Preparar(correoHabilitado: false);
            Assert.True((await Admin(sinCorreo.Contexto, sinCorreo.Correo).ActualizarAsync(2, new ActualizarUsuarioDto { Nombre = "U2", Apellido = "A", Correo = "jefe@t.mx", RolId = 3 })).Exito);
        }

        [Fact]
        public async Task SinCorreoElAdministradorSiPuedeRestablecerAlJefeEjecutor()
        {
            var e = Preparar(correoHabilitado: false);

            Assert.True((await Admin(e.Contexto, e.Correo).RestablecerContrasenaAsync(2)).Exito);
            Assert.True((await Admin(e.Contexto, null).RestablecerContrasenaAsync(2)).Exito);
        }

        [Fact]
        public async Task ElAdministradorSiRestableceALosDemasYQuedaLaBitacoraQueAvisaAlDueno()
        {
            var e = Preparar(correoHabilitado: true);

            var resultado = await Admin(e.Contexto, e.Correo).RestablecerContrasenaAsync(5);

            Assert.True(resultado.Exito);
            var registro = await e.Contexto.Bitacora.SingleAsync();
            Assert.Equal((EntidadBitacora.Usuario, "5", AccionBitacora.ContrasenaRestablecida, 1), (registro.Entidad, registro.Clave, registro.Accion, registro.UsuarioId));
            var aviso = Assert.Single(await new AvisosService(e.Contexto).ConstruirAsync(registro.Id));
            Assert.Equal([Correo], aviso.Destinatarios);
            Assert.DoesNotContain(resultado.Valor!.ContrasenaTemporal, aviso.Cuerpo);
        }

        [Fact]
        public async Task ElAvisoDeSeguridadDeUnaContrasenaRecuperadaLlegaAlPropioUsuarioAunqueFueElQuienActuo()
        {
            var e = Preparar();
            await e.Servicio.SolicitarAsync(Correo);
            await e.Servicio.RestablecerAsync((await e.Tokens()).Single(), "Nueva12345");
            var registro = await e.Contexto.Bitacora.SingleAsync();

            var aviso = Assert.Single(await new AvisosService(e.Contexto).ConstruirAsync(registro.Id));

            Assert.Equal([Correo], aviso.Destinatarios);
            Assert.Contains("se restableció", aviso.Cuerpo);
        }
    }
}
