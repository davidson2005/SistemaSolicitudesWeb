using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.IdentityModel.Tokens;
using Scalar.AspNetCore;
using SistemaSolicitudesApplication;
using SistemaSolicitudesApplication.Common;
using SistemaSolicitudesApplication.Common.Interfaces;
using SistemaSolicitudesInfrastructure;
using SistemaSolicitudesInfrastructure.Auth;
using SolicitudesApiWeb;
using SolicitudesApiWeb.Services;
using System.Security.Claims;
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

// Quién hace la petición, para limitar cada consulta a lo que le toca ver
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<IUsuarioActual, UsuarioActual>();
builder.Services.AddScoped<IOrigen, Origen>();

// La Web llama a la API desde su servidor, así que sin esto todas las peticiones parecerían de una sola IP y los límites por IP (login,
// recuperación de contraseña) valdrían para todos juntos. Solo se cree en X-Forwarded-For si la petición viene de un proxy de la lista
// ForwardedHeaders:ProxiesConocidos (la IP del servidor Web o del proxy inverso); de cualquier otro origen el encabezado se ignora
// OJO: con las dos listas vacías ASP.NET Core confía en CUALQUIER origen, por eso el middleware solo se activa si hay al menos un proxy
var proxiesConocidos = builder.Configuration.GetSection("ForwardedHeaders:ProxiesConocidos").Get<string[]>() ?? [];
builder.Services.Configure<Microsoft.AspNetCore.Builder.ForwardedHeadersOptions>(opciones =>
{
    opciones.ForwardedHeaders = Microsoft.AspNetCore.HttpOverrides.ForwardedHeaders.XForwardedFor;
    opciones.ForwardLimit = 1;
    opciones.KnownIPNetworks.Clear();
    opciones.KnownProxies.Clear();
    foreach (var ip in proxiesConocidos)
        opciones.KnownProxies.Add(System.Net.IPAddress.Parse(ip));
});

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
    // La recuperación de contraseña tiene su propio cupo por IP: la Web manda a todos los usuarios desde una IP, y si compartiera el del
    // login, inundar la recuperación dejaría a todos sin poder entrar
    options.AddPolicy("recuperacion", contexto => RateLimitPartition.GetFixedWindowLimiter(
        contexto.Connection.RemoteIpAddress?.ToString() ?? "desconocida",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 10, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
    // Subir un dictamen carga hasta 30 MB en memoria: se limitan las subidas simultáneas por usuario (así el técnico con
    // mala conexión no bloquea a los demás). El limitador corre después de la autenticación, para conocer al usuario
    options.AddPolicy("dictamen", contexto => RateLimitPartition.GetConcurrencyLimiter(
        contexto.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? contexto.Connection.RemoteIpAddress?.ToString() ?? "desconocido",
        _ => new ConcurrencyLimiterOptions { PermitLimit = 2, QueueLimit = 0 }));
    // Generar el PDF de una orden cuesta CPU y memoria: también se limitan las generaciones simultáneas por usuario
    options.AddPolicy("pdf", contexto => RateLimitPartition.GetConcurrencyLimiter(
        contexto.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? contexto.Connection.RemoteIpAddress?.ToString() ?? "desconocido",
        _ => new ConcurrencyLimiterOptions { PermitLimit = 2, QueueLimit = 0 }));
    options.OnRejected = async (contexto, cancelacion) =>
    {
        var politica = contexto.HttpContext.GetEndpoint()?.Metadata.GetMetadata<EnableRateLimitingAttribute>()?.PolicyName;
        var mensaje = politica switch
        {
            "login" => "Demasiadas peticiones de inicio de sesión. Espera un minuto e intenta de nuevo.",
            "recuperacion" => "Demasiadas peticiones de recuperación de contraseña. Espera un minuto e intenta de nuevo.",
            "pdf" => "Hay muchos PDF generándose al mismo tiempo. Intenta de nuevo en un momento.",
            _ => "Hay muchas subidas al mismo tiempo. Intenta de nuevo en un momento."
        };
        await contexto.HttpContext.Response.WriteAsJsonAsync(new { mensaje }, cancelacion);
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

        // El token dura 3 horas: en cada petición se revisa en la base que la cuenta siga activa y con el rol del token (RF-026,
        // RNF-002). Una cuenta dada de baja o con otro rol pierde el acceso de inmediato, no cuando venza su token
        options.Events = new JwtBearerEvents
        {
            OnTokenValidated = async contexto =>
            {
                var principal = contexto.Principal;
                var rol = principal?.FindFirstValue(ClaimTypes.Role);
                if (!int.TryParse(principal?.FindFirstValue(ClaimTypes.NameIdentifier), out var usuarioId) || rol is null)
                {
                    contexto.Fail("El token no trae usuario o rol.");
                    return;
                }

                var db = contexto.HttpContext.RequestServices.GetRequiredService<IAplicacionDbContext>();
                var cuenta = await CuentaVigente.EstadoAsync(db, usuarioId, rol, contexto.HttpContext.RequestAborted);
                if (cuenta is null)
                {
                    contexto.Fail("La cuenta cambió o ya no está activa.");
                    return;
                }

                // Un token emitido antes del último cambio de contraseña ya no sirve (quien lo robó pierde el acceso); uno sin la fecha, tampoco
                if (cuenta.ContrasenaCambiadaEn is { } cambio)
                {
                    var emitido = long.TryParse(principal?.FindFirstValue(TokenService.ClaimEmitido), out var ms) ? ms : 0;
                    if (emitido < new DateTimeOffset(DateTime.SpecifyKind(cambio, DateTimeKind.Utc)).ToUnixTimeMilliseconds())
                    {
                        contexto.Fail("La contraseña cambió después de iniciar esta sesión.");
                        return;
                    }
                }

                if (cuenta.DebeCambiarContrasena)
                    contexto.HttpContext.Items[ContrasenaTemporal.ClaveEnLaPeticion] = true;
            }
        };
    });

var app = builder.Build();

// Una clave ausente, corta o la de la plantilla permitiría falsificar tokens, y sin emisor o audiencia todos fallarían:
// la API no arranca así. Va después de Build para no estorbar a las herramientas de migraciones (dotnet ef)
var claveJwt = builder.Configuration["Jwt:Key"];
if (string.IsNullOrWhiteSpace(claveJwt) || claveJwt.Length < 32 || claveJwt.StartsWith("CAMBIAR", StringComparison.Ordinal))
    throw new InvalidOperationException("Jwt:Key debe configurarse con una clave propia de al menos 32 caracteres.");
if (string.IsNullOrWhiteSpace(builder.Configuration["Jwt:Issuer"]) || string.IsNullOrWhiteSpace(builder.Configuration["Jwt:Audience"]))
    throw new InvalidOperationException("Jwt:Issuer y Jwt:Audience deben estar configurados.");

// Las tareas de base de datos al arrancar están en Infrastructure (InicioBaseDatosHostedService)

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference();
}

if (proxiesConocidos.Length > 0)
    app.UseForwardedHeaders();
else if (!app.Environment.IsDevelopment())
    app.Logger.LogWarning("ForwardedHeaders:ProxiesConocidos está vacío: si la Web u otro proxy llama a la API, los límites por IP (inicio de sesión y recuperación de contraseña) valen para todos los usuarios juntos. Agrega la IP del servidor Web o del proxy.");
app.UseHttpsRedirection();

app.UseAuthentication();

// Después de la autenticación: el límite de subidas es por usuario (el del login sigue siendo por IP)
app.UseRateLimiter();

app.UseAuthorization();

// Con una contraseña temporal (alta o restablecida por el administrador) lo único que se puede hacer es cambiarla (RF-025)
app.UseMiddleware<ContrasenaTemporal>();

app.MapControllers();

app.Run();
