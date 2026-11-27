using Microsoft.EntityFrameworkCore;
using SistemaSolicitudesApplication.Common.Interfaces;

namespace SistemaSolicitudesApplication.Auth
{
    // Convierte a hash las contraseñas que todavía están en texto plano (las de antes del cambio
    // y las que inserta Scripts/DatosPrueba.sql). Se ejecuta al arrancar la API y no toca las que ya son hash.
    public static class ContrasenaMigracion
    {
        public static async Task<int> ConvertirTextoPlanoAsync(IAplicacionDbContext context, IContrasenaHasher hasher)
        {
            var usuarios = await context.Usuarios.ToListAsync();
            var convertidos = 0;

            foreach (var usuario in usuarios.Where(u => !hasher.EsHash(u.Contrasena)))
            {
                usuario.ActualizarHash(hasher.Hashear(usuario.Contrasena));
                convertidos++;
            }

            if (convertidos > 0)
                await context.SaveChangesAsync();

            return convertidos;
        }
    }
}
