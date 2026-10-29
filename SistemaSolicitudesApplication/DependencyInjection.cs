using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using SistemaSolicitudesApplication.Auth;
using SistemaSolicitudesApplication.Busqueda;
using SistemaSolicitudesApplication.Catalogos;
using SistemaSolicitudesApplication.Dashboard;
using SistemaSolicitudesApplication.Solicitudes;
using SistemaSolicitudesCore.Entidades;

namespace SistemaSolicitudesApplication
{
    public static class DependencyInjection
    {
        // Lógica de negocio: los controladores solo reciben la petición y llaman a estos servicios
        public static IServiceCollection AddApplication(this IServiceCollection services)
        {
            services.AddScoped<ISolicitudService, SolicitudService>();
            services.AddScoped<IDashboardService, DashboardService>();
            services.AddScoped<IBusquedaService, BusquedaService>();
            services.AddScoped<ICatalogoService, CatalogoService>();
            services.AddScoped<IAuthService, AuthService>();
            services.AddScoped<IPasswordHasher<Usuario>, PasswordHasher<Usuario>>();

            // Bloqueo temporal por intentos fallidos de login (contadores en memoria, compartidos por toda la API)
            services.AddMemoryCache();
            services.AddSingleton<IIntentosLoginService, IntentosLoginService>();

            return services;
        }
    }
}
