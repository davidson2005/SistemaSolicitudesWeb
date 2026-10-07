using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using System.Security.Claims;

namespace SistemaSolicitudesWeb.Filters
{
    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
    public class AutorizadoAttribute : Attribute, IActionFilter
    {
        private readonly string[] _rol;

        public AutorizadoAttribute(params string[] roles)
        {
            _rol = roles;
        }

        public void OnActionExecuting(ActionExecutingContext context)
        {
            var token = context.HttpContext.Request.Cookies["jwtToken"];

            if (string.IsNullOrEmpty(token))
            {
                // Redirige la respuesta HTTP a la página de Login
                RedirectToLogin(context);
                return;
            }

            try
            {
                // 2. Leer y decodificar el JWT sin re-validar la firma en cada vista (la API ya lo validó al emitirlo)
                var handler = new System.IdentityModel.Tokens.Jwt.JwtSecurityTokenHandler();
                var jwtToken = handler.ReadJwtToken(token);
                // Verifica si el token contiene la claim de rol
                if (jwtToken.ValidTo < DateTime.UtcNow)
                {
                    // El token expiró, borrar cookie y redirigir
                    context.HttpContext.Response.Cookies.Delete("jwtToken");
                    RedirectToLogin(context);
                    return;
                }
                // 4. Validar Roles (si se especificaron en el atributo)
                if (_rol != null && _rol.Length > 0)
                {
                    // Buscar la claim de rol (ClaimTypes.Role o "role")
                    var rolClaim = jwtToken.Claims.FirstOrDefault(c => c.Type == System.Security.Claims.ClaimTypes.Role || c.Type == "role" || c.Type.EndsWith("/role"))?.Value;

                    if (string.IsNullOrEmpty(rolClaim) || !_rol.Contains(rolClaim))
                    {
                        // No tiene el rol necesario -> Redirigir a una vista de Acceso Denegado o al Login
                        context.Result = new RedirectToActionResult("AccesoDenegado", "Login", null);
                        return;
                    }
                }

                // 5. Opcional: Cargar los claims en el HttpContext.User para usarlos fácilmente en las Vistas (Razor)
                var identity = new ClaimsIdentity(jwtToken.Claims, "JwtAuth");
                context.HttpContext.User = new ClaimsPrincipal(identity);
            }
            catch
            {
                // Token malformado o inválido
                context.HttpContext.Response.Cookies.Delete("jwtToken");
                RedirectToLogin(context);
            }


        }

        public void OnActionExecuted(ActionExecutedContext context)
        {
            // Implementation for action executed
        }

        public void RedirectToLogin(ActionExecutingContext context)
        {
            context.Result = new RedirectToActionResult("Index", "Login", null);
        }
    }
}
