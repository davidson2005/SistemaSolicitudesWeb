using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SistemaSolicitudesInfrastructure.Data;
using SolicitudesApiWeb.DTOs;

namespace SolicitudesApiWeb.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [Authorize]
    public class BusquedaController : ControllerBase
    {
        // Resultados máximos por cada tipo para que el desplegable no crezca de más
        private const int MaximoPorTipo = 5;

        private readonly AplicacionDbContext _context;

        public BusquedaController(AplicacionDbContext context)
        {
            _context = context;
        }

        // GET api/Busqueda?termino=SOL-0
        // Busca solicitudes (folio o descripción), técnicos (nombre o apellido)
        // y recursos (herramientas por nombre, serie o marca, y materiales por nombre)
        [HttpGet]
        public async Task<ActionResult<List<ResultadoBusquedaDto>>> Buscar(string? termino)
        {
            termino = termino?.Trim();
            if (string.IsNullOrEmpty(termino) || termino.Length < 2)
                return Ok(new List<ResultadoBusquedaDto>());

            var solicitudes = await _context.Solicitudes
                .Where(s => s.Folio.Contains(termino) || s.Descripcion_Servicio.Contains(termino))
                .OrderByDescending(s => s.Fecha_Elaboracion)
                .Take(MaximoPorTipo)
                .Select(s => new ResultadoBusquedaDto
                {
                    Tipo = "solicitud",
                    Clave = s.Folio,
                    Titulo = s.Folio,
                    Detalle = s.Descripcion_Servicio
                })
                .ToListAsync();

            var tecnicos = await _context.Usuarios
                .Where(u => u.activo && u.Rol != null && u.Rol.RolNombre == "Tecnico"
                         && (u.Nombre.Contains(termino) || u.Apellido.Contains(termino)
                          || (u.Nombre + " " + u.Apellido).Contains(termino)))
                .OrderBy(u => u.Nombre)
                .Take(MaximoPorTipo)
                .Select(u => new ResultadoBusquedaDto
                {
                    Tipo = "tecnico",
                    Clave = u.Id.ToString(),
                    Titulo = u.Nombre + " " + u.Apellido,
                    Detalle = u.Correo
                })
                .ToListAsync();

            var herramientas = await _context.Herramientas
                .Where(h => h.Nombre_Herramientas.Contains(termino)
                         || h.Numero_Serie.Contains(termino)
                         || h.Marca.Contains(termino))
                .OrderBy(h => h.Nombre_Herramientas)
                .Take(MaximoPorTipo)
                .Select(h => new ResultadoBusquedaDto
                {
                    Tipo = "herramienta",
                    Clave = h.Cod_Herramientas.ToString(),
                    Titulo = h.Nombre_Herramientas,
                    Detalle = h.Marca + " · Serie " + h.Numero_Serie
                })
                .ToListAsync();

            var materiales = await _context.Materiales
                .Where(m => m.Nombre.Contains(termino))
                .OrderBy(m => m.Nombre)
                .Take(MaximoPorTipo)
                .Select(m => new ResultadoBusquedaDto
                {
                    Tipo = "material",
                    Clave = m.Id.ToString(),
                    Titulo = m.Nombre,
                    Detalle = m.CantidadDisponible.ToString() + " " + m.UnidadMedida + " disponibles"
                })
                .ToListAsync();

            return Ok(solicitudes.Concat(tecnicos).Concat(herramientas).Concat(materiales).ToList());
        }
    }
}
