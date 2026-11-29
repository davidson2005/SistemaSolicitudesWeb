using Microsoft.Extensions.Caching.Memory;

namespace SistemaSolicitudesApplication.Auth
{
    public interface IIntentosLoginService
    {
        // Cada ámbito lleva sus propios contadores: los fallos de contraseña al cerrar una orden no bloquean el inicio de sesión
        // (ni al revés, aunque alguien escriba en el login un "correo" que imite la clave de otro ámbito)
        public const string AmbitoLogin = "login";
        public const string AmbitoCierre = "cierre";
        public const string AmbitoContrasena = "contrasena";

        // Tiempo que le falta al bloqueo del correo, o null si puede intentar
        TimeSpan? TiempoBloqueoRestante(string correo, string ambito = AmbitoLogin);

        // Suma un intento fallido; devuelve true si con este el correo quedó bloqueado
        bool RegistrarFallo(string correo, string ambito = AmbitoLogin);

        // Comprueba que el correo no esté bloqueado y, si no lo está, cuenta un intento, todo en un solo paso (dos peticiones simultáneas
        // no pueden pasar ambas el límite). Devuelve false, sin contar nada, si ya estaba bloqueado
        bool TryRegistrarSiLibre(string correo, string ambito = AmbitoLogin);

        // Intento correcto: se olvidan los intentos fallidos
        void Reiniciar(string correo, string ambito = AmbitoLogin);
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

        // Texto para el usuario bloqueado, con los minutos que le faltan (lo usan el login y el cierre de la orden)
        public static string MensajeBloqueo(TimeSpan restante)
        {
            var minutos = Math.Max(1, (int)Math.Ceiling(restante.TotalMinutes));
            return $"Demasiados intentos fallidos. Intenta de nuevo en {minutos} minuto{(minutos == 1 ? "" : "s")}.";
        }

        private static string Clave(string correo, string ambito) => ambito + "-intentos:" + correo.Trim().ToLowerInvariant();

        public TimeSpan? TiempoBloqueoRestante(string correo, string ambito = IIntentosLoginService.AmbitoLogin)
        {
            lock (_candado)
            {
                if (_cache.TryGetValue(Clave(correo, ambito), out Registro? registro) && registro?.BloqueadoHasta is { } hasta)
                {
                    var restante = hasta - DateTimeOffset.UtcNow;
                    if (restante > TimeSpan.Zero)
                        return restante;
                }
                return null;
            }
        }

        public bool RegistrarFallo(string correo, string ambito = IIntentosLoginService.AmbitoLogin)
        {
            lock (_candado)
            {
                var clave = Clave(correo, ambito);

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

        public bool TryRegistrarSiLibre(string correo, string ambito = IIntentosLoginService.AmbitoLogin)
        {
            // El candado es reentrante: las dos llamadas siguientes lo vuelven a tomar sin problema
            lock (_candado)
            {
                if (TiempoBloqueoRestante(correo, ambito) is not null)
                    return false;
                RegistrarFallo(correo, ambito);
                return true;
            }
        }

        public void Reiniciar(string correo, string ambito = IIntentosLoginService.AmbitoLogin)
        {
            lock (_candado)
            {
                _cache.Remove(Clave(correo, ambito));
            }
        }
    }
}
