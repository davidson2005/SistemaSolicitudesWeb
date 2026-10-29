namespace SistemaSolicitudesApplication.Auth
{
    // Lo implementa TokenService (Infrastructure) con JWT
    public interface ITokenService
    {
        string GenerarToken(string nombre, string correo, string rol);
    }
}
