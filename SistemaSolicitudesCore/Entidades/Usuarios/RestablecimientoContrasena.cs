namespace SistemaSolicitudesCore.Entidades.Usuarios
{
    // Una petición de "olvidé mi contraseña". Solo se guarda la huella SHA-256 del token y un Nonce al azar: el token se vuelve a calcular
    // del Nonce con una clave del servidor (HMAC) cuando toca mandar el correo, así que quien lea la base de datos no puede usar un enlace
    // pendiente y, aun así, la petición sobrevive a un reinicio de la API (la fila es la cola de envío). Sirve una sola vez y vence pronto.
    // Los setters son internal (EF y las pruebas)
    public class RestablecimientoContrasena
    {
        public static readonly TimeSpan Vigencia = TimeSpan.FromMinutes(30);
        public const int MaximoIntentosDeEnvio = 5;
        public const int BytesDelNonce = 32;

        // EF Core la usa al leer de la base; el código crea peticiones con Crear
        internal RestablecimientoContrasena() { }

        public static RestablecimientoContrasena Crear(int usuarioId, string huellaToken, DateTime ahoraUtc, byte[] nonce)
        {
            if (usuarioId <= 0) throw new ArgumentOutOfRangeException(nameof(usuarioId), "El usuario es requerido.");
            if (string.IsNullOrWhiteSpace(huellaToken) || huellaToken.Length != 64)
                throw new ArgumentException("La huella del token debe ser un SHA-256 en hexadecimal.", nameof(huellaToken));
            if (nonce is null || nonce.Length != BytesDelNonce)
                throw new ArgumentException($"El nonce debe medir {BytesDelNonce} bytes.", nameof(nonce));

            return new RestablecimientoContrasena { UsuarioId = usuarioId, HuellaToken = huellaToken, Nonce = nonce, CreadoEn = ahoraUtc, VenceEn = ahoraUtc.Add(Vigencia) };
        }

        public int Id { get; internal set; }
        public int UsuarioId { get; internal set; }
        public Usuario Usuario { get; internal set; } = null!;

        // SHA-256 en hexadecimal (64 caracteres) del token que viaja por correo
        public string HuellaToken { get; internal set; } = string.Empty;

        // De aquí (y de la clave del servidor) sale el token. Null en las peticiones anteriores a este campo: ya se mandaron
        public byte[]? Nonce { get; internal set; }

        // Si dos peticiones usan el mismo enlace a la vez, la segunda falla
        public byte[] Version { get; internal set; } = [];

        public DateTime CreadoEn { get; internal set; }
        public DateTime VenceEn { get; internal set; }

        // Cuándo se mandó el correo (o se dio por perdido tras los intentos). Null = todavía hay que mandarlo
        public DateTime? EnviadoEn { get; internal set; }
        public int IntentosDeEnvio { get; internal set; }

        // Cuándo se usó, o cuándo lo invalidó un cambio de contraseña. Null = todavía sirve (si no ha vencido)
        public DateTime? UsadoEn { get; internal set; }

        public bool EstaVigente(DateTime ahoraUtc) => UsadoEn is null && ahoraUtc < VenceEn;

        // Hay que mandarle el correo: tiene con qué armar el token, no se ha mandado y el enlace todavía sirve
        public bool PendienteDeEnviar(DateTime ahoraUtc) => Nonce is not null && EnviadoEn is null && EstaVigente(ahoraUtc);

        public void MarcarEnviado(DateTime ahoraUtc) => EnviadoEn ??= ahoraUtc;

        // Un intento de envío falló; al llegar al máximo se da por perdido (la persona pide otro enlace)
        public void RegistrarEnvioFallido(DateTime ahoraUtc)
        {
            IntentosDeEnvio++;
            if (IntentosDeEnvio >= MaximoIntentosDeEnvio) MarcarEnviado(ahoraUtc);
        }

        public void Usar(DateTime ahoraUtc)
        {
            if (!EstaVigente(ahoraUtc)) throw new InvalidOperationException("El enlace ya se usó o ya venció.");
            UsadoEn = ahoraUtc;
        }

        // Un cambio de contraseña deja sin efecto los enlaces pendientes
        public void Invalidar(DateTime ahoraUtc) => UsadoEn ??= ahoraUtc;
    }
}
