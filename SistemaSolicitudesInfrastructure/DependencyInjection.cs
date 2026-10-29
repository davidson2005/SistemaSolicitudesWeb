using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SistemaSolicitudesApplication.Auth;
using SistemaSolicitudesApplication.Common.Interfaces;
using SistemaSolicitudesInfrastructure.Auth;
using SistemaSolicitudesInfrastructure.Data;

namespace SistemaSolicitudesInfrastructure
{
    public static class DependencyInjection
    {
        // Base de datos (SQL Server) y generación de JWT
        public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
        {
            services.AddDbContext<AplicacionDbContext>(options =>
                options.UseSqlServer(configuration.GetConnectionString("DefaultConnection")));
            services.AddScoped<IAplicacionDbContext>(sp => sp.GetRequiredService<AplicacionDbContext>());
            services.AddScoped<ITokenService, TokenService>();

            return services;
        }
    }
}
