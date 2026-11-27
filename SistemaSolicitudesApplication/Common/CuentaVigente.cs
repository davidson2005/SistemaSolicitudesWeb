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
    }
}
