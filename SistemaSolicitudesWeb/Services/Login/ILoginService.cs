namespace SistemaSolicitudesWeb.Services.Login
{
    public interface ILoginService
    {
        // Valida las credenciales con la API y, si son correctas, crea la cookie de sesión
        Task<ResultadoLogin> IniciarSesionAsync(string correo, string contrasena, string? rol, CancellationToken cancellationToken = default);

        Task CerrarSesionAsync();
    }
}
