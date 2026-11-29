using Microsoft.AspNetCore.Authentication.Cookies;
using SistemaSolicitudesWeb.Middleware;
using SistemaSolicitudesWeb.Services.Api;
using SistemaSolicitudesWeb.Services.Login;
using System.Net.Http.Headers;
using System.Threading.RateLimiting;

var builder = WebApplication.CreateBuilder(args);

// La Web no toca la base de datos: todo pasa por la API (ApiService)
builder.Services.AddControllersWithViews();

// Typed Client para la API: URL base, encabezados y timeout en un solo lugar
builder.Services.AddHttpContextAccessor();
builder.Services.AddHttpClient<IApiService, ApiService>(client =>
{
    var baseUrl = builder.Configuration["ApiSettings:BaseUrl"]
        ?? throw new InvalidOperationException("Falta ApiSettings:BaseUrl en appsettings.");
    client.BaseAddress = new Uri(baseUrl.TrimEnd('/') + "/");
    client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
    // Sin tope global: ApiService fija el tiempo de espera de cada llamada (consultas 30 s, proxy 120 s)
    client.Timeout = Timeout.InfiniteTimeSpan;
});

// Inicio y cierre de sesión (habla con la API y maneja la cookie)
builder.Services.AddScoped<ILoginService, LoginService>();

// Autenticación basada en Cookies para el sitio web MVC
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/Login/Index";
        options.AccessDeniedPath = "/Login/Index";
        // Igual que la vigencia del JWT de la API (RF-001): la sesión web no sobrevive a su token
        options.ExpireTimeSpan = LoginService.DuracionSesion;
        // Sin renovarse con la actividad: la sesión no puede pasar de la vigencia del JWT que guarda
        options.SlidingExpiration = false;
        options.Cookie.HttpOnly = true;
        // RNF-001: solo viaja por HTTPS. En desarrollo se permite el perfil http de launchSettings
        options.Cookie.SecurePolicy = builder.Environment.IsDevelopment() ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
        options.Cookie.Name = "SistemaSolicitudesAuthCookie";
    });

// Límite de envíos del formulario de login por IP del usuario. La Web es la que ve la IP real;
// a la API todas las peticiones le llegan desde este servidor.
builder.Services.AddRateLimiter(options =>
{
    options.AddPolicy("login", contexto => RateLimitPartition.GetFixedWindowLimiter(
        contexto.Connection.RemoteIpAddress?.ToString() ?? "desconocida",
        _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = 10,
            Window = TimeSpan.FromMinutes(1),
            QueueLimit = 0
        }));
    // Se regresa al formulario con el aviso en lugar de mostrar una página de error
    options.OnRejected = (contexto, _) =>
    {
        contexto.HttpContext.Response.Redirect(LimiteDePeticiones.DestinoDeRechazo(contexto.HttpContext.Request.Path));
        return ValueTask.CompletedTask;
    };
});

var app = builder.Build();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

app.UseHttpsRedirection();

app.UseStaticFiles();

app.UseRouting();

app.UseRateLimiter();

// Middlewares en orden estricto
app.UseAuthentication();
app.UseAuthorization();
// Con contraseña temporal solo se puede cambiarla (después de autenticar, antes de los controladores)
app.UseMiddleware<ContrasenaTemporalWeb>();

// Todo asset (css, js, lib, favicon) debe ser un archivo físico de wwwroot: UseStaticFiles lo sirve antes de ContrasenaTemporalWeb.
// Un asset que existiera solo como endpoint de MapStaticAssets (después del middleware) quedaría bloqueado para quien tiene contraseña temporal
app.MapStaticAssets();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Login}/{action=Index}/{id?}")
    .WithStaticAssets();


app.Run();
