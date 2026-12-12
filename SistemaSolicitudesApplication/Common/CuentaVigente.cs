using Microsoft.EntityFrameworkCore;
using SistemaSolicitudesApplication.Common.Interfaces;

namespace SistemaSolicitudesApplication.Common
{
    // El JWT dura horas: una cuenta dada de baja o con otro rol no debe seguir actuando con un token vigente. Lo usan la API (en cada
    // petición, al validar el token) y las acciones que cambian dinero o estado (autorizar, cerrar, cancelar)
    public static class CuentaVigente
    {
        public static Task<bool> EsVigenteAsync(IAplicacionDbContext contexto, int usuarioId, string rol, CancellationToken cancellationToken = default) =>
            contexto.Usuarios.AsNoTracking().AnyAsync(u => u.Id == usuarioId && u.activo && u.Rol!.RolNombre == rol, cancellationToken);

        // Lo que la API revisa de la cuenta en cada petición (una sola consulta): null si la cuenta no es vigente
        public sealed record Estado(bool DebeCambiarContrasena, DateTime? ContrasenaCambiadaEn);

        public static async Task<Estado?> EstadoAsync(IAplicacionDbContext contexto, int usuarioId, string rol, CancellationToken cancellationToken = default)
        {
            var filas = await contexto.Usuarios.AsNoTracking()
                .Where(u => u.Id == usuarioId && u.activo && u.Rol!.RolNombre == rol)
                .Select(u => new Estado(u.DebeCambiarContrasena, u.ContrasenaCambiadaEn))
                .ToListAsync(cancellationToken);
            return filas.Count == 0 ? null : filas[0];
        }
    }
}
