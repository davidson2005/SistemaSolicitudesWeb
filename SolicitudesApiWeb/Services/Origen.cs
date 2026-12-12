using SistemaSolicitudesApplication.Common.Interfaces;

namespace SolicitudesApiWeb.Services
{
    // La IP de la petición en curso. Detrás de la Web es la del visitante, no la del servidor Web, siempre que el servidor Web esté
    // en ForwardedHeaders:ProxiesConocidos; si no, es la del servidor Web (y el límite por IP vale para todos juntos)
    public class Origen : IOrigen
    {
        private readonly IHttpContextAccessor _accesor;

        public Origen(IHttpContextAccessor accesor)
        {
            _accesor = accesor;
        }

        public string? Ip => _accesor.HttpContext?.Connection.RemoteIpAddress?.ToString();
    }
}
