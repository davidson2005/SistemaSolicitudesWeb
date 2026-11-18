namespace SistemaSolicitudesApplication.Common.Interfaces
{
    // Quién hace la petición. La API lo lee del JWT (UsuarioActual); los servicios lo usan para
    // limitar cada consulta a lo que ese usuario puede ver. Id es null si el token no lo trae
    // (tokens anteriores a este campo): ese usuario no ve nada hasta que vuelva a iniciar sesión
    public interface IUsuarioActual
    {
        int? Id { get; }
        string? Rol { get; }
    }
}
