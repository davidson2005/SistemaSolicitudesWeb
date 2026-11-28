using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using SistemaSolicitudesApplication.Auth;
using SistemaSolicitudesApplication.Avisos;
using SistemaSolicitudesApplication.Common.Interfaces;
using SistemaSolicitudesInfrastructure.Archivos;
using SistemaSolicitudesInfrastructure.Auth;
using SistemaSolicitudesInfrastructure.Correo;
using SistemaSolicitudesInfrastructure.Data;
using SistemaSolicitudesInfrastructure.Reportes;

namespace SistemaSolicitudesInfrastructure
{
    public static class DependencyInjection
    {
        // Base de datos (SQL Server), tareas de arranque, generación de JWT y hash de contraseñas
        public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
        {
            // Avisos por correo (RF-018): el interceptor anota lo que se guarda en la bitácora y un servicio en segundo plano lo envía
            services.AddSingleton<ColaDeAvisos>();
            services.AddSingleton<AvisosDeBitacoraInterceptor>();
            services.Configure<OpcionesCorreo>(configuration.GetSection("Correo"));
            services.AddSingleton<INotificadorCorreo, NotificadorCorreo>();
            services.AddSingleton<ICorreoSaliente, CorreoSaliente>();
            services.AddSingleton<IGeneradorTokenRecuperacion, GeneradorTokenRecuperacion>();
            services.AddHostedService<AvisosHostedService>();
            services.AddHostedService<PurgaDeRecuperacionesHostedService>();

            services.AddDbContext<AplicacionDbContext>((proveedor, options) =>
                options.UseSqlServer(configuration.GetConnectionString("DefaultConnection"))
                    .AddInterceptors(proveedor.GetRequiredService<AvisosDeBitacoraInterceptor>()));
            services.AddScoped<IAplicacionDbContext>(sp => sp.GetRequiredService<AplicacionDbContext>());
            services.AddScoped<IPurgaBitacora>(sp => sp.GetRequiredService<AplicacionDbContext>());
            services.TryAddSingleton(TimeProvider.System);
            services.AddScoped<ITokenService, TokenService>();
            services.AddSingleton<IContrasenaHasher, ContrasenaHasher>();
            services.AddSingleton<IAlmacenEvidencias, AlmacenEvidenciasEnDisco>();
            services.AddSingleton<IGeneradorPdfOrden, GeneradorPdfOrden>();
            services.AddSingleton<IGeneradorPdfReporte, GeneradorPdfReporte>();

            // Calentamiento de la conexión y contraseñas a hash al arrancar
            services.AddHostedService<InicioBaseDatosHostedService>();

            return services;
        }
    }
}
