using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using SistemaSolicitudesApplication.Avisos;
using SistemaSolicitudesCore.Entidades.Usuarios;
using SistemaSolicitudesInfrastructure.Correo;
using SistemaSolicitudesInfrastructure.Data;

namespace SistemaSolicitudes.Tests.Application
{
    // Purga de los enlaces de recuperación vencidos y envío de los que están por salir (con su tope por hora)
    public class PurgaYTopeDeCorreosTests
    {
        private static readonly DateTime Ahora = new(2026, 11, 28, 12, 0, 0, DateTimeKind.Utc);

        private sealed class RelojMovible : TimeProvider
        {
            public DateTimeOffset Ahora { get; set; } = new(2026, 11, 28, 12, 0, 0, TimeSpan.Zero);
            public override DateTimeOffset GetUtcNow() => Ahora;
        }

        private sealed class NotificadorDePrueba : INotificadorCorreo
        {
            public List<MensajeCorreo> Enviados { get; } = new();
            public bool Funciona { get; set; } = true;

            public Task<bool> EnviarAsync(MensajeCorreo mensaje, CancellationToken cancellationToken)
            {
                if (Funciona) Enviados.Add(mensaje);
                return Task.FromResult(Funciona);
            }
        }

        private static string Huella(int n) => n.ToString("x").PadLeft(64, '0');
        private static byte[] Nonce(int n) => BitConverter.GetBytes(n).Concat(new byte[28]).ToArray();

        private static AplicacionDbContext Base()
        {
            var c = BaseDePrueba.Nueva();
            c.Roles.Add(new Rol { Id = 1, RolNombre = Rol.Solicitante });
            for (var i = 1; i <= 3; i++)
                c.Usuarios.Add(new Usuario { Id = i, Nombre = "U" + i, Apellido = "B", Correo = $"u{i}@t.mx", Contrasena = "x", RolId = 1, FechaCreacion = Ahora });
            c.SaveChanges();
            return c;
        }

        // ---------- Purga ----------

        [Fact]
        public async Task BorraLosEnlacesQueVencieronHaceMasDeUnDiaYConservaLosRecientes()
        {
            var c = Base();
            c.RestablecimientosContrasena.AddRange(
                RestablecimientoContrasena.Crear(1, Huella(1), Ahora.AddDays(-3), Nonce(1)),     // vencido hace 2 días y medio
                RestablecimientoContrasena.Crear(1, Huella(2), Ahora.AddHours(-26), Nonce(2)),   // vencido hace 25,5 horas
                RestablecimientoContrasena.Crear(1, Huella(3), Ahora.AddHours(-23), Nonce(3)),   // venció hace 22,5 horas
                RestablecimientoContrasena.Crear(1, Huella(4), Ahora.AddMinutes(-10), Nonce(4))); // sigue vigente
            await c.SaveChangesAsync();

            var borradas = await PurgaDeRecuperaciones.PurgarAsync(c, Ahora);

            Assert.Equal(2, borradas);
            Assert.Equal([Huella(3), Huella(4)], c.RestablecimientosContrasena.AsNoTracking().OrderBy(r => r.HuellaToken).Select(r => r.HuellaToken).ToList());
        }

        [Fact]
        public async Task LaPurgaPorLotesBorraTodoYSinNadaQueBorrarDevuelveCero()
        {
            var c = Base();
            Assert.Equal(0, await PurgaDeRecuperaciones.PurgarAsync(c, Ahora));

            for (var i = 1; i <= 1200; i++) c.RestablecimientosContrasena.Add(RestablecimientoContrasena.Crear(1, Huella(i), Ahora.AddDays(-5), Nonce(i)));
            await c.SaveChangesAsync();

            Assert.Equal(1200, await PurgaDeRecuperaciones.PurgarAsync(c, Ahora));
            Assert.Empty(c.RestablecimientosContrasena);
        }

        // ---------- Envío de los enlaces pendientes ----------

        private static Task<int> Procesar(AplicacionDbContext c, NotificadorDePrueba n, RelojMovible reloj, int maximoPorHora = 100, string? url = "https://app.t.mx/R#token={token}") =>
            new ProcesadorDeRecuperaciones().ProcesarAsync(c, new RecuperacionServiceTests.GeneradorDePrueba(), n,
                new OpcionesCorreo { MaximoPorHora = maximoPorHora, UrlRestablecer = url ?? "" }, reloj, NullLogger.Instance, CancellationToken.None);

        private static async Task Pedir(AplicacionDbContext c, int usuarioId, int n, DateTime? creado = null)
        {
            c.RestablecimientosContrasena.Add(RestablecimientoContrasena.Crear(usuarioId, Huella(n), creado ?? Ahora, Nonce(n)));
            await c.SaveChangesAsync();
        }

        [Fact]
        public async Task ManejaElCorreoConElTokenCalculadoDelNonceYMarcaLaPeticionComoEnviada()
        {
            var c = Base();
            await Pedir(c, 2, 7);
            var n = new NotificadorDePrueba();

            Assert.Equal(1, await Procesar(c, n, new RelojMovible()));

            var mensaje = Assert.Single(n.Enviados);
            Assert.Equal(["u2@t.mx"], mensaje.Destinatarios);
            Assert.Contains("https://app.t.mx/R#token=tok-" + Convert.ToHexString(Nonce(7)).ToLowerInvariant(), mensaje.Cuerpo);
            Assert.NotNull((await c.RestablecimientosContrasena.AsNoTracking().SingleAsync()).EnviadoEn);
            Assert.Equal(0, await Procesar(c, n, new RelojMovible()));   // ya no se manda otra vez
            Assert.Single(n.Enviados);
        }

        [Fact]
        public async Task LasPeticionesPendientesSobrevivenAUnReinicioPorqueLaFilaEsLaCola()
        {
            var c = Base();
            await Pedir(c, 1, 1);
            await Pedir(c, 2, 2);
            var n = new NotificadorDePrueba();

            // Otro procesador (la API se reinició) retoma lo pendiente
            Assert.Equal(2, await Procesar(c, n, new RelojMovible()));
            Assert.Equal(["u1@t.mx", "u2@t.mx"], n.Enviados.Select(m => m.Destinatarios[0]).OrderBy(x => x));
        }

        [Fact]
        public async Task NoSeMandaLoQueYaVencioSeUsoOEsAnteriorAlNonce()
        {
            var c = Base();
            await Pedir(c, 1, 1, creado: Ahora.AddHours(-1));                 // venció hace media hora
            await Pedir(c, 2, 2);
            (await c.RestablecimientosContrasena.FirstAsync(r => r.HuellaToken == Huella(2))).Invalidar(Ahora);   // ya se usó o se invalidó
            c.RestablecimientosContrasena.Add(new RestablecimientoContrasena { UsuarioId = 3, HuellaToken = Huella(3), CreadoEn = Ahora, VenceEn = Ahora.AddMinutes(30) });   // anterior al nonce
            await c.SaveChangesAsync();
            var n = new NotificadorDePrueba();

            Assert.Equal(0, await Procesar(c, n, new RelojMovible()));
            Assert.Empty(n.Enviados);
        }

        [Fact]
        public async Task UnEnvioQueFallaSeReintentaYAlLlegarAlMaximoSeDaPorPerdido()
        {
            var c = Base();
            await Pedir(c, 1, 1);
            var n = new NotificadorDePrueba { Funciona = false };

            for (var i = 1; i < RestablecimientoContrasena.MaximoIntentosDeEnvio; i++)
            {
                Assert.Equal(0, await Procesar(c, n, new RelojMovible()));
                Assert.Null((await c.RestablecimientosContrasena.AsNoTracking().SingleAsync()).EnviadoEn);   // sigue pendiente
            }
            await Procesar(c, n, new RelojMovible());                     // el último intento

            Assert.NotNull((await c.RestablecimientosContrasena.AsNoTracking().SingleAsync()).EnviadoEn);
            n.Funciona = true;
            Assert.Equal(0, await Procesar(c, n, new RelojMovible()));     // ya no se reintenta: la persona pide otro enlace
            Assert.Empty(n.Enviados);
        }

        [Fact]
        public async Task ElTopeDeLaHoraHaceEsperarLosEnviosYNoLosDescarta()
        {
            var c = Base();
            await Pedir(c, 1, 1);
            await Pedir(c, 2, 2);
            await Pedir(c, 3, 3);
            var reloj = new RelojMovible();
            var n = new NotificadorDePrueba();

            Assert.Equal(2, await Procesar(c, n, reloj, maximoPorHora: 2));
            Assert.Equal(0, await Procesar(c, n, reloj, maximoPorHora: 2));          // sin cupo: el tercero espera

            reloj.Ahora = reloj.Ahora.AddMinutes(61);                                // pasó la hora, pero el enlace de 30 min ya venció
            Assert.Equal(0, await Procesar(c, n, reloj, maximoPorHora: 2));
            Assert.Equal(2, n.Enviados.Count);
        }

        [Fact]
        public async Task LoQueEsperaSaleEnCuantoHayCupoSiElEnlaceTodaviaSirve()
        {
            var c = Base();
            await Pedir(c, 1, 1);
            await Pedir(c, 2, 2);
            var reloj = new RelojMovible();
            var n = new NotificadorDePrueba();
            Assert.Equal(1, await Procesar(c, n, reloj, maximoPorHora: 1));

            reloj.Ahora = reloj.Ahora.AddMinutes(10);                                 // el cupo de la hora sigue ocupado: el segundo espera
            Assert.Equal(0, await Procesar(c, n, reloj, maximoPorHora: 1));
            Assert.Single(n.Enviados);

            Assert.Equal(1, await Procesar(c, n, reloj, maximoPorHora: 0));           // sin tope (o con cupo) y el enlace aún vigente: sale
            Assert.Equal(2, n.Enviados.Count);
        }

        [Fact]
        public async Task LaCuentaDeLosCorreosDeLaHoraSoloMiraLosEnviadosEnEsaHora()
        {
            var c = Base();
            await Pedir(c, 1, 1, creado: Ahora.AddHours(-5));
            (await c.RestablecimientosContrasena.SingleAsync()).MarcarEnviado(Ahora.AddHours(-5).AddMinutes(1));   // salió hace 5 horas
            await Pedir(c, 2, 2);
            var n = new NotificadorDePrueba();

            Assert.Equal(1, await Procesar(c, n, new RelojMovible(), maximoPorHora: 1));   // el envío de hace 5 horas ya no gasta cupo
        }

        [Fact]
        public void ElNonceDebeMedir32BytesYLaHuellaSerUnSha256()
        {
            Assert.Throws<ArgumentException>(() => RestablecimientoContrasena.Crear(1, Huella(1), Ahora, new byte[16]));
            Assert.Throws<ArgumentException>(() => RestablecimientoContrasena.Crear(1, "corta", Ahora, Nonce(1)));
            Assert.Throws<ArgumentOutOfRangeException>(() => RestablecimientoContrasena.Crear(0, Huella(1), Ahora, Nonce(1)));
        }
    }
}
