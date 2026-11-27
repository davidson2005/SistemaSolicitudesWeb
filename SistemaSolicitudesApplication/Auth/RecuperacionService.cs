using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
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

    // Lo implementa Infrastructure: la cola de correos salientes y los datos de configuración que Application necesita saber
    public interface ICorreoSaliente
    {
        // false mientras no haya una cuenta SMTP configurada: los correos solo se anotan en el log
        bool Habilitado { get; }

        // Plantilla del enlace de recuperación, con {token}; mejor en el fragmento (#) para que el token no viaje al servidor web ni a sus logs
        string? UrlRestablecer { get; }

        void Encolar(MensajeCorreo mensaje);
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

        private readonly IAplicacionDbContext _context;
        private readonly TimeProvider _reloj;
        private readonly IContrasenaHasher _hasher;
        private readonly IIntentosLoginService _intentos;
        private readonly ICorreoSaliente _correo;
        private readonly IOrigen _origen;

        public RecuperacionService(IAplicacionDbContext context, TimeProvider reloj, IContrasenaHasher hasher, IIntentosLoginService intentos, ICorreoSaliente correo, IOrigen origen)
        {
            _origen = origen;
            _context = context;
            _reloj = reloj;
            _hasher = hasher;
            _intentos = intentos;
            _correo = correo;
        }

        private DateTime AhoraUtc() => _reloj.GetUtcNow().UtcDateTime;

        public async Task<ResultadoServicio> SolicitarAsync(string? correo)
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
            var clave = ClaveDeLimite(usuario.Correo);
            if (_intentos.TiempoBloqueoRestante(clave, AmbitoRecuperacion) is not null)
                return ResultadoServicio.Ok();
            _intentos.RegistrarFallo(clave, AmbitoRecuperacion);

            // Los enlaces anteriores siguen sirviendo hasta que uno se use: si cada petición matara al anterior, cualquiera podría anular
            // el enlace que la persona está a punto de abrir
            var ahora = AhoraUtc();

            var token = Base64Url(RandomNumberGenerator.GetBytes(32));
            _context.RestablecimientosContrasena.Add(RestablecimientoContrasena.Crear(usuario.Id, Huella(token), ahora));
            await _context.SaveChangesAsync();

            _correo.Encolar(new MensajeCorreo([usuario.Correo], "[Solicitudes de mantenimiento] Restablecer tu contraseña", Cuerpo(token)));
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
            // Aviso de seguridad: si no fue la persona, se entera
            _correo.Encolar(new MensajeCorreo([usuario.Correo], "[Solicitudes de mantenimiento] Tu contraseña cambió",
                "La contraseña de tu cuenta se restableció con el enlace que pediste. Si no fuiste tú, avisa al administrador."));
            return ResultadoServicio.Ok();
        }

        private string ClaveDeLimite(string correo) => $"{correo}|{_origen.Ip ?? "desconocida"}";

        private string Cuerpo(string token)
        {
            var minutos = (int)RestablecimientoContrasena.Vigencia.TotalMinutes;
            var enlace = string.IsNullOrWhiteSpace(_correo.UrlRestablecer)
                ? $"Código para restablecerla: {token}"
                : "Abre este enlace: " + _correo.UrlRestablecer.Replace("{token}", Uri.EscapeDataString(token), StringComparison.Ordinal);
            return $"Pediste restablecer la contraseña de tu cuenta. {enlace}\n\nSirve una sola vez y vence en {minutos} minutos. "
                 + "Si no lo pediste, ignora este correo: tu contraseña no cambia.";
        }

        private static string Huella(string token) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token))).ToLowerInvariant();

        private static string Base64Url(byte[] bytes) => Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    }
}
