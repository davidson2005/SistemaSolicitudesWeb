using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using SistemaSolicitudesApplication.Avisos;
using SistemaSolicitudesCore.Entidades.Usuarios;
using SistemaSolicitudesInfrastructure.Correo;

namespace SistemaSolicitudes.Tests.Application
{
    // Purga de los enlaces de recuperación vencidos y tope global de correos por hora
    public class PurgaYTopeDeCorreosTests
    {
        private static readonly DateTime Ahora = new(2026, 11, 28, 12, 0, 0, DateTimeKind.Utc);

        private sealed class RelojMovible : TimeProvider
        {
            public DateTimeOffset Ahora { get; set; } = new(2026, 11, 28, 12, 0, 0, TimeSpan.Zero);
            public override DateTimeOffset GetUtcNow() => Ahora;
        }

        private static string Huella(int n) => n.ToString("x").PadLeft(64, '0');

        // ---------- Purga ----------

        [Fact]
        public async Task BorraLosEnlacesQueVencieronHaceMasDeUnDiaYConservaLosRecientes()
        {
            var c = BaseDePrueba.Nueva();
            c.Roles.Add(new Rol { Id = 1, RolNombre = Rol.Solicitante });
            c.Usuarios.Add(new Usuario { Id = 1, Nombre = "A", Apellido = "B", Correo = "a@t.mx", Contrasena = "x", RolId = 1, FechaCreacion = Ahora });
            await c.SaveChangesAsync();
            c.RestablecimientosContrasena.AddRange(
                RestablecimientoContrasena.Crear(1, Huella(1), Ahora.AddDays(-3)),                       // vencido hace 2 días y medio
                RestablecimientoContrasena.Crear(1, Huella(2), Ahora.AddHours(-26)),                     // vencido hace 25,5 horas
                RestablecimientoContrasena.Crear(1, Huella(3), Ahora.AddHours(-23)),                     // venció hace 22,5 horas
                RestablecimientoContrasena.Crear(1, Huella(4), Ahora.AddMinutes(-10)));                  // sigue vigente
            await c.SaveChangesAsync();

            var borradas = await PurgaDeRecuperaciones.PurgarAsync(c, Ahora);

            Assert.Equal(2, borradas);
            Assert.Equal([Huella(3), Huella(4)], c.RestablecimientosContrasena.AsNoTracking().OrderBy(r => r.HuellaToken).Select(r => r.HuellaToken).ToList());
        }

        [Fact]
        public async Task LaPurgaPorLotesBorraTodoYSinNadaQueBorrarDevuelveCero()
        {
            var c = BaseDePrueba.Nueva();
            c.Roles.Add(new Rol { Id = 1, RolNombre = Rol.Solicitante });
            c.Usuarios.Add(new Usuario { Id = 1, Nombre = "A", Apellido = "B", Correo = "a@t.mx", Contrasena = "x", RolId = 1, FechaCreacion = Ahora });
            await c.SaveChangesAsync();
            Assert.Equal(0, await PurgaDeRecuperaciones.PurgarAsync(c, Ahora));

            for (var i = 1; i <= 1200; i++) c.RestablecimientosContrasena.Add(RestablecimientoContrasena.Crear(1, Huella(i), Ahora.AddDays(-5)));
            await c.SaveChangesAsync();

            Assert.Equal(1200, await PurgaDeRecuperaciones.PurgarAsync(c, Ahora));
            Assert.Empty(c.RestablecimientosContrasena);
        }

        // ---------- Tope global ----------

        private static (CorreoSaliente Correo, ColaDeAvisos Cola, RelojMovible Reloj) Preparar(int maximo)
        {
            var cola = new ColaDeAvisos();
            var reloj = new RelojMovible();
            return (new CorreoSaliente(cola, Options.Create(new OpcionesCorreo { MaximoPorHora = maximo }), reloj, NullLogger<CorreoSaliente>.Instance), cola, reloj);
        }

        private static MensajeCorreo Mensaje(int n) => new([$"u{n}@t.mx"], "Asunto " + n, "Cuerpo");

        private static int Encolados(ColaDeAvisos cola)
        {
            var n = 0;
            while (cola.Mensajes.TryRead(out _)) n++;
            return n;
        }

        [Fact]
        public void PasadoElTopeDeLaHoraSeDescartaLoDemas()
        {
            var (correo, cola, _) = Preparar(3);

            for (var i = 0; i < 10; i++) correo.Encolar(Mensaje(i));

            Assert.Equal(3, Encolados(cola));
        }

        [Fact]
        public void AlPasarLaHoraVuelveAHaberCupoYLaVentanaEsDeslizante()
        {
            var (correo, cola, reloj) = Preparar(2);
            correo.Encolar(Mensaje(1));
            reloj.Ahora = reloj.Ahora.AddMinutes(40);
            correo.Encolar(Mensaje(2));
            correo.Encolar(Mensaje(3));                      // tope: se descarta
            Assert.Equal(2, Encolados(cola));

            reloj.Ahora = reloj.Ahora.AddMinutes(21);        // el primero ya salió de la ventana (61 min), el segundo no
            correo.Encolar(Mensaje(4));
            correo.Encolar(Mensaje(5));                      // otra vez al tope

            Assert.Equal(1, Encolados(cola));
        }

        [Fact]
        public void ConElTopeEnCeroNoHayLimite()
        {
            var (correo, cola, _) = Preparar(0);

            for (var i = 0; i < 150; i++) correo.Encolar(Mensaje(i));

            Assert.Equal(150, Encolados(cola));
        }

        [Fact]
        public void LaConfiguracionExponeLoQueApplicationNecesita()
        {
            var cola = new ColaDeAvisos();
            var correo = new CorreoSaliente(cola, Options.Create(new OpcionesCorreo { Habilitado = true, UrlRestablecer = "  " }), new RelojMovible(), NullLogger<CorreoSaliente>.Instance);

            Assert.True(correo.Habilitado);
            Assert.Null(correo.UrlRestablecer);
        }
    }
}
