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
    // "Olvidé mi contraseña" (RF-025) y que el administrador no restablezca al jefe ejecutor cuando el correo funciona
    public class RecuperacionServiceTests
    {
        private const string Correo = "ana@t.mx";

        private sealed class CorreoDePrueba(bool habilitado = true, string? url = "https://app.t.mx/Restablecer#token={token}") : ICorreoSaliente
        {
            public bool Habilitado { get; } = habilitado;
            public string? UrlRestablecer { get; } = url;
            public List<MensajeCorreo> Enviados { get; } = new();
            public void Encolar(MensajeCorreo mensaje) => Enviados.Add(mensaje);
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

        private sealed record Escenario(RecuperacionService Servicio, AplicacionDbContext Contexto, CorreoDePrueba Correo, RelojMovible Reloj, IntentosLoginService Intentos, OrigenDePrueba Origen);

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
            return new Escenario(new RecuperacionService(c, reloj, new HasherDePrueba(), intentos, correo, origen), c, correo, reloj, intentos, origen);
        }

        private static Usuario Persona(int id, string correo, int rolId, bool activo = true) => new()
        {
            Id = id, Nombre = "U" + id, Apellido = "A", Correo = correo, Contrasena = "hash:Vieja1234", RolId = rolId, FechaCreacion = RelojDePrueba.Ahora, activo = activo
        };

        // El token viaja en el enlace del correo
        private static string TokenDe(MensajeCorreo m)
        {
            var cuerpo = m.Cuerpo;
            var i = cuerpo.IndexOf("#token=", StringComparison.Ordinal) + "#token=".Length;
            var f = cuerpo.IndexOfAny([' ', '\n'], i);
            return Uri.UnescapeDataString(cuerpo[i..f].TrimEnd('.'));
        }

        // ---------- Solicitar ----------

        [Fact]
        public async Task PedirElEnlaceMandaUnCorreoConUnTokenQueNoQuedaGuardado()
        {
            var e = Preparar();

            Assert.True((await e.Servicio.SolicitarAsync(Correo)).Exito);

            var mensaje = Assert.Single(e.Correo.Enviados);
            Assert.Equal([Correo], mensaje.Destinatarios);
            var token = TokenDe(mensaje);
            Assert.True(token.Length >= 43);
            var guardada = await e.Contexto.RestablecimientosContrasena.SingleAsync();
            Assert.Equal(5, guardada.UsuarioId);
            Assert.Equal(64, guardada.HuellaToken.Length);
            Assert.DoesNotContain(token, guardada.HuellaToken);
            Assert.Equal(guardada.CreadoEn.AddMinutes(30), guardada.VenceEn);
        }

        [Theory]
        [InlineData("nadie@t.mx")]
        [InlineData("baja@t.mx")]
        [InlineData("")]
        [InlineData(null)]
        [InlineData("   ")]
        public async Task SiElCorreoNoExisteOEstaDesactivadoSeResponde_IgualYNoSeManda_Nada(string? correo)
        {
            var e = Preparar();

            Assert.True((await e.Servicio.SolicitarAsync(correo)).Exito);

            Assert.Empty(e.Correo.Enviados);
            Assert.Empty(e.Contexto.RestablecimientosContrasena);
        }

        [Fact]
        public async Task UnaPeticionNuevaNoAnulaElEnlaceQueLaPersonaTodaviaTieneEnElBuzon()
        {
            var e = Preparar();
            await e.Servicio.SolicitarAsync(Correo);
            await e.Servicio.SolicitarAsync(Correo);   // por ejemplo, alguien más pidiendo otro: no debe matar el primero
            var primero = TokenDe(e.Correo.Enviados[0]);
            var segundo = TokenDe(e.Correo.Enviados[1]);

            Assert.True((await e.Servicio.RestablecerAsync(primero, "Nueva12345")).Exito);
            // Al usar uno, el otro queda sin efecto
            Assert.Equal(TipoError.Invalido, (await e.Servicio.RestablecerAsync(segundo, "Otra123456")).Error);
        }

        [Fact]
        public async Task UnCambioDeContrasenaPorOtraViaDejaSinEfectoLosEnlacesPendientes()
        {
            var e = Preparar(correoHabilitado: false);
            await e.Servicio.SolicitarAsync(Correo);
            var token = TokenDe(e.Correo.Enviados[0]);

            await Admin(e.Contexto, e.Correo).RestablecerContrasenaAsync(5);
            Assert.Equal(TipoError.Invalido, (await e.Servicio.RestablecerAsync(token, "Nueva12345")).Error);

        }

        [Fact]
        public async Task CambiarLaPropiaContrasenaDejaSinEfectoLosEnlacesPendientes()
        {
            var e = Preparar(correoHabilitado: false);
            await e.Servicio.SolicitarAsync(Correo);
            var token = TokenDe(e.Correo.Enviados[0]);
            var propio = new UsuarioService(e.Contexto, new RelojDePrueba(), new UsuarioDePrueba(5, Rol.Solicitante), new HasherDePrueba(), e.Intentos, e.Correo);

            Assert.True((await propio.CambiarContrasenaPropiaAsync("Vieja1234", "Mia1234567")).Exito);

            Assert.Equal(TipoError.Invalido, (await e.Servicio.RestablecerAsync(token, "Nueva12345")).Error);
        }

        [Fact]
        public async Task SoloSeAtiendenCincoPeticionesPorCorreoEnLaVentana()
        {
            var e = Preparar();

            for (var i = 0; i < 8; i++) Assert.True((await e.Servicio.SolicitarAsync(Correo)).Exito);

            Assert.Equal(IntentosLoginService.MaximoIntentos, e.Correo.Enviados.Count);
        }

        [Fact]
        public async Task QuienAgotaSuLimiteDesdeSuIPNoBloqueaALaPersonaQuePideSuEnlaceDesdeOtra()
        {
            var e = Preparar();
            e.Origen.Ip = "203.0.113.9";   // el atacante
            for (var i = 0; i < 10; i++) await e.Servicio.SolicitarAsync(Correo);
            Assert.Equal(IntentosLoginService.MaximoIntentos, e.Correo.Enviados.Count);

            e.Origen.Ip = "10.0.0.1";      // la dueña de la cuenta
            await e.Servicio.SolicitarAsync(Correo);

            Assert.Equal(IntentosLoginService.MaximoIntentos + 1, e.Correo.Enviados.Count);
        }

        [Fact]
        public async Task SinIPConocidaTodosComparteElMismoCupo()
        {
            var e = Preparar();
            e.Origen.Ip = null;

            for (var i = 0; i < 8; i++) await e.Servicio.SolicitarAsync(Correo);

            Assert.Equal(IntentosLoginService.MaximoIntentos, e.Correo.Enviados.Count);
        }

        [Fact]
        public async Task AlRestablecerConExitoSeLimpiaElLimiteDePeticiones()
        {
            var e = Preparar();
            for (var i = 0; i < IntentosLoginService.MaximoIntentos; i++) await e.Servicio.SolicitarAsync(Correo);
            await e.Servicio.SolicitarAsync(Correo);   // ya bloqueado: no manda
            Assert.Equal(IntentosLoginService.MaximoIntentos, e.Correo.Enviados.Count);

            await e.Servicio.RestablecerAsync(TokenDe(e.Correo.Enviados[^1]), "Nueva12345");
            var antes = e.Correo.Enviados.Count;
            await e.Servicio.SolicitarAsync(Correo);

            Assert.Equal(antes + 1, e.Correo.Enviados.Count);
        }

        [Fact]
        public async Task SinUrlConfiguradaElCorreoLlevaElCodigo()
        {
            var e = Preparar(url: null);

            await e.Servicio.SolicitarAsync(Correo);

            Assert.Contains("Código para restablecerla:", Assert.Single(e.Correo.Enviados).Cuerpo);
        }

        // ---------- Restablecer ----------

        [Fact]
        public async Task ElEnlaceFijaLaContrasenaYServiceUnaSolaVez()
        {
            var e = Preparar();
            await e.Servicio.SolicitarAsync(Correo);
            var token = TokenDe(e.Correo.Enviados[0]);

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
            var token = TokenDe(e.Correo.Enviados[0]);

            e.Reloj.Ahora = e.Reloj.Ahora.AddMinutes(29).AddSeconds(59);
            var aTiempo = await e.Servicio.RestablecerAsync(token, "Nueva12345");
            Assert.True(aTiempo.Exito);

            var e2 = Preparar();
            await e2.Servicio.SolicitarAsync(Correo);
            var token2 = TokenDe(e2.Correo.Enviados[0]);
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
            var token = TokenDe(e.Correo.Enviados[0]);

            Assert.Equal(TipoError.Invalido, (await e.Servicio.RestablecerAsync(token, "corta")).Error);
            Assert.Equal(TipoError.Invalido, (await e.Servicio.RestablecerAsync(token, "        ")).Error);
            Assert.True((await e.Servicio.RestablecerAsync(token, "Nueva12345")).Exito);   // el intento fallido no gastó el enlace
        }

        [Fact]
        public async Task SiLaCuentaSeDesactivaAntesDeUsarElEnlaceYaNoSirve()
        {
            var e = Preparar();
            await e.Servicio.SolicitarAsync(Correo);
            var token = TokenDe(e.Correo.Enviados[0]);
            (await e.Contexto.Usuarios.FindAsync(5))!.Desactivar();
            await e.Contexto.SaveChangesAsync();

            Assert.Equal(TipoError.Invalido, (await e.Servicio.RestablecerAsync(token, "Nueva12345")).Error);
        }

        [Fact]
        public async Task RestablecerDejaBitacoraAvisaAlUsuarioYLimpiaLosBloqueos()
        {
            var e = Preparar();
            for (var i = 0; i < IntentosLoginService.MaximoIntentos; i++) e.Intentos.RegistrarFallo(Correo);
            Assert.NotNull(e.Intentos.TiempoBloqueoRestante(Correo));
            await e.Servicio.SolicitarAsync(Correo);
            var token = TokenDe(e.Correo.Enviados[0]);

            await e.Servicio.RestablecerAsync(token, "Nueva12345");

            Assert.Null(e.Intentos.TiempoBloqueoRestante(Correo));
            var registro = await e.Contexto.Bitacora.SingleAsync();
            Assert.Equal((EntidadBitacora.Usuario, "5", AccionBitacora.ContrasenaRecuperada, 5), (registro.Entidad, registro.Clave, registro.Accion, registro.UsuarioId));
            Assert.Equal(2, e.Correo.Enviados.Count);
            Assert.Contains("se restableció", e.Correo.Enviados[1].Cuerpo);
            Assert.DoesNotContain("Nueva12345", e.Correo.Enviados[1].Cuerpo);
        }

        [Fact]
        public async Task DosUsosSimultaneosDelMismoEnlaceNoSePisan()
        {
            var falla = new ContextoQueFalla(BaseDePrueba.Opciones());
            falla.Roles.Add(new Rol { Id = 3, RolNombre = Rol.Solicitante });
            falla.Usuarios.Add(Persona(5, Correo, 3));
            falla.SaveChanges();
            var correo = new CorreoDePrueba();
            var servicio = new RecuperacionService(falla, new RelojMovible(), new HasherDePrueba(), new IntentosLoginService(new MemoryCache(new MemoryCacheOptions())), correo, new OrigenDePrueba());
            await servicio.SolicitarAsync(Correo);
            falla.Falla = new DbUpdateConcurrencyException();   // la otra petición usó el enlace entre la lectura y el guardado

            Assert.Equal(TipoError.Invalido, (await servicio.RestablecerAsync(TokenDe(correo.Enviados[0]), "Nueva12345")).Error);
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
            Assert.Empty(e.Correo.Enviados);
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
        public async Task ElAdministradorSiRestableceALosDemasYElDuenoRecibeUnAviso()
        {
            var e = Preparar(correoHabilitado: true);

            var resultado = await Admin(e.Contexto, e.Correo).RestablecerContrasenaAsync(5);

            Assert.True(resultado.Exito);
            var aviso = Assert.Single(e.Correo.Enviados);
            Assert.Equal([Correo], aviso.Destinatarios);
            Assert.DoesNotContain(resultado.Valor!.ContrasenaTemporal, aviso.Cuerpo);
        }
    }
}
