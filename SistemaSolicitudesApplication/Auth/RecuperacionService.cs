using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using SistemaSolicitudesApplication.Avisos;
using SistemaSolicitudesApplication.Common;
using SistemaSolicitudesApplication.Common.Interfaces;
using SistemaSolicitudesCore.Entidades.Auditoria;
using SistemaSolicitudesCore.Entidades.Usuarios;

namespace SistemaSolicitudesApplication.Auth
{
    // Las reglas de una contraseña, las mismas al crear una cuenta, cambiarla o recuperarla
    public static class PoliticaContrasena
    {
        public const int Minimo = 8;
        public const int Maximo = 256;

        public static ResultadoServicio? Validar(string? contrasena)
        {
            if (string.IsNullOrEmpty(contrasena))
                return ResultadoServicio.Invalido("Escribe la contraseña nueva.");
            if (contrasena.Length < Minimo)
                return ResultadoServicio.Invalido($"La contraseña debe tener al menos {Minimo} caracteres.");
            if (contrasena.Length > Maximo)
                return ResultadoServicio.Invalido($"La contraseña no puede pasar de {Maximo} caracteres.");
            if (contrasena.All(char.IsWhiteSpace))
                return ResultadoServicio.Invalido("La contraseña no puede ser solo espacios.");
            return null;
        }
    }

    // Lo implementa Infrastructure: la configuración del correo que Application necesita saber y la señal para que el servicio de envíos revise
    public interface ICorreoSaliente
    {
        // false mientras no haya una cuenta SMTP configurada: los correos solo se anotan en el log
        bool Habilitado { get; }

        // Plantilla del enlace de recuperación, con {token}; mejor en el fragmento (#) para que el token no viaje al servidor web ni a sus logs
        string? UrlRestablecer { get; }

        // Hay un envío pendiente (una petición de recuperación nueva): que el servicio lo revise ya, sin esperar su ciclo
        void Despertar();
    }

    // Calcula el token de una petición a partir de su Nonce y una clave del servidor (HMAC). Lo implementa Infrastructure
    public interface IGeneradorTokenRecuperacion
    {
        string Derivar(byte[] nonce);
    }

    // El correo con el enlace. Lo arma quien lo manda, en el momento de mandarlo (el token no se guarda en ningún lado)
    public static class MensajeDeRecuperacion
    {
        public static MensajeCorreo Armar(string correo, string token, string? urlRestablecer)
        {
            var minutos = (int)RestablecimientoContrasena.Vigencia.TotalMinutes;
            var enlace = string.IsNullOrWhiteSpace(urlRestablecer)
                ? $"Código para restablecerla: {token}"
                : "Abre este enlace: " + urlRestablecer.Replace("{token}", Uri.EscapeDataString(token), StringComparison.Ordinal);
            return new MensajeCorreo([correo], "[Solicitudes de mantenimiento] Restablecer tu contraseña",
                $"Pediste restablecer la contraseña de tu cuenta. {enlace}\n\nSirve una sola vez y vence en {minutos} minutos. "
                + "Si no lo pediste, ignora este correo: tu contraseña no cambia.");
        }
    }

    public interface IRecuperacionService
    {
        // Siempre responde igual, exista o no el correo: no revela qué cuentas hay
        Task<ResultadoServicio> SolicitarAsync(string? correo);

        // Con el token del correo fija la contraseña nueva. El mismo error si el enlace no existe, ya se usó, venció o la cuenta está inactiva
        Task<ResultadoServicio> RestablecerAsync(string? token, string? contrasenaNueva);
    }

    // "Olvidé mi contraseña": solo quien controla el buzón institucional puede fijar una contraseña nueva, así que el administrador nunca
    // conoce ni fija la de otro usuario (RF-025)
    public class RecuperacionService : IRecuperacionService
    {
        private const string AmbitoRecuperacion = "recuperacion";
        private const string MensajeEnlaceInvalido = "El enlace no es válido o ya venció. Pide uno nuevo.";
        private const int MaximoToken = 200;
        // Si el correo existe se escribe en la base y si no, no: sin un piso de duración, la diferencia de tiempo delataría si la cuenta existe.
        // Una escritura normal tarda decenas de milisegundos; 600 ms deja margen para que bajo carga la rama existente no lo rebase
        private static readonly TimeSpan DuracionMinimaPorOmision = TimeSpan.FromMilliseconds(600);

        private readonly IAplicacionDbContext _context;
        private readonly TimeProvider _reloj;
        private readonly IContrasenaHasher _hasher;
        private readonly IIntentosLoginService _intentos;
        private readonly ICorreoSaliente _correo;
        private readonly IOrigen _origen;
        private readonly IGeneradorTokenRecuperacion _generador;
        private readonly TimeSpan _duracionMinima;
        private readonly ILogger<RecuperacionService>? _logger;

        public RecuperacionService(IAplicacionDbContext context, TimeProvider reloj, IContrasenaHasher hasher, IIntentosLoginService intentos, ICorreoSaliente correo, IOrigen origen,
            IGeneradorTokenRecuperacion generador, TimeSpan? duracionMinima = null, ILogger<RecuperacionService>? logger = null)
        {
            _logger = logger;
            _duracionMinima = duracionMinima ?? DuracionMinimaPorOmision;
            _origen = origen;
            _generador = generador;
            _context = context;
            _reloj = reloj;
            _hasher = hasher;
            _intentos = intentos;
            _correo = correo;
        }

        private DateTime AhoraUtc() => _reloj.GetUtcNow().UtcDateTime;

        public async Task<ResultadoServicio> SolicitarAsync(string? correo)
        {
            var inicio = Stopwatch.GetTimestamp();
            try
            {
                return await SolicitarSinPisoAsync(correo);
            }
            finally
            {
                // También si algo lanza: la respuesta no puede tardar menos solo en ese camino
                var falta = _duracionMinima - Stopwatch.GetElapsedTime(inicio);
                if (falta > TimeSpan.Zero)
                    await Task.Delay(falta);
            }
        }

        private async Task<ResultadoServicio> SolicitarSinPisoAsync(string? correo)
        {
            var texto = correo?.Trim();
            if (string.IsNullOrEmpty(texto) || texto.Length > 50)
                return ResultadoServicio.Ok();   // no es un correo de esta base; igual se responde que sí, y no se cuenta como intento

            var usuario = await _context.Usuarios.Where(u => u.Correo == texto && u.activo).Select(u => new { u.Id, u.Correo }).FirstOrDefaultAsync();
            if (usuario is null)
                return ResultadoServicio.Ok();

            // Máximo 5 peticiones por correo desde la misma IP en 15 minutos: nadie puede llenar el buzón de otro desde un solo lugar, y quien
            // lo intente solo se bloquea a sí mismo (la persona que pide su propio enlace desde otra IP no se ve afectada). Solo cuentan los
            // correos que existen (así la memoria no crece con direcciones inventadas). Al pasarse, no se manda nada y se responde igual
            RestablecimientoContrasena? peticion = null;
            var guardada = false;
            try
            {
                // Comprobar y registrar el intento en un solo paso: dos peticiones simultáneas no pueden pasar ambas el límite
                if (!_intentos.TryRegistrarSiLibre(ClaveDeLimite(usuario.Correo), AmbitoRecuperacion))
                    return ResultadoServicio.Ok();

                // Los enlaces anteriores siguen sirviendo hasta que uno se use: si cada petición matara al anterior, cualquiera podría anular
                // el enlace que la persona está a punto de abrir
                var ahora = AhoraUtc();

                // Se guarda la petición y el servicio de envíos la manda (y la reintenta, aunque la API se reinicie): el correo se arma al mandarlo
                var nonce = RandomNumberGenerator.GetBytes(RestablecimientoContrasena.BytesDelNonce);
                peticion = RestablecimientoContrasena.Crear(usuario.Id, Huella(_generador.Derivar(nonce)), ahora, nonce);
                _context.RestablecimientosContrasena.Add(peticion);
                await _context.SaveChangesAsync();
                guardada = true;
            }
            catch (Exception ex)
            {
                // Esta rama solo corre con cuentas que existen: un 500 aquí delataría cuáles son. Se responde igual (y SolicitarAsync aplica el
                // piso de duración); quien no recibe el correo lo pide de nuevo
                _logger?.LogError(ex, "No se pudo registrar la petición de recuperación de contraseña del usuario {UsuarioId}", usuario.Id);
                // Quitar una entidad que sigue en estado Added la deja fuera del contexto: un guardado posterior del mismo scope no la reintenta.
                // Solo si el guardado falló: ya guardada la entidad no es Added y quitarla la borraría en el siguiente guardado
                if (!guardada && peticion is not null)
                    _context.RestablecimientosContrasena.Remove(peticion);
            }

            if (guardada)
            {
                try
                {
                    _correo.Despertar();
                }
                catch (Exception ex)
                {
                    // La petición ya está guardada y el servicio de envíos la toma en su siguiente vuelta
                    _logger?.LogError(ex, "No se pudo avisar al servicio de envíos de la recuperación del usuario {UsuarioId}", usuario.Id);
                }
            }
            return ResultadoServicio.Ok();
        }

        public async Task<ResultadoServicio> RestablecerAsync(string? token, string? contrasenaNueva)
        {
            if (string.IsNullOrWhiteSpace(token) || token.Length > MaximoToken)
                return ResultadoServicio.Invalido(MensajeEnlaceInvalido);
            var errorContrasena = PoliticaContrasena.Validar(contrasenaNueva);
            if (errorContrasena is not null) return errorContrasena;

            var ahora = AhoraUtc();
            var huella = Huella(token.Trim());
            var peticion = await _context.RestablecimientosContrasena.Include(r => r.Usuario).FirstOrDefaultAsync(r => r.HuellaToken == huella);
            if (peticion is null || !peticion.EstaVigente(ahora) || !peticion.Usuario.activo)
                return ResultadoServicio.Invalido(MensajeEnlaceInvalido);

            var usuario = peticion.Usuario;
            usuario.CambiarContrasena(_hasher.Hashear(contrasenaNueva!), ahora);
            peticion.Usar(ahora);
            // Cualquier otro enlace pendiente de esta cuenta también queda sin efecto
            foreach (var otra in await _context.RestablecimientosContrasena.Where(r => r.UsuarioId == usuario.Id && r.UsadoEn == null && r.Id != peticion.Id).ToListAsync())
                otra.Invalidar(ahora);
            _context.Bitacora.Add(RegistroBitacora.Crear(EntidadBitacora.Usuario, usuario.Id.ToString(), AccionBitacora.ContrasenaRecuperada, usuario.Id, _reloj.GetLocalNow().DateTime));

            try
            {
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateConcurrencyException)
            {
                return ResultadoServicio.Invalido(MensajeEnlaceInvalido);
            }

            _intentos.Reiniciar(usuario.Correo);
            _intentos.Reiniciar(ClaveDeLimite(usuario.Correo), AmbitoRecuperacion);
            // El aviso de seguridad ("tu contraseña cambió") sale de la bitácora (ContrasenaRecuperada): ver AvisosService
            return ResultadoServicio.Ok();
        }

        private string ClaveDeLimite(string correo) => $"{correo}|{_origen.Ip ?? "desconocida"}";

        private static string Huella(string token) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token))).ToLowerInvariant();

        private static string Base64Url(byte[] bytes) => Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    }
}
