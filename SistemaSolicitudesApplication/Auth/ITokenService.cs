namespace SistemaSolicitudesApplication.Auth
{
    // Lo implementa TokenService (Infrastructure) con JWT
    public interface ITokenService
    {
        string GenerarToken(int id, string nombre, string correo, string rol);
    }
}
