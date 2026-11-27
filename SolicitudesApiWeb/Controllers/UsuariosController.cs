using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SistemaSolicitudesApplication.Usuarios;
using SistemaSolicitudesCore.Entidades.Usuarios;

namespace SolicitudesApiWeb.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [Authorize(Roles = Rol.SuperAdmin)]
    public class UsuariosController : ControllerBase
    {
        private readonly IUsuarioService _usuarios;

        public UsuariosController(IUsuarioService usuarios)
        {
            _usuarios = usuarios;
        }

        // GET api/Usuarios?texto=ana&activo=true&rolId=2
        [HttpGet]
        public async Task<IActionResult> Listar([FromQuery] string? texto, [FromQuery] bool? activo, [FromQuery] int? rolId)
        {
            return (await _usuarios.ListarAsync(texto, activo, rolId)).ComoRespuesta();
        }

        [HttpGet("{id:int}")]
        public async Task<IActionResult> Obtener(int id)
        {
            return (await _usuarios.ObtenerAsync(id)).ComoRespuesta();
        }

        // POST api/Usuarios   { nombre, apellido, correo, contrasena, rolId, areaId }
        [HttpPost]
        public async Task<IActionResult> Crear([FromBody] CrearUsuarioDto datos)
        {
            return (await _usuarios.CrearAsync(datos)).ComoRespuesta();
        }

        // PUT api/Usuarios/5   { nombre, apellido, correo, rolId, areaId }
        [HttpPut("{id:int}")]
        public async Task<IActionResult> Actualizar(int id, [FromBody] ActualizarUsuarioDto datos)
        {
            return (await _usuarios.ActualizarAsync(id, datos)).ComoRespuesta();
        }

        // PUT api/Usuarios/5/Desactivacion   { motivo }
        [HttpPut("{id:int}/Desactivacion")]
        public async Task<IActionResult> Desactivar(int id, [FromBody] MotivoUsuarioDto datos)
        {
            return (await _usuarios.DesactivarAsync(id, datos.Motivo)).ComoRespuesta();
        }

        [HttpPut("{id:int}/Reactivacion")]
        public async Task<IActionResult> Reactivar(int id)
        {
            return (await _usuarios.ReactivarAsync(id)).ComoRespuesta();
        }

        // PUT api/Usuarios/5/Contrasena   { contrasenaNueva }
        [HttpPut("{id:int}/Contrasena")]
        public async Task<IActionResult> RestablecerContrasena(int id, [FromBody] RestablecerContrasenaDto datos)
        {
            return (await _usuarios.RestablecerContrasenaAsync(id, datos.ContrasenaNueva)).ComoRespuesta();
        }
    }

    // Cualquier usuario con sesión: lo suyo, no la administración de los demás
    [Route("api/[controller]")]
    [ApiController]
    [Authorize(Roles = Rol.Todos)]
    public class CuentaController : ControllerBase
    {
        private readonly IUsuarioService _usuarios;

        public CuentaController(IUsuarioService usuarios)
        {
            _usuarios = usuarios;
        }

        // PUT api/Cuenta/Contrasena   { contrasenaActual, contrasenaNueva }
        [HttpPut("Contrasena")]
        public async Task<IActionResult> CambiarContrasena([FromBody] CambiarContrasenaDto datos)
        {
            return (await _usuarios.CambiarContrasenaPropiaAsync(datos.ContrasenaActual, datos.ContrasenaNueva)).ComoRespuesta();
        }
    }
}
