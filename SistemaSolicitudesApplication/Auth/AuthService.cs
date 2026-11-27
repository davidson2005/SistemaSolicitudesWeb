using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using SistemaSolicitudesCore.Entidades.Usuarios;
using SistemaSolicitudesApplication.Common;
using SistemaSolicitudesApplication.Common.Interfaces;

namespace SistemaSolicitudesApplication.Auth
{
    public interface IAuthService
    {
        // NoAutorizado si el correo, la contraseña o el rol no coinciden;
        // DemasiadosIntentos si el correo está bloqueado por intentos fallidos
        Task<ResultadoServicio<LoginRespuestaDto>> LoginAsync(LoginRequest request);
    }

    public class AuthService : IAuthService
    {
        private const string MensajeCredenciales = "Correo, contraseña o rol incorrectos.";

        // Hash de una contraseña que nadie usa: se verifica cuando el usuario no existe, para que responder tarde lo mismo que con una cuenta
        // real y el tiempo no revele qué correos están registrados. Se calcula una sola vez (hashear es lento a propósito)
        private static string? _hashSenuelo;
        private static readonly object CandadoSenuelo = new();

        private readonly IAplicacionDbContext _context;
        private readonly ITokenService _tokenService;
        private readonly IContrasenaHasher _hasher;
        private readonly IIntentosLoginService _intentos;
        private readonly ILogger<AuthService> _logger;

        public AuthService(IAplicacionDbContext context, ITokenService tokenService, IContrasenaHasher hasher,
            IIntentosLoginService intentos, ILogger<AuthService> logger)
        {
            _context = context;
            _tokenService = tokenService;
            _hasher = hasher;
            _intentos = intentos;
            _logger = logger;
        }

        public async Task<ResultadoServicio<LoginRespuestaDto>> LoginAsync(LoginRequest request)
        {
            // Un JSON con correo o contraseña null no llega a la lógica de bloqueo ni al hash
            if (string.IsNullOrWhiteSpace(request.Correo) || string.IsNullOrEmpty(request.Contrasena))
                return ResultadoServicio<LoginRespuestaDto>.Invalido("Escribe tu correo y tu contraseña.");

            // Si el correo está bloqueado ni siquiera se consulta la base de datos
            var restante = _intentos.TiempoBloqueoRestante(request.Correo);
            if (restante is not null)
                return ResultadoServicio<LoginRespuestaDto>.DemasiadosIntentos(IntentosLoginService.MensajeBloqueo(restante.Value));

            // Se busca por correo (único); el rol sale del usuario. Si el cliente manda un rol, debe ser el registrado. La contraseña se
            // compara contra su hash. Un usuario desactivado no entra (RF-026) y recibe la misma respuesta que uno que no existe,
            // para no revelar qué cuentas hay
            var rolPedido = string.IsNullOrWhiteSpace(request.Rol) ? null : request.Rol.Trim();
            var user = await _context.Usuarios
                .Include(u => u.Rol)
                .FirstOrDefaultAsync(u => u.Correo == request.Correo && u.activo && (rolPedido == null || u.Rol!.RolNombre == rolPedido));
            if (user is null)
            {
                _logger.LogWarning("Login rechazado: no existe un usuario activo {Correo} con el rol {Rol}.", request.Correo, rolPedido ?? "(el registrado)");
                _hasher.Verificar(HashSenuelo(), request.Contrasena);
                return Fallo(request.Correo);
            }

            if (!await ContrasenaValidaAsync(user, request.Contrasena))
            {
                _logger.LogWarning("Login rechazado: la contraseña de {Correo} no coincide (guardada como hash: {EsHash}).",
                    request.Correo, _hasher.EsHash(user.Contrasena));
                return Fallo(request.Correo);
            }

            _intentos.Reiniciar(request.Correo);

            var rol = user.Rol?.RolNombre ?? string.Empty;
            return ResultadoServicio<LoginRespuestaDto>.Ok(new LoginRespuestaDto
            {
                Exito = true,
                Mensaje = "Inicio de sesión exitoso.",
                Token = _tokenService.GenerarToken(user.Id, user.Nombre, user.Correo, rol),
                DebeCambiarContrasena = user.DebeCambiarContrasena,
                User = new UsuarioLoginDto
                {
                    Id = user.Id,
                    Nombre = user.Nombre,
                    Correo = user.Correo,
                    Rol = rol
                }
            });
        }

        private string HashSenuelo()
        {
            lock (CandadoSenuelo)
                return _hashSenuelo ??= _hasher.Hashear(Guid.NewGuid().ToString("N"));
        }

        // Cuenta el intento fallido; si fue el último permitido, se avisa del bloqueo de una vez
        private ResultadoServicio<LoginRespuestaDto> Fallo(string correo)
        {
            if (!_intentos.RegistrarFallo(correo))
                return ResultadoServicio<LoginRespuestaDto>.NoAutorizado(MensajeCredenciales);

            _logger.LogWarning("Correo {Correo} bloqueado {Minutos} minutos por {Intentos} intentos fallidos.",
                correo, IntentosLoginService.DuracionBloqueo.TotalMinutes, IntentosLoginService.MaximoIntentos);
            return ResultadoServicio<LoginRespuestaDto>.DemasiadosIntentos(IntentosLoginService.MensajeBloqueo(IntentosLoginService.DuracionBloqueo));
        }

        private async Task<bool> ContrasenaValidaAsync(Usuario user, string contrasena)
        {
            // Las de texto plano las convierte ContrasenaMigracion al arrancar la API (el hasher las da por incorrectas);
            // si se vuelve a correr DatosPrueba.sql hay que reiniciar la API
            var verificacion = _hasher.Verificar(user.Contrasena, contrasena);
            if (verificacion == VerificacionContrasena.Incorrecta)
                return false;

            // El algoritmo de hash cambió desde que se guardó: se actualiza al vuelo
            if (verificacion == VerificacionContrasena.CorrectaRequiereRehash)
            {
                user.ActualizarHash(_hasher.Hashear(contrasena));
                await _context.SaveChangesAsync();
            }
            return true;
        }
    }
}
