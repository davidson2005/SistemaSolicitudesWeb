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

        public async Task EnviarAsync(MensajeCorreo mensaje, CancellationToken cancellationToken)
        {
            if (!_opciones.Habilitado)
            {
                _logger.LogInformation("Correos apagados: no se envió \"{Asunto}\" a {Destinatarios} destinatario(s).", mensaje.Asunto, mensaje.Destinatarios.Count);
                return;
            }
            if (string.IsNullOrWhiteSpace(_opciones.Servidor) || string.IsNullOrWhiteSpace(_opciones.Remitente))
            {
                _logger.LogError("Correo:Habilitado es true pero falta Correo:Servidor o Correo:Remitente: no se envió \"{Asunto}\".", mensaje.Asunto);
                return;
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
                if (correo.Bcc.Count == 0) return;

                using var cliente = new SmtpClient(_opciones.Servidor, _opciones.Puerto)
                {
                    EnableSsl = _opciones.UsarSsl,
                    Timeout = (int)TiempoMaximo.TotalMilliseconds,
                    Credentials = string.IsNullOrEmpty(_opciones.Usuario) ? null : new NetworkCredential(_opciones.Usuario, _opciones.Contrasena)
                };
                await cliente.SendMailAsync(correo, cancellationToken);
            }
            catch (Exception ex) when (ex is SmtpException or FormatException or InvalidOperationException or OperationCanceledException)
            {
                _logger.LogError(ex, "No se pudo enviar el correo \"{Asunto}\".", mensaje.Asunto);
            }
        }
    }

    // Los Id de los registros de bitácora que hay que avisar. Va en memoria: si la API se reinicia, lo que no se mandó no se manda
    // (los avisos son una ayuda; la bitácora conserva todo). Si se llena, descarta lo más viejo
    public class ColaDeAvisos
    {
        private readonly Channel<int> _canal = Channel.CreateBounded<int>(new BoundedChannelOptions(1000) { FullMode = BoundedChannelFullMode.DropOldest, SingleReader = true });

        // DropWrite: si se llena (alguien inunda la recuperación), lo nuevo se descarta y los correos ya encolados no se pierden
        // Correos que ya vienen armados (recuperación de contraseña): no salen de la bitácora porque llevan datos que no se guardan
        private readonly Channel<MensajeCorreo> _mensajes = Channel.CreateBounded<MensajeCorreo>(new BoundedChannelOptions(200) { FullMode = BoundedChannelFullMode.DropWrite, SingleReader = true });

        public void Encolar(int registroBitacoraId) => _canal.Writer.TryWrite(registroBitacoraId);
        public void EncolarMensaje(MensajeCorreo mensaje) => _mensajes.Writer.TryWrite(mensaje);
        public ChannelReader<MensajeCorreo> Mensajes => _mensajes.Reader;
        public ChannelReader<int> Lector => _canal.Reader;
    }

    // Anota los registros de bitácora que se agregan en un guardado y, cuando el guardado salió bien, los pasa a la cola. Los servicios
    // no saben de correos: todo lo que ya se registra en la bitácora puede avisar
    public class AvisosDeBitacoraInterceptor : SaveChangesInterceptor
    {
        private readonly ColaDeAvisos _cola;
        private readonly ConditionalWeakTable<DbContext, List<RegistroBitacora>> _pendientes = new();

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
            Encolar(eventData.Context);
            return base.SavedChangesAsync(eventData, result, cancellationToken);
        }

        public override int SavedChanges(SaveChangesCompletedEventData eventData, int result)
        {
            Encolar(eventData.Context);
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
            var nuevos = contexto.ChangeTracker.Entries<RegistroBitacora>().Where(e => e.State == EntityState.Added).Select(e => e.Entity).ToList();
            if (nuevos.Count > 0) _pendientes.AddOrUpdate(contexto, nuevos);
            else _pendientes.Remove(contexto);
        }

        private void Encolar(DbContext? contexto)
        {
            if (contexto is null || !_pendientes.TryGetValue(contexto, out var registros)) return;
            _pendientes.Remove(contexto);
            foreach (var registro in registros.Where(r => r.Id > 0)) _cola.Encolar(registro.Id);
        }
    }

    // Saca de la cola, arma los correos con IAvisosService y los manda. Espera un momento antes de armar cada uno: si el guardado iba
    // dentro de una transacción, ya se confirmó (y si no se confirmó, el registro no existe y no se avisa)
    public class AvisosHostedService : BackgroundService
    {
        private static readonly TimeSpan EsperaAntesDeAvisar = TimeSpan.FromSeconds(2);

        private readonly ColaDeAvisos _cola;
        private readonly IServiceScopeFactory _alcances;
        private readonly INotificadorCorreo _notificador;
        private readonly ILogger<AvisosHostedService> _logger;

        public AvisosHostedService(ColaDeAvisos cola, IServiceScopeFactory alcances, INotificadorCorreo notificador, ILogger<AvisosHostedService> logger)
        {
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

        // Avisos que salen de la bitácora: una espera por tanda (al llegar el primero se deja pasar un momento y luego se vacía lo que haya)
        private async Task ProcesarAvisosAsync(CancellationToken stoppingToken)
        {
            while (await _cola.Lector.WaitToReadAsync(stoppingToken))
            {
                await Task.Delay(EsperaAntesDeAvisar, stoppingToken);
                while (_cola.Lector.TryRead(out var id))
                {
                    try
                    {
                        await using var alcance = _alcances.CreateAsyncScope();
                        var mensajes = await alcance.ServiceProvider.GetRequiredService<IAvisosService>().ConstruirAsync(id, stoppingToken);
                        foreach (var mensaje in mensajes) await _notificador.EnviarAsync(mensaje, stoppingToken);
                    }
                    catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                    {
                        return;
                    }
                    catch (Exception ex)
                    {
                        // Un aviso que falla no debe detener los demás
                        _logger.LogError(ex, "No se pudo armar o enviar el aviso del registro de bitácora {Id}.", id);
                    }
                }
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
