using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SistemaSolicitudesCore.Entidades;
using SistemaSolicitudesInfrastructure.Data;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;

namespace SolicitudesApiWeb.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class AuthenthiController : ControllerBase
    {
        private readonly AplicacionDbContext _context;
        private readonly IConfiguration _configuration;

        public AuthenthiController(AplicacionDbContext context, IConfiguration configuration)
        {
            _context = context;
            _configuration = configuration;
        }

        [HttpPost("Login")]
        public async Task<IActionResult> Login([FromBody] DTOs.LoginRequest request)
        {
            // Verificar si el usuario existe en la base de datos con el correo, contraseña y rol proporcionados
            var user = await _context.Usuarios
                .Include(u => u.Rol)
                .FirstOrDefaultAsync(u => u.Correo == request.Correo &&
                                     u.Contrasena == request.Contrasena &&
                                     u.Rol.RolNombre == request.Rol);
            if (user == null)
            {
                //usuario no encontrado, correo, contraseña o rol incorrectos
                return Unauthorized(new { exito = false, message = "Correo, contraseña o rol incorrectos." });
            }

            // Aquí puedes generar un token JWT o cualquier otro mecanismo de autenticación que desees implementar.
            var claims = new[]
            {
               new Claim(ClaimTypes.Name,user.Nombre),
               new Claim(ClaimTypes.Email,user.Correo),
               new Claim(ClaimTypes.Role,user.Rol?.RolNombre??string.Empty)
            };

            //generar la firma del token
            var key = new Microsoft.IdentityModel.Tokens.SymmetricSecurityKey(System.Text.Encoding.UTF8.GetBytes(_configuration["Jwt:Key"]!));
            var Credentials = new Microsoft.IdentityModel.Tokens.SigningCredentials(key, Microsoft.IdentityModel.Tokens.SecurityAlgorithms.HmacSha256);

            //Creamos el token jwt
            var token = new JwtSecurityToken(
                issuer: _configuration["Jwt:Issuer"],
                audience: _configuration["Jwt:Audience"],
                claims: claims,
                expires: DateTime.Now.AddHours(3),
                signingCredentials: Credentials
            );

            // Devolver el token JWT al cliente
            var tokenString = new JwtSecurityTokenHandler().WriteToken(token);

            return Ok(new
            {
                exito = true,
                mensaje = "Inicio de sesión exitoso.",
                token = tokenString,
                user = new
                {
                    user.Id,
                    user.Nombre,
                    user.Correo,
                    Rol = user.Rol.RolNombre
                }
            });
        }
    }
}