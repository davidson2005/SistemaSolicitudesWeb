using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;
using SistemaSolicitudesApplication.Auth;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;

namespace SistemaSolicitudesInfrastructure.Auth
{
    // Genera el JWT con la configuración Jwt:Key, Jwt:Issuer y Jwt:Audience de appsettings
    public class TokenService : ITokenService
    {
        private static readonly TimeSpan Duracion = TimeSpan.FromHours(3);

        private readonly IConfiguration _configuration;
        private readonly TimeProvider _reloj;

        public TokenService(IConfiguration configuration, TimeProvider reloj)
        {
            _configuration = configuration;
            _reloj = reloj;
        }

        public string GenerarToken(int id, string nombre, string correo, string rol)
        {
            var claims = new[]
            {
                new Claim(ClaimTypes.NameIdentifier, id.ToString()),
                new Claim(ClaimTypes.Name, nombre),
                new Claim(ClaimTypes.Email, correo),
                new Claim(ClaimTypes.Role, rol)
            };

            // Firma del token
            var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_configuration["Jwt:Key"]!));
            var credenciales = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

            var token = new JwtSecurityToken(
                issuer: _configuration["Jwt:Issuer"],
                audience: _configuration["Jwt:Audience"],
                claims: claims,
                expires: _reloj.GetUtcNow().UtcDateTime.Add(Duracion),
                signingCredentials: credenciales
            );

            return new JwtSecurityTokenHandler().WriteToken(token);
        }
    }
}
