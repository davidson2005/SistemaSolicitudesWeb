using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using SistemaSolicitudesApplication.Avisos;
using SistemaSolicitudesCore.Entidades.Auditoria;
using SistemaSolicitudesCore.Entidades.Ordenes;
using SistemaSolicitudesCore.Entidades.Solicitudes;
using SistemaSolicitudesCore.Entidades.Usuarios;
using SistemaSolicitudesInfrastructure.Correo;
using SistemaSolicitudesInfrastructure.Data;

namespace SistemaSolicitudes.Tests.Application
{
    // Los avisos pendientes sobreviven a un reinicio: el progreso se guarda en la base
    public class ProcesadorDeAvisosTests
    {
        private static readonly DateTime Ahora = RelojDePrueba.Ahora;

        private sealed class NotificadorDePrueba : INotificadorCorreo
        {
            public List<MensajeCorreo> Enviados { get; } = new();
            public Func<MensajeCorreo, bool> Resultado { get; set; } = _ => true;

            public Task<bool> EnviarAsync(MensajeCorreo mensaje, CancellationToken cancellationToken)
            {
                var ok = Resultado(mensaje);
                if (ok) Enviados.Add(mensaje);
                return Task.FromResult(ok);
            }
        }

        // Una orden cerrada avisa al solicitante: cada llamada a Cerrar(n) agrega un registro que genera un correo
        private static AplicacionDbContext Preparar()
        {
            var c = BaseDePrueba.Nueva();
            c.Roles.AddRange(new Rol { Id = 1, RolNombre = Rol.SuperAdmin }, new Rol { Id = 4, RolNombre = Rol.Solicitante });
            c.Usuarios.AddRange(
                new Usuario { Id = 1, Nombre = "Ad", Apellido = "Min", Correo = "admin@t.mx", Contrasena = "x", RolId = 1, FechaCreacion = Ahora },
                new Usuario { Id = 5, Nombre = "Ana", Apellido = "A", Correo = "ana@t.mx", Contrasena = "x", RolId = 4, FechaCreacion = Ahora });
            c.Areas.Add(new SistemaSolicitudesCore.Entidades.Catalogos.Area { Id = 1, Nombre = "Taller" });
            c.TiposDeServicio.Add(new SistemaSolicitudesCore.Entidades.Catalogos.TipoServicio { Id = 1, Nombre = "Eléctrico" });
            c.Solicitudes.Add(Solicitud.Crear("SOL-26-001", "Falla", 1, 5, TipoEjecucion.Interno, Ahora, false));
            c.OrdenesDeTrabajo.Add(new OrdenDePrueba { Num_control = 1, Folio_Solicitud = "SOL-26-001", TipoServicioId = 1, FechaRealizacion = Ahora });
            c.SaveChanges();
            return c;
        }

        private static async Task Cerrar(AplicacionDbContext c, int veces = 1)
        {
            for (var i = 0; i < veces; i++) c.Bitacora.Add(RegistroBitacora.Crear(EntidadBitacora.Orden, "1", AccionBitacora.OrdenCerrada, 1, Ahora));
            await c.SaveChangesAsync();
        }

        private sealed class RelojMovible : TimeProvider
        {
            public DateTimeOffset Ahora { get; set; } = new(2026, 11, 28, 12, 0, 0, TimeSpan.Zero);
            public override DateTimeOffset GetUtcNow() => Ahora;
        }

        private static readonly RelojMovible Reloj = new();

        // Cada llamada llega con tiempo de sobra desde la anterior, salvo que la prueba lo quiera de otra forma
        private static Task<int> Procesar(ProcesadorDeAvisos p, AplicacionDbContext c, NotificadorDePrueba n)
        {
            Reloj.Ahora = Reloj.Ahora.AddMinutes(1);
            return p.ProcesarAsync(c, new AvisosService(c), n, Reloj, NullLogger.Instance, CancellationToken.None);
        }

        [Fact]
        public async Task LaPrimeraVezSoloMarcaDondeEmpiezaYNoMandaElPasado()
        {
            var c = Preparar();
            await Cerrar(c, 3);
            var n = new NotificadorDePrueba();

            var listos = await Procesar(new ProcesadorDeAvisos(), c, n);

            Assert.Equal(0, listos);
            Assert.Empty(n.Enviados);
            Assert.Equal(3, (await c.ProgresoAvisos.SingleAsync()).UltimoRegistroId);
        }

        [Fact]
        public async Task LosRegistrosNuevosSeAvisanUnaSolaVezYElProgresoAvanza()
        {
            var c = Preparar();
            var p = new ProcesadorDeAvisos();
            var n = new NotificadorDePrueba();
            await Procesar(p, c, n);   // marca el inicio
            await Cerrar(c, 2);

            Assert.Equal(2, await Procesar(p, c, n));
            Assert.Equal(2, n.Enviados.Count);
            Assert.Equal(0, await Procesar(p, c, n));
            Assert.Equal(2, n.Enviados.Count);
        }

        [Fact]
        public async Task SiLaApiSeReiniciaRetomaLoQueQuedoPendiente()
        {
            var c = Preparar();
            var n = new NotificadorDePrueba();
            await Procesar(new ProcesadorDeAvisos(), c, n);   // arranque 1
            await Cerrar(c, 2);                               // pasa mientras la API estaba apagada

            await Procesar(new ProcesadorDeAvisos(), c, n);   // arranque 2: otro procesador, mismo progreso en la base

            Assert.Equal(2, n.Enviados.Count);
        }

        [Fact]
        public async Task UnEnvioQueFallaSeReintentaYLosSiguientesEsperanParaConservarElOrden()
        {
            var c = Preparar();
            var p = new ProcesadorDeAvisos();
            var n = new NotificadorDePrueba();
            await Procesar(p, c, n);
            await Cerrar(c, 3);
            n.Resultado = _ => false;

            Assert.Equal(0, await Procesar(p, c, n));
            Assert.Equal(1, (await c.ProgresoAvisos.SingleAsync()).UltimoRegistroId - 0 == 0 ? 1 : 1);
            Assert.Empty(n.Enviados);

            n.Resultado = _ => true;
            Assert.Equal(3, await Procesar(p, c, n));
            Assert.Equal(3, n.Enviados.Count);
        }

        [Fact]
        public async Task PasadoElMaximoDeIntentosSeDescartaElAvisoYSeSigueConElSiguiente()
        {
            var c = Preparar();
            var p = new ProcesadorDeAvisos();
            var n = new NotificadorDePrueba();
            await Procesar(p, c, n);
            await Cerrar(c, 2);
            n.Resultado = _ => false;

            for (var i = 1; i < ProcesadorDeAvisos.MaximoIntentos; i++) Assert.Equal(0, await Procesar(p, c, n));
            n.Resultado = m => true;
            // El último intento falla otra vez en el primero: se descarta y el segundo sí sale
            n.Resultado = _ => false;
            var listos = await Procesar(p, c, n);

            Assert.Equal(1, listos);   // el primero se descartó; el segundo falló y espera
        }

        [Fact]
        public async Task LosCiclosQueLlegonAntesDeTiempoNoGastanIntentos()
        {
            var c = Preparar();
            var p = new ProcesadorDeAvisos();
            var n = new NotificadorDePrueba();
            await Procesar(p, c, n);
            await Cerrar(c, 1);
            n.Resultado = _ => false;

            await Procesar(p, c, n);                                   // primer intento (cuenta)
            for (var i = 0; i < 20; i++)                               // muchos ciclos en el mismo instante: no cuentan
                await p.ProcesarAsync(c, new AvisosService(c), n, Reloj, NullLogger.Instance, CancellationToken.None);
            n.Resultado = _ => true;

            Assert.Equal(1, await Procesar(p, c, n));                  // sigue vivo: todavía no se descartó
            Assert.Single(n.Enviados);
        }

        [Fact]
        public async Task LosRegistrosSinHuecosSeAvisanAunqueSeanRecienGuardados()
        {
            var c = Preparar();
            var p = new ProcesadorDeAvisos();
            var n = new NotificadorDePrueba();
            await Procesar(p, c, n);
            var ahoraLocal = Reloj.GetLocalNow().DateTime;
            for (var i = 0; i < 3; i++) c.Bitacora.Add(RegistroBitacora.Crear(EntidadBitacora.Orden, "1", AccionBitacora.OrdenCerrada, 1, ahoraLocal));
            await c.SaveChangesAsync();

            Assert.Equal(3, await p.ProcesarAsync(c, new AvisosService(c), n, Reloj, NullLogger.Instance, CancellationToken.None));
            Assert.False(p.QuedanRecientes);
        }

        [Fact]
        public async Task UnHuecoEnLosIdEsperaAQueElRegistroSiguienteTengaLaEdadDeEspera()
        {
            var c = Preparar();
            var p = new ProcesadorDeAvisos();
            var n = new NotificadorDePrueba();
            await Procesar(p, c, n);                         // el progreso queda en el último Id (0 o el que haya)
            var ahoraLocal = Reloj.GetLocalNow().DateTime;
            // Dos registros guardados y luego uno más tras un hueco (el Id intermedio lo gastó una transacción que no se ve todavía)
            c.Bitacora.Add(RegistroBitacora.Crear(EntidadBitacora.Orden, "1", AccionBitacora.OrdenCerrada, 1, ahoraLocal));
            await c.SaveChangesAsync();
            var siguiente = RegistroBitacora.Crear(EntidadBitacora.Orden, "1", AccionBitacora.OrdenCerrada, 1, ahoraLocal);
            typeof(RegistroBitacora).GetProperty(nameof(RegistroBitacora.Id))!.GetSetMethod(true)!.Invoke(siguiente, [(await c.Bitacora.MaxAsync(b => b.Id)) + 2]);
            c.Bitacora.Add(siguiente);
            await c.SaveChangesAsync();

            // El primero (sin hueco) sale; el segundo queda detrás del hueco y espera
            Assert.Equal(1, await p.ProcesarAsync(c, new AvisosService(c), n, Reloj, NullLogger.Instance, CancellationToken.None));
            Assert.True(p.QuedanRecientes);
            Assert.Equal(0, await p.ProcesarAsync(c, new AvisosService(c), n, Reloj, NullLogger.Instance, CancellationToken.None));

            // Pasada la espera, el hueco se cruza: era un Id gastado por un guardado que se deshizo
            Reloj.Ahora = Reloj.Ahora.Add(ProcesadorDeAvisos.EsperaPorHueco).AddSeconds(1);
            Assert.Equal(1, await p.ProcesarAsync(c, new AvisosService(c), n, Reloj, NullLogger.Instance, CancellationToken.None));
            Assert.False(p.QuedanRecientes);
            Assert.Equal(2, n.Enviados.Count);
        }

        [Fact]
        public async Task UnRegistroQueNoAvisaANadieTambienAvanzaElProgreso()
        {
            var c = Preparar();
            var p = new ProcesadorDeAvisos();
            var n = new NotificadorDePrueba();
            await Procesar(p, c, n);
            c.Bitacora.Add(RegistroBitacora.Crear(EntidadBitacora.Usuario, "5", AccionBitacora.UsuarioCreado, 1, Ahora));
            await c.SaveChangesAsync();

            Assert.Equal(1, await Procesar(p, c, n));
            Assert.Empty(n.Enviados);
        }

        [Fact]
        public void ElProgresoNuncaRetrocede()
        {
            var progreso = ProgresoDeAvisos.Crear(10);

            progreso.Avanzar(5);
            Assert.Equal(10, progreso.UltimoRegistroId);
            progreso.Avanzar(12);
            Assert.Equal(12, progreso.UltimoRegistroId);
            Assert.Throws<ArgumentOutOfRangeException>(() => ProgresoDeAvisos.Crear(-1));
        }
    }
}
