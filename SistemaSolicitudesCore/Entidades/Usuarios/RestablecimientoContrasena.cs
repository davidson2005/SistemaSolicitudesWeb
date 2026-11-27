namespace SistemaSolicitudesCore.Entidades.Usuarios
{
    // Una petición de "olvidé mi contraseña": el enlace que llega al correo lleva un token al azar y aquí solo se guarda su huella SHA-256,
    // así que ni quien lea la base de datos puede usarlo. Sirve una sola vez y vence pronto. Los setters son internal (EF y las pruebas)
    public class RestablecimientoContrasena
    {
        public static readonly TimeSpan Vigencia = TimeSpan.FromMinutes(30);

        // EF Core la usa al leer de la base; el código crea peticiones con Crear
        internal RestablecimientoContrasena() { }

        public static RestablecimientoContrasena Crear(int usuarioId, string huellaToken, DateTime ahoraUtc)
        {
            if (usuarioId <= 0) throw new ArgumentOutOfRangeException(nameof(usuarioId), "El usuario es requerido.");
            if (string.IsNullOrWhiteSpace(huellaToken) || huellaToken.Length != 64)
                throw new ArgumentException("La huella del token debe ser un SHA-256 en hexadecimal.", nameof(huellaToken));

            return new RestablecimientoContrasena { UsuarioId = usuarioId, HuellaToken = huellaToken, CreadoEn = ahoraUtc, VenceEn = ahoraUtc.Add(Vigencia) };
        }

        public int Id { get; internal set; }
        public int UsuarioId { get; internal set; }
        public Usuario Usuario { get; internal set; } = null!;

        // SHA-256 en hexadecimal (64 caracteres) del token que viajó por correo
        public string HuellaToken { get; internal set; } = string.Empty;

        // Si dos peticiones usan el mismo enlace a la vez, la segunda falla
        public byte[] Version { get; internal set; } = [];

        public DateTime CreadoEn { get; internal set; }
        public DateTime VenceEn { get; internal set; }

        // Cuándo se usó, o cuándo lo invalidó una petición más nueva o un cambio de contraseña. Null = todavía sirve (si no ha vencido)
        public DateTime? UsadoEn { get; internal set; }

        public bool EstaVigente(DateTime ahoraUtc) => UsadoEn is null && ahoraUtc < VenceEn;

        public void Usar(DateTime ahoraUtc)
        {
            if (!EstaVigente(ahoraUtc)) throw new InvalidOperationException("El enlace ya se usó o ya venció.");
            UsadoEn = ahoraUtc;
        }

        // Una petición más nueva, o un cambio de contraseña, deja sin efecto a las anteriores
        public void Invalidar(DateTime ahoraUtc) => UsadoEn ??= ahoraUtc;
    }
}
