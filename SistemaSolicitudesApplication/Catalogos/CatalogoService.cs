using Microsoft.EntityFrameworkCore;
using SistemaSolicitudesApplication.Common.Interfaces;
using SistemaSolicitudesCore.Entidades.Usuarios;

namespace SistemaSolicitudesApplication.Catalogos
{
    // Listas para los formularios (nueva solicitud y nueva orden)
    public interface ICatalogoService
    {
        Task<List<OpcionDto>> ListarAreasAsync();
        Task<List<OpcionDto>> ListarEdificiosAsync();
        Task<List<OpcionDto>> ListarLugaresAsync(int edificioId);
        Task<List<OpcionDto>> ListarTiposServicioAsync();
        Task<List<OpcionDto>> ListarTecnicosAsync();
        Task<List<OpcionDto>> ListarCategoriasAsync();
    }

    public class CatalogoService : ICatalogoService
    {
        private readonly IAplicacionDbContext _context;

        public CatalogoService(IAplicacionDbContext context)
        {
            _context = context;
        }

        public Task<List<OpcionDto>> ListarAreasAsync()
        {
            return _context.Areas
                .OrderBy(a => a.Nombre)
                .Select(a => new OpcionDto { Id = a.Id, Nombre = a.Nombre })
                .ToListAsync();
        }

        public Task<List<OpcionDto>> ListarEdificiosAsync()
        {
            return _context.Edificios
                .OrderBy(e => e.Nombre)
                .Select(e => new OpcionDto { Id = e.Id, Nombre = e.Nombre })
                .ToListAsync();
        }

        // Los lugares activos del edificio, para "Aula, laboratorio o lugar" de la nueva solicitud.
        // Un edificio que no existe no tiene lugares: lista vacía, igual que uno sin lugares registrados
        public Task<List<OpcionDto>> ListarLugaresAsync(int edificioId)
        {
            return _context.Lugares
                .Where(l => l.EdificioId == edificioId && l.Activo)
                .OrderBy(l => l.Nombre)
                .Select(l => new OpcionDto { Id = l.Id, Nombre = l.Nombre })
                .ToListAsync();
        }

        // Solo los tipos de servicio activos
        public Task<List<OpcionDto>> ListarTiposServicioAsync()
        {
            return _context.TiposDeServicio
                .Where(t => t.Activo)
                .OrderBy(t => t.Nombre)
                .Select(t => new OpcionDto { Id = t.Id, Nombre = t.Nombre })
                .ToListAsync();
        }

        // Solo las categorías activas
        public Task<List<OpcionDto>> ListarCategoriasAsync()
        {
            return _context.Categorias
                .Where(c => c.Activo)
                .OrderBy(c => c.Nombre)
                .Select(c => new OpcionDto { Id = c.Id, Nombre = c.Nombre })
                .ToListAsync();
        }

        // Usuarios activos con rol Técnico
        public Task<List<OpcionDto>> ListarTecnicosAsync()
        {
            return _context.Usuarios
                .Where(u => u.activo && u.Rol!.RolNombre == Rol.Tecnico)
                .OrderBy(u => u.Nombre).ThenBy(u => u.Apellido)
                .Select(u => new OpcionDto { Id = u.Id, Nombre = u.Nombre + " " + u.Apellido })
                .ToListAsync();
        }
    }
}
