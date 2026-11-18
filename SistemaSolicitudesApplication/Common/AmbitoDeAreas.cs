using Microsoft.EntityFrameworkCore;
using SistemaSolicitudesApplication.Common.Interfaces;

namespace SistemaSolicitudesApplication.Common
{
    // Qué áreas le tocan a un usuario. Lo usan los servicios para limitar consultas y altas
    public static class AmbitoDeAreas
    {
        // Las áreas que dirige (Area.JefeId) y todas sus subáreas
        public static async Task<List<int>> AreasQueDirigeAsync(IAplicacionDbContext context, int usuarioId)
        {
            var areas = await CargarAsync(context);
            return Expandir(areas, areas.Where(a => a.JefeId == usuarioId).Select(a => a.Id));
        }

        // Su propia área (Usuario.AreaId) más las que dirige, con todas sus subáreas
        public static async Task<List<int>> AreasDondeTrabajaAsync(IAplicacionDbContext context, int usuarioId)
        {
            var areas = await CargarAsync(context);
            var areaPropia = await context.Usuarios
                .Where(u => u.Id == usuarioId)
                .Select(u => u.AreaId)
                .FirstOrDefaultAsync();

            var raices = areas.Where(a => a.JefeId == usuarioId).Select(a => a.Id).ToList();
            if (areaPropia is { } propia) raices.Add(propia);
            return Expandir(areas, raices);
        }

        private record NodoArea(int Id, int? AreaPadreId, int? JefeId);

        // Son pocas áreas: se leen todas y el árbol se recorre en memoria
        private static async Task<List<NodoArea>> CargarAsync(IAplicacionDbContext context)
        {
            return await context.Areas
                .AsNoTracking()
                .Select(a => new NodoArea(a.Id, a.AreaPadreId, a.JefeId))
                .ToListAsync();
        }

        // Las raíces y sus subáreas. El conjunto solo crece, así que termina aunque hubiera un ciclo
        private static List<int> Expandir(List<NodoArea> areas, IEnumerable<int> raices)
        {
            var incluidas = raices.ToHashSet();
            var agregoAlguna = true;
            while (agregoAlguna)
            {
                agregoAlguna = false;
                foreach (var area in areas)
                {
                    if (area.AreaPadreId is { } padre && incluidas.Contains(padre) && incluidas.Add(area.Id))
                        agregoAlguna = true;
                }
            }
            return incluidas.ToList();
        }
    }
}
