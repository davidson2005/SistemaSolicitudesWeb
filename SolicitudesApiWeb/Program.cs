using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Scalar.AspNetCore;
using SistemaSolicitudesApplication;
using SistemaSolicitudesApplication.Auth;
using SistemaSolicitudesApplication.Common.Interfaces;
using SistemaSolicitudesCore.Entidades;
using SistemaSolicitudesInfrastructure;
using System.Text;
using System.Threading.RateLimiting;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.

builder.Services.AddControllers()
    // Los errores de [Required], [Range], etc. salen con el mismo formato { mensaje } que los servicios,
    // así la Web los muestra en lugar de un error genérico
    .ConfigureApiBehaviorOptions(o => o.InvalidModelStateResponseFactory = contexto =>
        new BadRequestObjectResult(new
        {
            mensaje = contexto.ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage)
                .FirstOrDefault(m => !string.IsNullOrEmpty(m)) ?? "Los datos enviados no son válidos."
        }));

// Casos de uso (Application) y base de datos + JWT (Infrastructure)
builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);

// Límite de peticiones al login por IP. Las peticiones de la Web llegan todas desde la IP del servidor
// de la Web, por eso este límite es más holgado; el límite por usuario final lo pone la Web.
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("login", contexto => RateLimitPartition.GetFixedWindowLimiter(
        contexto.Connection.RemoteIpAddress?.ToString() ?? "desconocida",
        _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = 30,
            Window = TimeSpan.FromMinutes(1),
            QueueLimit = 0
        }));
    options.OnRejected = async (contexto, cancelacion) =>
    {
        await contexto.HttpContext.Response.WriteAsJsonAsync(
            new { mensaje = "Demasiadas peticiones de inicio de sesión. Espera un minuto e intenta de nuevo." },
            cancelacion);
    };
});

// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi();

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = builder.Configuration["jwt:issuer"],
            ValidAudience = builder.Configuration["jwt:audience"],
            IssuerSigningKey = new SymmetricSecurityKey(
                Encoding.UTF8.GetBytes(builder.Configuration["jwt:key"]!))
        };
        // El token llega en el encabezado Authorization: Bearer (lo agrega ApiService de la Web)
    });

var app = builder.Build();

// Calentamiento: construye el modelo de EF y abre la primera conexión a SQL Server al arrancar,
// para que ese costo no lo pague el primer login (que el navegador cuenta dentro del LCP del dashboard)
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<IAplicacionDbContext>();
    try
    {
        await db.Usuarios.Select(u => u.Rol.RolNombre).FirstOrDefaultAsync();
    }
    catch (Exception ex)
    {
        app.Logger.LogWarning(ex, "No se pudo calentar la conexión a la base de datos al iniciar.");
    }

    // Contraseñas en texto plano -> hash (solo cambia las que aún no lo son)
    try
    {
        var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher<Usuario>>();
        var convertidos = await ContrasenaMigracion.ConvertirTextoPlanoAsync(db, hasher);
        if (convertidos > 0)
            app.Logger.LogInformation("Se convirtieron {Cantidad} contraseñas a hash.", convertidos);
    }
    catch (Exception ex)
    {
        app.Logger.LogError(ex, "No se pudieron convertir las contraseñas a hash.");
    }
}

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference();
}

app.UseHttpsRedirection();

app.UseRateLimiter();

app.UseAuthentication();

app.UseAuthorization();

app.MapControllers();

app.Run();
