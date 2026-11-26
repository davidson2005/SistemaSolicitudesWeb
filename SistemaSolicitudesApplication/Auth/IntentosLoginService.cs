using Microsoft.Extensions.Caching.Memory;

namespace SistemaSolicitudesApplication.Auth
{
    public interface IIntentosLoginService
    {
        // Tiempo que le falta al bloqueo del correo, o null si puede intentar
        TimeSpan? TiempoBloqueoRestante(string correo);

        // Suma un intento fallido; devuelve true si con este el correo quedó bloqueado
        bool RegistrarFallo(string correo);

        // Login correcto: se olvidan los intentos fallidos
        void Reiniciar(string correo);
    }

    // Bloqueo temporal por correo tras varios intentos fallidos. Se guarda en memoria:
    // si la API se reinicia los contadores empiezan de cero. Cuenta también correos que no existen,
    // así la respuesta no revela qué cuentas están registradas.
    public class IntentosLoginService : IIntentosLoginService
    {
        public const int MaximoIntentos = 5;
        public static readonly TimeSpan Ventana = TimeSpan.FromMinutes(15);
        public static readonly TimeSpan DuracionBloqueo = TimeSpan.FromMinutes(15);

        private readonly IMemoryCache _cache;
        private readonly object _candado = new();

        public IntentosLoginService(IMemoryCache cache)
        {
            _cache = cache;
        }

        private sealed class Registro
        {
            public int Fallos;
            public DateTimeOffset? BloqueadoHasta;
        }

        private static string Clave(string correo) => "login-intentos:" + correo.Trim().ToLowerInvariant();

        public TimeSpan? TiempoBloqueoRestante(string correo)
        {
            lock (_candado)
            {
                if (_cache.TryGetValue(Clave(correo), out Registro? registro) && registro?.BloqueadoHasta is { } hasta)
                {
                    var restante = hasta - DateTimeOffset.UtcNow;
                    if (restante > TimeSpan.Zero)
                        return restante;
                }
                return null;
            }
        }

        public bool RegistrarFallo(string correo)
        {
            lock (_candado)
            {
                var clave = Clave(correo);

                // La ventana empieza con el primer fallo; al vencer, el contador se borra solo
                var registro = _cache.GetOrCreate(clave, entrada =>
                {
                    entrada.AbsoluteExpirationRelativeToNow = Ventana;
                    return new Registro();
                })!;

                registro.Fallos++;
                if (registro.Fallos < MaximoIntentos)
                    return false;

                registro.BloqueadoHasta = DateTimeOffset.UtcNow + DuracionBloqueo;
                _cache.Set(clave, registro, DuracionBloqueo);
                return true;
            }
        }

        public void Reiniciar(string correo)
        {
            lock (_candado)
            {
                _cache.Remove(Clave(correo));
            }
        }
    }
}
