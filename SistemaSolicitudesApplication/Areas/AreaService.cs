using Microsoft.EntityFrameworkCore;
using SistemaSolicitudesApplication.Common;
using SistemaSolicitudesApplication.Common.Interfaces;
using SistemaSolicitudesCore.Entidades.Catalogos;

namespace SistemaSolicitudesApplication.Areas
{
    public interface IAreaService
    {
        Task<List<AreaDto>> ListarAsync();
        Task<ResultadoServicio<AreaDto>> CrearAsync(GuardarAreaDto datos);
        Task<ResultadoServicio<AreaDto>> ActualizarAsync(int id, GuardarAreaDto datos);
        Task<ResultadoServicio<AreaDto>> AsignarJefeAsync(int id, int? jefeId);
    }

    public class AreaService : IAreaService
    {
        // Niveles que puede tener el árbol, de la raíz a la hoja más profunda
        private const int MaximoNiveles = 20;

        private readonly IAplicacionDbContext _context;

        public AreaService(IAplicacionDbContext context)
        {
            _context = context;
        }

        public Task<List<AreaDto>> ListarAsync()
        {
            return _context.Areas
                .OrderBy(a => a.Nombre)
                .Select(a => new AreaDto
                {
                    Id = a.Id,
                    Nombre = a.Nombre,
                    EdificioId = a.EdificioId,
                    Edificio = a.Edificio == null ? null : a.Edificio.Nombre,
                    AreaPadreId = a.AreaPadreId,
                    JefeId = a.JefeId,
                    Jefe = a.Jefe == null ? null : a.Jefe.Nombre + " " + a.Jefe.Apellido,
                    Personas = a.Usuarios!.Count(u => u.activo)
                })
                .ToListAsync();
        }

        public async Task<ResultadoServicio<AreaDto>> CrearAsync(GuardarAreaDto datos)
        {
            var error = await ValidarAsync(datos, areaId: null);
            if (error is not null) return error;

            var area = new Area
            {
                Nombre = datos.Nombre.Trim(),
                EdificioId = datos.EdificioId,
                AreaPadreId = datos.AreaPadreId
            };
            _context.Areas.Add(area);
            await _context.SaveChangesAsync();

            return ResultadoServicio<AreaDto>.Ok(await ObtenerAsync(area.Id));
        }

        public async Task<ResultadoServicio<AreaDto>> ActualizarAsync(int id, GuardarAreaDto datos)
        {
            var area = await _context.Areas.FirstOrDefaultAsync(a => a.Id == id);
            if (area is null)
                return ResultadoServicio<AreaDto>.NoEncontrado($"No existe el área {id}.");

            var error = await ValidarAsync(datos, areaId: id);
            if (error is not null) return error;

            area.Nombre = datos.Nombre.Trim();
            area.EdificioId = datos.EdificioId;
            area.AreaPadreId = datos.AreaPadreId;
            await _context.SaveChangesAsync();

            return ResultadoServicio<AreaDto>.Ok(await ObtenerAsync(id));
        }

        public async Task<ResultadoServicio<AreaDto>> AsignarJefeAsync(int id, int? jefeId)
        {
            var area = await _context.Areas.FirstOrDefaultAsync(a => a.Id == id);
            if (area is null)
                return ResultadoServicio<AreaDto>.NoEncontrado($"No existe el área {id}.");

            if (jefeId is { } usuarioId)
            {
                var usuario = await _context.Usuarios
                    .Where(u => u.Id == usuarioId)
                    .Select(u => new { u.activo, u.AreaId })
                    .FirstOrDefaultAsync();
                if (usuario is null)
                    return ResultadoServicio<AreaDto>.Invalido("El usuario elegido no existe.");
                if (!usuario.activo)
                    return ResultadoServicio<AreaDto>.Invalido("El usuario elegido está inactivo.");

                // El jefe tiene que trabajar en el área o en una de sus subáreas
                if (!EstaDentroDe(usuario.AreaId, id, await CargarPadresAsync()))
                    return ResultadoServicio<AreaDto>.Conflicto("El jefe debe pertenecer al área o a una de sus subáreas.");
            }

            area.JefeId = jefeId;
            await _context.SaveChangesAsync();
            return ResultadoServicio<AreaDto>.Ok(await ObtenerAsync(id));
        }

        // ---------- Validaciones ----------

        // Devuelve el error o null si los datos sirven. areaId = null cuando se está creando
        private async Task<ResultadoServicio<AreaDto>?> ValidarAsync(GuardarAreaDto datos, int? areaId)
        {
            var nombre = datos.Nombre?.Trim();
            if (string.IsNullOrEmpty(nombre))
                return ResultadoServicio<AreaDto>.Invalido("Escribe el nombre del área.");
            if (nombre.Length > 50)
                return ResultadoServicio<AreaDto>.Invalido("El nombre no puede pasar de 50 caracteres.");

            if (datos.EdificioId is { } edificioId && !await _context.Edificios.AnyAsync(e => e.Id == edificioId))
                return ResultadoServicio<AreaDto>.Invalido("El edificio elegido no existe.");

            if (datos.AreaPadreId is not { } padreId)
                return await ValidarJefesTrasMoverAsync(areaId, nuevoPadreId: null);

            var padres = await CargarPadresAsync();
            if (!padres.ContainsKey(padreId))
                return ResultadoServicio<AreaDto>.Invalido("El área superior no existe.");

            // Si el padre no cambia (solo editan el nombre o el edificio) no hay nada que revalidar del árbol,
            // y así un árbol viejo con problemas no impide editar un nombre
            if (areaId is { } sinMover && padres.GetValueOrDefault(sinMover) == padreId)
                return null;

            // Se sube desde el padre propuesto: si aparece el área que se edita, quedaría dentro de sí misma.
            // shortcut: sin transacción; dos ediciones simultáneas podrían formar un ciclo o dejar a un jefe fuera de su área.
            // Solo SUPER_ADMIN edita áreas, se acepta. Si dejan de bastar, envolver validar y guardar en una transacción Serializable
            var visitadas = new HashSet<int>();
            int? actual = padreId;
            while (actual is { } id)
            {
                if (id == areaId || !visitadas.Add(id))
                    return ResultadoServicio<AreaDto>.Conflicto("Un área no puede quedar dentro de ella misma ni de sus subáreas.");
                actual = padres.GetValueOrDefault(id);
            }

            // Niveles de la raíz al padre, más el área y la parte más profunda de su propio subárbol
            var altura = areaId is { } editada ? AlturaDelSubarbol(editada, padres) : 0;
            if (visitadas.Count + 1 + altura > MaximoNiveles)
                return ResultadoServicio<AreaDto>.Conflicto($"La jerarquía no puede tener más de {MaximoNiveles} niveles.");

            return await ValidarJefesTrasMoverAsync(areaId, padreId);
        }

        // Al mover un área, sus subáreas se van con ella: los jefes de las áreas que quedan
        // arriba (las ancestras de antes) no pueden quedarse con un jefe que ya no trabaja ahí
        private async Task<ResultadoServicio<AreaDto>?> ValidarJefesTrasMoverAsync(int? areaId, int? nuevoPadreId)
        {
            if (areaId is not { } movida) return null;

            var antes = await CargarPadresAsync();
            if (antes.GetValueOrDefault(movida) == nuevoPadreId) return null; // no se movió

            var despues = new Dictionary<int, int?>(antes) { [movida] = nuevoPadreId }; // el árbol como quedaría al guardar

            var jefes = await _context.Areas
                .Where(a => a.JefeId != null)
                .Select(a => new { a.Id, a.Nombre, Jefe = a.Jefe!.Nombre + " " + a.Jefe.Apellido, AreaDelJefe = a.Jefe.AreaId })
                .ToListAsync();

            // Solo los jefes que hoy están dentro de su área y con el cambio quedarían fuera
            var afectada = jefes.FirstOrDefault(j => EstaDentroDe(j.AreaDelJefe, j.Id, antes) && !EstaDentroDe(j.AreaDelJefe, j.Id, despues));
            return afectada is null
                ? null
                : ResultadoServicio<AreaDto>.Conflicto(
                    $"Con este cambio {afectada.Jefe} dejaría de pertenecer a «{afectada.Nombre}», de la que es jefe. " +
                    "Cambia o quita primero al jefe de esa área.");
        }

        // Id de cada área y de su área superior. Son pocas, así que se leen todas y se recorren en memoria
        private Task<Dictionary<int, int?>> CargarPadresAsync()
        {
            return _context.Areas
                .AsNoTracking()
                .Select(a => new { a.Id, a.AreaPadreId })
                .ToDictionaryAsync(a => a.Id, a => a.AreaPadreId);
        }

        // true si "area" es "contenedor" o una de sus subáreas. Los visitados cortan un ciclo ya presente en los datos
        private static bool EstaDentroDe(int? area, int contenedor, Dictionary<int, int?> padres)
        {
            var visitadas = new HashSet<int>();
            while (area is { } id && visitadas.Add(id))
            {
                if (id == contenedor) return true;
                area = padres.GetValueOrDefault(id);
            }
            return false;
        }

        // Niveles que hay debajo del área (0 si no tiene subáreas)
        private static int AlturaDelSubarbol(int area, Dictionary<int, int?> padres)
        {
            var hijos = padres.ToLookup(p => p.Value, p => p.Key);
            var visitadas = new HashSet<int> { area };

            int Altura(int nodo)
            {
                var maxima = 0;
                foreach (var hijo in hijos[nodo])
                    if (visitadas.Add(hijo))
                        maxima = Math.Max(maxima, 1 + Altura(hijo));
                return maxima;
            }

            return Altura(area);
        }

        private async Task<AreaDto> ObtenerAsync(int id)
        {
            return (await ListarAsync()).First(a => a.Id == id);
        }
    }
}
