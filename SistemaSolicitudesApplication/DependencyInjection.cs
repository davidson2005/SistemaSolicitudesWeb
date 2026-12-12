using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using SistemaSolicitudesApplication.Areas;
using SistemaSolicitudesApplication.Auditoria;
using SistemaSolicitudesApplication.Auth;
using SistemaSolicitudesApplication.Avisos;
using SistemaSolicitudesApplication.Busqueda;
using SistemaSolicitudesApplication.Catalogos;
using SistemaSolicitudesApplication.Dashboard;
using SistemaSolicitudesApplication.Inventario;
using SistemaSolicitudesApplication.Ordenes;
using SistemaSolicitudesApplication.Reportes;
using SistemaSolicitudesApplication.Solicitudes;
using SistemaSolicitudesApplication.Usuarios;

namespace SistemaSolicitudesApplication
{
    public static class DependencyInjection
    {
        // Lógica de negocio: los controladores solo reciben la petición y llaman a estos servicios
        public static IServiceCollection AddApplication(this IServiceCollection services)
        {
            // Reloj del sistema; las pruebas usan uno falso para fijar la fecha
            services.TryAddSingleton(TimeProvider.System);

            services.AddScoped<ISolicitudService, SolicitudService>();
            services.AddScoped<IDashboardService, DashboardService>();
            services.AddScoped<IBusquedaService, BusquedaService>();
            services.AddScoped<IOrdenService, OrdenService>();
            services.AddScoped<ICompraService, CompraService>();
            services.AddScoped<IDictamenService, DictamenService>();
            services.AddScoped<IEjecucionService, EjecucionService>();
            services.AddScoped<IAutorizacionService, AutorizacionService>();
            services.AddScoped<ICierreService, CierreService>();
            services.AddScoped<IOrdenPdfService, OrdenPdfService>();
            services.AddScoped<IBitacoraService, BitacoraService>();
            services.AddScoped<ICatalogoService, CatalogoService>();
            services.AddScoped<ICatalogoAdminService, CatalogoAdminService>();
            services.AddScoped<IAreaService, AreaService>();
            services.AddScoped<IAuthService, AuthService>();
            services.AddScoped<IUsuarioService, UsuarioService>();
            services.AddScoped<IHerramientaService, HerramientaService>();
            services.AddScoped<IMaterialService, MaterialService>();
            services.AddScoped<IPrestamoService, PrestamoService>();
            services.AddScoped<IReporteService, ReporteService>();
            services.AddScoped<IAvisosService, AvisosService>();
            services.AddScoped<IRecuperacionService, RecuperacionService>();

            // Bloqueo temporal por intentos fallidos de login (contadores en memoria, compartidos por toda la API)
            services.AddMemoryCache();
            services.AddSingleton<IIntentosLoginService, IntentosLoginService>();

            return services;
        }
    }
}
