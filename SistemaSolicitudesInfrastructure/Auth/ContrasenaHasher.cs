using Microsoft.AspNetCore.Identity;
using SistemaSolicitudesApplication.Auth;

namespace SistemaSolicitudesInfrastructure.Auth
{
    // Hash de contraseñas con PasswordHasher de ASP.NET Core Identity (PBKDF2 con sal, formato V3)
    public class ContrasenaHasher : IContrasenaHasher
    {
        // PasswordHasher no usa el usuario para calcular el hash; se le pasa un objeto vacío
        private static readonly object SinUsuario = new();

        private readonly PasswordHasher<object> _hasher = new();

        public string Hashear(string contrasena) => _hasher.HashPassword(SinUsuario, contrasena);

        public VerificacionContrasena Verificar(string hash, string contrasena)
        {
            if (!EsHash(hash))
                return VerificacionContrasena.Incorrecta;

            return _hasher.VerifyHashedPassword(SinUsuario, hash, contrasena) switch
            {
                PasswordVerificationResult.Success => VerificacionContrasena.Correcta,
                PasswordVerificationResult.SuccessRehashNeeded => VerificacionContrasena.CorrectaRequiereRehash,
                _ => VerificacionContrasena.Incorrecta
            };
        }

        // Los hash de PasswordHasher (formato V3) son Base64 y su primer byte es 0x01
        public bool EsHash(string valor)
        {
            if (string.IsNullOrEmpty(valor) || valor.Length < 60)
                return false;

            var bytes = new byte[valor.Length];
            return Convert.TryFromBase64String(valor, bytes, out var leidos) && leidos > 0 && bytes[0] == 0x01;
        }
    }
}
