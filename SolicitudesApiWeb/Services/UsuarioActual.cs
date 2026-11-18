using SistemaSolicitudesApplication.Common.Interfaces;
using System.Security.Claims;

namespace SolicitudesApiWeb.Services
{
    // El usuario del JWT de la petición en curso. Se lee en cada uso, no al construirse,
    // para no quedarse con un usuario anónimo si el servicio se resolviera antes de la autenticación
    public class UsuarioActual : IUsuarioActual
    {
        private readonly IHttpContextAccessor _accesor;

        public UsuarioActual(IHttpContextAccessor accesor)
        {
            _accesor = accesor;
        }

        public int? Id => int.TryParse(_accesor.HttpContext?.User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;

        public string? Rol => _accesor.HttpContext?.User.FindFirstValue(ClaimTypes.Role);
    }
}
