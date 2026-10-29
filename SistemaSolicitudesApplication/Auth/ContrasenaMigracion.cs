using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using SistemaSolicitudesCore.Entidades;
using SistemaSolicitudesApplication.Common.Interfaces;

namespace SistemaSolicitudesApplication.Auth
{
    // Convierte a hash las contraseñas que todavía están en texto plano (las de antes del cambio
    // y las que inserta Scripts/DatosPrueba.sql). Se ejecuta al arrancar la API y no toca las que ya son hash.
    public static class ContrasenaMigracion
    {
        public static async Task<int> ConvertirTextoPlanoAsync(IAplicacionDbContext context, IPasswordHasher<Usuario> hasher)
        {
            var usuarios = await context.Usuarios.ToListAsync();
            var convertidos = 0;

            foreach (var usuario in usuarios.Where(u => !EsHash(u.Contrasena)))
            {
                usuario.Contrasena = hasher.HashPassword(usuario, usuario.Contrasena);
                convertidos++;
            }

            if (convertidos > 0)
                await context.SaveChangesAsync();

            return convertidos;
        }

        // Los hash de PasswordHasher (formato V3) son Base64 y su primer byte es 0x01
        public static bool EsHash(string valor)
        {
            if (string.IsNullOrEmpty(valor) || valor.Length < 60)
                return false;

            var bytes = new byte[valor.Length];
            return Convert.TryFromBase64String(valor, bytes, out var leidos) && leidos > 0 && bytes[0] == 0x01;
        }
    }
}
