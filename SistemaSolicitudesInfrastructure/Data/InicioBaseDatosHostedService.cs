using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using SistemaSolicitudesApplication.Auth;
using SistemaSolicitudesApplication.Common.Interfaces;

namespace SistemaSolicitudesInfrastructure.Data
{
    // Tareas de base de datos al arrancar la API. Corre antes de que el servidor acepte peticiones
    public class InicioBaseDatosHostedService : IHostedService
    {
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly ILogger<InicioBaseDatosHostedService> _logger;

        public InicioBaseDatosHostedService(IServiceScopeFactory scopeFactory, ILogger<InicioBaseDatosHostedService> logger)
        {
            _scopeFactory = scopeFactory;
            _logger = logger;
        }

        public async Task StartAsync(CancellationToken cancellationToken)
        {
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<IAplicacionDbContext>();

            await CalentarConexionAsync(db, cancellationToken);
            await HashearContrasenasAsync(db, scope.ServiceProvider.GetRequiredService<IContrasenaHasher>());
        }

        public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

        // Construye el modelo de EF y abre la primera conexión a SQL Server al arrancar,
        // para que ese costo no lo pague el primer login (que el navegador cuenta dentro del LCP del dashboard)
        private async Task CalentarConexionAsync(IAplicacionDbContext db, CancellationToken cancellationToken)
        {
            try
            {
                await db.Usuarios.Select(u => u.Rol!.RolNombre).FirstOrDefaultAsync(cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "No se pudo calentar la conexión a la base de datos al iniciar.");
            }
        }

        // Contraseñas en texto plano -> hash (solo cambia las que aún no lo son)
        private async Task HashearContrasenasAsync(IAplicacionDbContext db, IContrasenaHasher hasher)
        {
            try
            {
                var convertidos = await ContrasenaMigracion.ConvertirTextoPlanoAsync(db, hasher);
                if (convertidos > 0)
                    _logger.LogInformation("Se convirtieron {Cantidad} contraseñas a hash.", convertidos);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "No se pudieron convertir las contraseñas a hash.");
            }
        }
    }
}
