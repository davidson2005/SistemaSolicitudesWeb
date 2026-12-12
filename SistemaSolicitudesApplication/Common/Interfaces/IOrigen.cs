namespace SistemaSolicitudesApplication.Common.Interfaces
{
    // Desde dónde llega la petición en curso. La API lo lee de la conexión (y del encabezado X-Forwarded-For solo si viene de un proxy de confianza)
    public interface IOrigen
    {
        string? Ip { get; }
    }
}
