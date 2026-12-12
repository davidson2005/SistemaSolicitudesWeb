using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using SistemaSolicitudesInfrastructure.Data;

namespace SistemaSolicitudesInfrastructure.Correo
{
    // Los enlaces de "olvidé mi contraseña" (usados, vencidos o invalidados) no sirven de nada pasado un día: la bitácora ya guarda quién
    // recuperó su contraseña y cuándo. Se borran para que la tabla no crezca con cada petición, venga de quien venga
    public static class PurgaDeRecuperaciones
    {
        public static readonly TimeSpan Retencion = TimeSpan.FromDays(1);
        private const int Lote = 500;

        // Devuelve cuántas filas borró. Por lotes: una purga grande no bloquea la tabla
        public static async Task<int> PurgarAsync(AplicacionDbContext contexto, DateTime ahoraUtc, CancellationToken cancellationToken = default)
        {
            var limite = ahoraUtc - Retencion;
            var total = 0;
            while (true)
            {
                var lote = await contexto.RestablecimientosContrasena.Where(r => r.VenceEn < limite).OrderBy(r => r.Id).Take(Lote).ToListAsync(cancellationToken);
                if (lote.Count == 0) return total;
                contexto.RestablecimientosContrasena.RemoveRange(lote);
                await contexto.SaveChangesAsync(cancellationToken);
                total += lote.Count;
                if (lote.Count < Lote) return total;
            }
        }
    }

    // Corre al arrancar y luego cada hora
    public class PurgaDeRecuperacionesHostedService : BackgroundService
    {
        private static readonly TimeSpan Intervalo = TimeSpan.FromHours(1);

        private readonly IServiceScopeFactory _alcances;
        private readonly TimeProvider _reloj;
        private readonly ILogger<PurgaDeRecuperacionesHostedService> _logger;

        public PurgaDeRecuperacionesHostedService(IServiceScopeFactory alcances, TimeProvider reloj, ILogger<PurgaDeRecuperacionesHostedService> logger)
        {
            _alcances = alcances;
            _reloj = reloj;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            using var temporizador = new PeriodicTimer(Intervalo);
            do
            {
                try
                {
                    await using var alcance = _alcances.CreateAsyncScope();
                    var borradas = await PurgaDeRecuperaciones.PurgarAsync(alcance.ServiceProvider.GetRequiredService<AplicacionDbContext>(), _reloj.GetUtcNow().UtcDateTime, stoppingToken);
                    if (borradas > 0) _logger.LogInformation("Se borraron {Filas} enlace(s) de recuperación de contraseña vencidos.", borradas);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    return;
                }
                catch (Exception ex)
                {
                    // Si la base no responde, se reintenta en la siguiente hora
                    _logger.LogError(ex, "No se pudo purgar los enlaces de recuperación vencidos.");
                }
            }
            while (await SiguienteAsync(temporizador, stoppingToken));
        }

        private static async Task<bool> SiguienteAsync(PeriodicTimer temporizador, CancellationToken cancellationToken)
        {
            try { return await temporizador.WaitForNextTickAsync(cancellationToken); }
            catch (OperationCanceledException) { return false; }
        }
    }
}
