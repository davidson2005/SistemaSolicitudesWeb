using Microsoft.EntityFrameworkCore;
using SistemaSolicitudesApplication.Common.Interfaces;

namespace SistemaSolicitudesApplication.Catalogos
{
    // Listas para los formularios (por ahora, el de nueva solicitud)
    public interface ICatalogoService
    {
        Task<List<OpcionDto>> ListarAreasAsync();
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
    }
}
