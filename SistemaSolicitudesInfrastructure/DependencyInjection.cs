using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using SistemaSolicitudesApplication.Auth;
using SistemaSolicitudesApplication.Common.Interfaces;
using SistemaSolicitudesInfrastructure.Archivos;
using SistemaSolicitudesInfrastructure.Auth;
using SistemaSolicitudesInfrastructure.Data;
using SistemaSolicitudesInfrastructure.Reportes;

namespace SistemaSolicitudesInfrastructure
{
    public static class DependencyInjection
    {
        // Base de datos (SQL Server), tareas de arranque, generación de JWT y hash de contraseñas
        public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
        {
            services.AddDbContext<AplicacionDbContext>(options =>
                options.UseSqlServer(configuration.GetConnectionString("DefaultConnection")));
            services.AddScoped<IAplicacionDbContext>(sp => sp.GetRequiredService<AplicacionDbContext>());
            services.AddScoped<IPurgaBitacora>(sp => sp.GetRequiredService<AplicacionDbContext>());
            services.TryAddSingleton(TimeProvider.System);
            services.AddScoped<ITokenService, TokenService>();
            services.AddSingleton<IContrasenaHasher, ContrasenaHasher>();
            services.AddSingleton<IAlmacenEvidencias, AlmacenEvidenciasEnDisco>();
            services.AddSingleton<IGeneradorPdfOrden, GeneradorPdfOrden>();

            // Calentamiento de la conexión y contraseñas a hash al arrancar
            services.AddHostedService<InicioBaseDatosHostedService>();

            return services;
        }
    }
}
