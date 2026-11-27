using System.Net;
using System.Net.Mail;
using System.Runtime.CompilerServices;
using System.Threading.Channels;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SistemaSolicitudesApplication.Avisos;
using SistemaSolicitudesCore.Entidades.Auditoria;
using SistemaSolicitudesInfrastructure.Data;

namespace SistemaSolicitudesInfrastructure.Correo
{
    // Sección "Correo" de appsettings. Apagado por omisión: sin una cuenta SMTP institucional los avisos solo se anotan en el log
    public class OpcionesCorreo
    {
        public bool Habilitado { get; set; }
        public string Servidor { get; set; } = string.Empty;
        public int Puerto { get; set; } = 587;
        public bool UsarSsl { get; set; } = true;
        public string Usuario { get; set; } = string.Empty;
        public string Contrasena { get; set; } = string.Empty;
        public string Remitente { get; set; } = string.Empty;
        public string NombreRemitente { get; set; } = "Sistema de solicitudes";

        // Plantilla del enlace de "olvidé mi contraseña", con {token}. Va en el fragmento (#) para que el token no llegue al servidor web ni a sus logs.
        // Ejemplo: https://solicitudes.itcampeche.edu.mx/Login/Restablecer#token={token}
        public string UrlRestablecer { get; set; } = string.Empty;

        // Tope global de correos "armados" (recuperación de contraseña y avisos de seguridad) por hora, vengan de quien vengan: aunque alguien
        // pida enlaces para muchas cuentas desde muchas IPs, el servidor SMTP no se satura ni la institución queda marcada como spam.
        // Al pasarse, los correos se descartan (y se anota en el log) hasta que pase la hora
        public int MaximoPorHora { get; set; } = 100;
    }

    // La cola de correos salientes y los datos de configuración que Application necesita: ver ICorreoSaliente
    public class CorreoSaliente : SistemaSolicitudesApplication.Auth.ICorreoSaliente
    {
        private static readonly TimeSpan Ventana = TimeSpan.FromHours(1);

        private readonly ColaDeAvisos _cola;
        private readonly OpcionesCorreo _opciones;
        private readonly TimeProvider _reloj;
        private readonly ILogger<CorreoSaliente> _logger;
        private readonly object _candado = new();
        private readonly Queue<DateTimeOffset> _recientes = new();

        public CorreoSaliente(ColaDeAvisos cola, IOptions<OpcionesCorreo> opciones, TimeProvider reloj, ILogger<CorreoSaliente> logger)
        {
            _cola = cola;
            _opciones = opciones.Value;
            _reloj = reloj;
            _logger = logger;
        }

        public bool Habilitado => _opciones.Habilitado;
        public string? UrlRestablecer => string.IsNullOrWhiteSpace(_opciones.UrlRestablecer) ? null : _opciones.UrlRestablecer;
        public void Encolar(MensajeCorreo mensaje)
        {
            lock (_candado)
            {
                var ahora = _reloj.GetUtcNow();
                while (_recientes.Count > 0 && ahora - _recientes.Peek() >= Ventana) _recientes.Dequeue();
                if (_opciones.MaximoPorHora > 0 && _recientes.Count >= _opciones.MaximoPorHora)
                {
                    _logger.LogWarning("Se llegó al tope de {Maximo} correos por hora: se descartó \"{Asunto}\".", _opciones.MaximoPorHora, mensaje.Asunto);
                    return;
                }
                _recientes.Enqueue(ahora);
            }
            _cola.EncolarMensaje(mensaje);
        }
    }

    // Envío por SMTP. Un fallo se registra y no se reintenta: el aviso es una ayuda, la fuente de verdad es la bitácora
    public class NotificadorCorreo : INotificadorCorreo
    {
        private static readonly TimeSpan TiempoMaximo = TimeSpan.FromSeconds(20);

        private readonly OpcionesCorreo _opciones;
        private readonly ILogger<NotificadorCorreo> _logger;

        public NotificadorCorreo(IOptions<OpcionesCorreo> opciones, ILogger<NotificadorCorreo> logger)
        {
            _opciones = opciones.Value;
            _logger = logger;
        }

        public async Task<bool> EnviarAsync(MensajeCorreo mensaje, CancellationToken cancellationToken)
        {
            if (!_opciones.Habilitado)
            {
                _logger.LogInformation("Correos apagados: no se envió \"{Asunto}\" a {Destinatarios} destinatario(s).", mensaje.Asunto, mensaje.Destinatarios.Count);
                return true;
            }
            if (string.IsNullOrWhiteSpace(_opciones.Servidor) || string.IsNullOrWhiteSpace(_opciones.Remitente))
            {
                _logger.LogError("Correo:Habilitado es true pero falta Correo:Servidor o Correo:Remitente: no se envió \"{Asunto}\".", mensaje.Asunto);
                return true;   // no hay nada que reintentar: falta configurar
            }

            try
            {
                using var correo = new MailMessage { From = new MailAddress(_opciones.Remitente, _opciones.NombreRemitente), Subject = mensaje.Asunto, Body = mensaje.Cuerpo };
                // Con copia oculta: nadie ve las direcciones de los demás destinatarios
                foreach (var destinatario in mensaje.Destinatarios)
                {
                    if (MailAddress.TryCreate(destinatario, out var direccion)) correo.Bcc.Add(direccion);
                    else _logger.LogWarning("Se omitió un destinatario con una dirección de correo no válida en \"{Asunto}\".", mensaje.Asunto);
                }
                if (correo.Bcc.Count == 0) return true;

                using var cliente = new SmtpClient(_opciones.Servidor, _opciones.Puerto)
                {
                    EnableSsl = _opciones.UsarSsl,
                    Timeout = (int)TiempoMaximo.TotalMilliseconds,
                    Credentials = string.IsNullOrEmpty(_opciones.Usuario) ? null : new NetworkCredential(_opciones.Usuario, _opciones.Contrasena)
                };
                await cliente.SendMailAsync(correo, cancellationToken);
                return true;
            }
            catch (Exception ex) when (ex is SmtpException or FormatException or InvalidOperationException or OperationCanceledException)
            {
                _logger.LogError(ex, "No se pudo enviar el correo \"{Asunto}\".", mensaje.Asunto);
                return false;
            }
        }
    }

    // Correos ya armados (recuperación de contraseña) y la señal para que el servicio de avisos revise la bitácora sin esperar. Los correos armados
    // van en memoria A PROPÓSITO: llevan el enlace con el token, y guardarlo en la base echaría a perder que solo se guarde su huella
    // (si la API se reinicia, la persona pide otro enlace). Los avisos que salen de la bitácora sí sobreviven a un reinicio: ver ProcesadorDeAvisos
    public class ColaDeAvisos
    {
        // DropWrite: si se llena (alguien inunda la recuperación), lo nuevo se descarta y los correos ya encolados no se pierden
        private readonly Channel<MensajeCorreo> _mensajes = Channel.CreateBounded<MensajeCorreo>(new BoundedChannelOptions(200) { FullMode = BoundedChannelFullMode.DropWrite, SingleReader = true });
        private readonly SemaphoreSlim _senal = new(0, 1);

        public void EncolarMensaje(MensajeCorreo mensaje) => _mensajes.Writer.TryWrite(mensaje);
        public ChannelReader<MensajeCorreo> Mensajes => _mensajes.Reader;

        // Hay registros nuevos en la bitácora: que el servicio los revise ya
        public void Despertar()
        {
            try { _senal.Release(); }
            catch (SemaphoreFullException) { /* ya estaba avisado */ }
        }

        // Espera la señal o, si no llega, el tiempo dado (así también se reintentan los envíos que fallaron). true = llegó la señal
        public Task<bool> EsperarAsync(TimeSpan maximo, CancellationToken cancellationToken) => _senal.WaitAsync(maximo, cancellationToken);
    }

    // Avisa al servicio de avisos cuando se guardan registros nuevos de bitácora. Los servicios no saben de correos: todo lo que ya se
    // registra en la bitácora puede avisar
    public class AvisosDeBitacoraInterceptor : SaveChangesInterceptor
    {
        private readonly ColaDeAvisos _cola;
        private readonly ConditionalWeakTable<DbContext, object> _pendientes = new();

        public AvisosDeBitacoraInterceptor(ColaDeAvisos cola)
        {
            _cola = cola;
        }

        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            Anotar(eventData.Context);
            return base.SavingChangesAsync(eventData, result, cancellationToken);
        }

        public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
        {
            Anotar(eventData.Context);
            return base.SavingChanges(eventData, result);
        }

        public override ValueTask<int> SavedChangesAsync(SaveChangesCompletedEventData eventData, int result, CancellationToken cancellationToken = default)
        {
            Despertar(eventData.Context);
            return base.SavedChangesAsync(eventData, result, cancellationToken);
        }

        public override int SavedChanges(SaveChangesCompletedEventData eventData, int result)
        {
            Despertar(eventData.Context);
            return base.SavedChanges(eventData, result);
        }

        public override Task SaveChangesFailedAsync(DbContextErrorEventData eventData, CancellationToken cancellationToken = default)
        {
            if (eventData.Context is { } contexto) _pendientes.Remove(contexto);
            return base.SaveChangesFailedAsync(eventData, cancellationToken);
        }

        private void Anotar(DbContext? contexto)
        {
            if (contexto is null) return;
            if (contexto.ChangeTracker.Entries<RegistroBitacora>().Any(e => e.State == EntityState.Added)) _pendientes.AddOrUpdate(contexto, new object());
            else _pendientes.Remove(contexto);
        }

        private void Despertar(DbContext? contexto)
        {
            if (contexto is null || !_pendientes.TryGetValue(contexto, out _)) return;
            _pendientes.Remove(contexto);
            _cola.Despertar();
        }
    }

    // Manda los avisos de los registros de bitácora que todavía no se avisan. El progreso (hasta qué registro) se guarda en la base: si la API se
    // reinicia o el servidor SMTP está caído, nada se pierde; retoma desde ahí. Un envío que falla se reintenta hasta MaximoIntentos veces
    // (mientras tanto los siguientes esperan, para conservar el orden); pasado el máximo se descarta y queda en el log. Solo lo ve
    // quien lee las filas ya confirmadas: no avisa de algo que se deshizo
    public class ProcesadorDeAvisos
    {
        public const int MaximoIntentos = 5;
        private const int Lote = 100;

        // Un intento fallido cuenta cada EsperaEntreIntentos como máximo: los guardados de la API despiertan al servicio a cada rato y sin esto
        // los 5 intentos se gastarían en segundos durante un corte corto del servidor SMTP
        public static readonly TimeSpan EsperaEntreIntentos = TimeSpan.FromSeconds(20);

        // Un hueco en los Id (falta el 10 y ya existe el 11) puede ser una transacción que todavía no confirma (con READ_COMMITTED_SNAPSHOT, que la
        // base local tiene encendido, una lectura no la espera) o un Id gastado por un guardado que se deshizo (también pasa cuando SQL Server
        // se reinicia). El progreso no pasa de un hueco hasta que el registro que le sigue tenga esta edad: más que el tiempo máximo de una
        // instrucción (30 s), así que una transacción viva ya habría confirmado o fallado. Sin huecos no hay espera
        public static readonly TimeSpan EsperaPorHueco = TimeSpan.FromMinutes(2);

        private readonly Dictionary<int, (int Intentos, DateTimeOffset Ultimo)> _intentos = new();

        // Se detuvo en un hueco de Id: conviene volver a revisar cuando se cumpla la espera
        public bool QuedanRecientes { get; private set; }

        // Devuelve cuántos registros dejó listos (avisados o descartados). La primera vez solo marca dónde empieza: no manda el pasado.
        // Con SQL Server toma un candado de aplicación: si hay dos procesos de la API (por ejemplo un reciclaje de IIS que se traslapa),
        // solo uno avisa a la vez y no salen correos repetidos
        public async Task<int> ProcesarAsync(AplicacionDbContext contexto, IAvisosService avisos, INotificadorCorreo notificador, TimeProvider reloj, ILogger logger, CancellationToken cancellationToken)
        {
            if (!contexto.Database.IsRelational())
                return await ProcesarSinCandadoAsync(contexto, avisos, notificador, reloj, logger, cancellationToken);

            await using var transaccion = await contexto.Database.BeginTransactionAsync(cancellationToken);
            var candado = (await contexto.Database.SqlQueryRaw<int>(
                "DECLARE @r int; EXEC @r = sp_getapplock @Resource = N'AvisosCorreo', @LockMode = N'Exclusive', @LockOwner = N'Transaction', @LockTimeout = 0; SELECT @r AS Value")
                .ToListAsync(cancellationToken)).Single();
            if (candado < 0)
                return 0;   // otro proceso está avisando
            var listos = await ProcesarSinCandadoAsync(contexto, avisos, notificador, reloj, logger, cancellationToken);
            await transaccion.CommitAsync(cancellationToken);
            return listos;
        }

        private async Task<int> ProcesarSinCandadoAsync(AplicacionDbContext contexto, IAvisosService avisos, INotificadorCorreo notificador, TimeProvider reloj, ILogger logger, CancellationToken cancellationToken)
        {
            var progreso = await contexto.ProgresoAvisos.FirstOrDefaultAsync(p => p.Id == ProgresoDeAvisos.IdUnico, cancellationToken);
            if (progreso is null)
            {
                var ultimo = await contexto.Bitacora.MaxAsync(b => (int?)b.Id, cancellationToken) ?? 0;
                contexto.ProgresoAvisos.Add(ProgresoDeAvisos.Crear(ultimo));
                await contexto.SaveChangesAsync(cancellationToken);
                return 0;
            }

            var registros = await contexto.Bitacora.AsNoTracking().Where(b => b.Id > progreso.UltimoRegistroId).OrderBy(b => b.Id)
                .Select(b => new { b.Id, b.Fecha }).Take(Lote).ToListAsync(cancellationToken);
            var limite = reloj.GetLocalNow().DateTime - EsperaPorHueco;   // la bitácora guarda la hora local del servidor
            QuedanRecientes = false;
            var listos = 0;
            var esperado = progreso.UltimoRegistroId + 1;
            foreach (var registro in registros)
            {
                var id = registro.Id;
                // Un hueco solo se cruza cuando el registro que le sigue ya tiene la edad de espera; los demás esperan en orden
                if (id != esperado && registro.Fecha > limite)
                {
                    QuedanRecientes = true;
                    break;
                }
                esperado = id + 1;
                var enviado = true;
                try
                {
                    foreach (var mensaje in await avisos.ConstruirAsync(id, cancellationToken))
                        enviado &= await notificador.EnviarAsync(mensaje, cancellationToken);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    logger.LogError(ex, "No se pudo armar el aviso del registro de bitácora {Id}.", id);
                    enviado = false;
                }

                if (!enviado)
                {
                    var ahora = reloj.GetUtcNow();
                    var (intentos, ultimo) = _intentos.GetValueOrDefault(id);
                    // Un ciclo que llegó antes de tiempo no gasta un intento
                    if (intentos > 0 && ahora - ultimo < EsperaEntreIntentos)
                        break;
                    _intentos[id] = (intentos + 1, ahora);
                    if (intentos + 1 < MaximoIntentos)
                        break;   // se reintenta en el siguiente ciclo; los demás esperan para no mandarse fuera de orden
                    logger.LogError("Se descartó el aviso del registro de bitácora {Id} después de {Intentos} intentos.", id, MaximoIntentos);
                }

                _intentos.Remove(id);
                progreso.Avanzar(id);
                await contexto.SaveChangesAsync(cancellationToken);
                listos++;
            }
            return listos;
        }
    }

    // Revisa la bitácora cuando hay registros nuevos (o cada 30 s, para reintentar) y manda los correos ya armados de la cola
    public class AvisosHostedService : BackgroundService
    {
        private static readonly TimeSpan EsperaAntesDeAvisar = TimeSpan.FromSeconds(2);
        private static readonly TimeSpan Revision = TimeSpan.FromSeconds(30);

        private readonly ColaDeAvisos _cola;
        private readonly IServiceScopeFactory _alcances;
        private readonly INotificadorCorreo _notificador;
        private readonly ProcesadorDeAvisos _procesador = new();
        private readonly TimeProvider _reloj;
        private readonly ILogger<AvisosHostedService> _logger;

        public AvisosHostedService(ColaDeAvisos cola, IServiceScopeFactory alcances, INotificadorCorreo notificador, TimeProvider reloj, ILogger<AvisosHostedService> logger)
        {
            _reloj = reloj;
            _cola = cola;
            _alcances = alcances;
            _notificador = notificador;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            try
            {
                await Task.WhenAll(ProcesarAvisosAsync(stoppingToken), ProcesarMensajesAsync(stoppingToken));
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                // La API se está apagando
            }
        }

        private async Task ProcesarAvisosAsync(CancellationToken stoppingToken)
        {
            var hayQueEsperar = false;
            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    // Un momento para que termine la transacción que escribió el registro
                    if (hayQueEsperar) await Task.Delay(EsperaAntesDeAvisar, stoppingToken);
                    await using var alcance = _alcances.CreateAsyncScope();
                    await _procesador.ProcesarAsync(alcance.ServiceProvider.GetRequiredService<AplicacionDbContext>(), alcance.ServiceProvider.GetRequiredService<IAvisosService>(),
                        _notificador, _reloj, _logger, stoppingToken);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    return;
                }
                catch (Exception ex)
                {
                    // Si la base no responde, se reintenta en el siguiente ciclo
                    _logger.LogError(ex, "No se pudieron procesar los avisos pendientes.");
                }

                try { hayQueEsperar = await _cola.EsperarAsync(Revision, stoppingToken); }
                catch (OperationCanceledException) { return; }
            }
        }

        // Correos ya armados (recuperación de contraseña): salen enseguida
        private async Task ProcesarMensajesAsync(CancellationToken stoppingToken)
        {
            await foreach (var mensaje in _cola.Mensajes.ReadAllAsync(stoppingToken))
            {
                try
                {
                    await _notificador.EnviarAsync(mensaje, stoppingToken);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    return;
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "No se pudo enviar un correo.");
                }
            }
        }
    }
}
