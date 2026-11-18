using Microsoft.EntityFrameworkCore;
using SistemaSolicitudesApplication.Common.Interfaces;
using SistemaSolicitudesCore.Entidades.Usuarios;

namespace SistemaSolicitudesApplication.Busqueda
{
    public interface IBusquedaService
    {
        // Busca solicitudes (folio o descripción), técnicos (nombre o apellido)
        // y recursos (herramientas por nombre, serie o marca, y materiales por nombre)
        Task<List<ResultadoBusquedaDto>> BuscarAsync(string? termino);
    }

    public class BusquedaService : IBusquedaService
    {
        // Resultados máximos por cada tipo para que el desplegable no crezca de más
        private const int MaximoPorTipo = 5;

        private readonly IAplicacionDbContext _context;

        public BusquedaService(IAplicacionDbContext context)
        {
            _context = context;
        }

        public async Task<List<ResultadoBusquedaDto>> BuscarAsync(string? termino)
        {
            termino = termino?.Trim();
            if (string.IsNullOrEmpty(termino) || termino.Length < 2)
                return new List<ResultadoBusquedaDto>();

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
                .Where(u => u.activo && u.Rol != null && u.Rol.RolNombre == Rol.Tecnico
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
                    Detalle = h.Numero_Serie != null ? h.Marca + " · Serie " + h.Numero_Serie : h.Marca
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

            return solicitudes.Concat(tecnicos).Concat(herramientas).Concat(materiales).ToList();
        }
    }
}
