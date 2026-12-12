using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using SistemaSolicitudesApplication.Common;
using SistemaSolicitudesApplication.Common.Interfaces;
using SistemaSolicitudesCore.Entidades.Auditoria;
using SistemaSolicitudesCore.Entidades.Catalogos;
using SistemaSolicitudesCore.Entidades.Inventario;
using SistemaSolicitudesCore.Entidades.Usuarios;

namespace SistemaSolicitudesApplication.Catalogos
{
    public class CatalogoItemDto
    {
        public int Id { get; set; }
        public string Nombre { get; set; } = string.Empty;
        public bool? Activo { get; set; }                     // solo tipos de servicio, categorías y lugares
        public string? Ubicacion { get; set; }                // solo edificios
        public string? Descripcion { get; set; }              // solo edificios
        public int? EdificioId { get; set; }                  // solo lugares
        public string? Edificio { get; set; }                 // solo lugares: nombre del edificio
        public int EnUso { get; set; }                        // registros que lo usan: si es mayor que 0 no se puede eliminar
    }

    public class GuardarCatalogoDto
    {
        [Required(ErrorMessage = "Escribe el nombre.")]
        public string Nombre { get; set; } = string.Empty;
        public bool? Activo { get; set; }                     // se ignora en los catálogos que no lo tienen
        public string? Ubicacion { get; set; }
        public string? Descripcion { get; set; }
        public int? EdificioId { get; set; }                  // solo lugares: obligatorio al crear; al editar, sin él se queda el actual
    }

    public interface ICatalogoAdminService
    {
        // catalogo: edificios, lugares, tipos-servicio, categorias, condiciones o estados
        Task<ResultadoServicio<List<CatalogoItemDto>>> ListarAsync(string catalogo);
        Task<ResultadoServicio<CatalogoItemDto>> CrearAsync(string catalogo, GuardarCatalogoDto datos);
        Task<ResultadoServicio<CatalogoItemDto>> ActualizarAsync(string catalogo, int id, GuardarCatalogoDto datos);
        Task<ResultadoServicio> EliminarAsync(string catalogo, int id);
    }

    // Administración de los catálogos (RF-004): edificios, lugares (aulas, laboratorios... de cada edificio), tipos de servicio, categorías y las condiciones y estados de herramienta. Solo
    // SUPER_ADMIN. Lo que ya usa algún registro no se elimina (los tipos de servicio y las categorías se desactivan); el estado "Activa"
    // de las herramientas no se renombra ni se elimina porque la lógica de préstamos lo necesita
    public class CatalogoAdminService : ICatalogoAdminService
    {
        private const int MaximoUbicacion = 100;

        private readonly IAplicacionDbContext _context;
        private readonly TimeProvider _reloj;
        private readonly IUsuarioActual _usuario;

        public CatalogoAdminService(IAplicacionDbContext context, TimeProvider reloj, IUsuarioActual usuario)
        {
            _context = context;
            _reloj = reloj;
            _usuario = usuario;
        }

        private sealed record Definicion(string Clave, int MaximoNombre, bool TieneActivo);

        private static readonly Definicion Edificios = new("edificios", 50, false);
        private static readonly Definicion Lugares = new("lugares", 100, true);
        private static readonly Definicion Tipos = new("tipos-servicio", 50, true);
        private static readonly Definicion Categorias = new("categorias", 50, true);
        private static readonly Definicion Condiciones = new("condiciones", 20, false);
        private static readonly Definicion Estados = new("estados", 20, false);

        private static Definicion? Buscar(string? catalogo) => catalogo?.Trim().ToLowerInvariant() switch
        {
            "edificios" => Edificios,
            "lugares" => Lugares,
            "tipos-servicio" => Tipos,
            "categorias" => Categorias,
            "condiciones" => Condiciones,
            "estados" => Estados,
            _ => null
        };

        private const string MensajeNoExiste = "El catálogo debe ser edificios, lugares, tipos-servicio, categorias, condiciones o estados.";

        private static ResultadoServicio<T> NoExiste<T>() => ResultadoServicio<T>.NoEncontrado(MensajeNoExiste);

        // ---------- Listar ----------

        public async Task<ResultadoServicio<List<CatalogoItemDto>>> ListarAsync(string catalogo)
        {
            var (error, _) = await AccesoPorRol.ComprobarAsync(_context, _usuario, Rol.SuperAdmin, "Solo el administrador gestiona los catálogos.");
            if (error is not null) return ResultadoServicio<List<CatalogoItemDto>>.DesdeError(error);
            if (Buscar(catalogo) is not { } def) return NoExiste<List<CatalogoItemDto>>();

            var items = def.Clave switch
            {
                "edificios" => await _context.Edificios.AsNoTracking().OrderBy(e => e.Nombre).Select(e => new CatalogoItemDto { Id = e.Id, Nombre = e.Nombre, Ubicacion = e.Ubicacion, Descripcion = e.Descripcion }).ToListAsync(),
                "lugares" => await _context.Lugares.AsNoTracking().OrderBy(l => l.Edificio!.Nombre).ThenBy(l => l.Nombre).Select(l => new CatalogoItemDto { Id = l.Id, Nombre = l.Nombre, Activo = l.Activo, EdificioId = l.EdificioId, Edificio = l.Edificio!.Nombre }).ToListAsync(),
                "tipos-servicio" => await _context.TiposDeServicio.AsNoTracking().OrderBy(t => t.Nombre).Select(t => new CatalogoItemDto { Id = t.Id, Nombre = t.Nombre, Activo = t.Activo }).ToListAsync(),
                "categorias" => await _context.Categorias.AsNoTracking().OrderBy(c => c.Nombre).Select(c => new CatalogoItemDto { Id = c.Id, Nombre = c.Nombre, Activo = c.Activo }).ToListAsync(),
                "condiciones" => await _context.CondicionesHerramienta.AsNoTracking().OrderBy(c => c.Nombre).Select(c => new CatalogoItemDto { Id = c.Id, Nombre = c.Nombre }).ToListAsync(),
                _ => await _context.EstadosHerramienta.AsNoTracking().OrderBy(e => e.Nombre).Select(e => new CatalogoItemDto { Id = e.Id, Nombre = e.Nombre }).ToListAsync()
            };
            // Un solo conteo agrupado por catálogo, no una consulta por fila
            var usos = await EnUsoPorIdAsync(def);
            foreach (var item in items) item.EnUso = usos.GetValueOrDefault(item.Id);
            return ResultadoServicio<List<CatalogoItemDto>>.Ok(items);
        }

        // ---------- Crear y actualizar ----------

        public async Task<ResultadoServicio<CatalogoItemDto>> CrearAsync(string catalogo, GuardarCatalogoDto datos)
        {
            var (error, usuarioId) = await AccesoPorRol.ComprobarAsync(_context, _usuario, Rol.SuperAdmin, "Solo el administrador gestiona los catálogos.");
            if (error is not null) return ResultadoServicio<CatalogoItemDto>.DesdeError(error);
            if (Buscar(catalogo) is not { } def) return NoExiste<CatalogoItemDto>();
            var errorDatos = await ValidarAsync(def, datos, idActual: null);
            if (errorDatos is not null) return ResultadoServicio<CatalogoItemDto>.DesdeError(errorDatos);

            var nombre = datos.Nombre.Trim();
            object entidad = def.Clave switch
            {
                "edificios" => new Edificio { Nombre = nombre, Ubicacion = Opcional(datos.Ubicacion), Descripcion = Opcional(datos.Descripcion) },
                "lugares" => new Lugar { Nombre = nombre, EdificioId = datos.EdificioId!.Value, Activo = datos.Activo ?? true },
                "tipos-servicio" => new TipoServicio { Nombre = nombre, Activo = datos.Activo ?? true },
                "categorias" => new Categoria { Nombre = nombre, Activo = datos.Activo ?? true },
                "condiciones" => new CondicionHerramienta { Nombre = nombre },
                _ => new EstadoHerramienta { Nombre = nombre }
            };
            switch (entidad)
            {
                case Edificio e: _context.Edificios.Add(e); break;
                case Lugar l: _context.Lugares.Add(l); break;
                case TipoServicio t: _context.TiposDeServicio.Add(t); break;
                case Categoria c: _context.Categorias.Add(c); break;
                case CondicionHerramienta c: _context.CondicionesHerramienta.Add(c); break;
                case EstadoHerramienta e: _context.EstadosHerramienta.Add(e); break;
            }

            // El Id nace al guardar y la bitácora lo necesita: dos guardados en una transacción
            await using var transaccion = await _context.Database.BeginTransactionAsync();
            int id;
            try
            {
                await _context.SaveChangesAsync();
                id = (int)(entidad.GetType().GetProperty("Id")!.GetValue(entidad)!);
                await RegistrarAsync(def, id, AccionBitacora.CatalogoCreado, usuarioId, nombre);
                await transaccion.CommitAsync();
            }
            catch (LlaveDuplicadaException)
            {
                return ResultadoServicio<CatalogoItemDto>.Conflicto("Ya existe un elemento con ese nombre.");
            }
            return await LeerAsync(def, id);
        }

        public async Task<ResultadoServicio<CatalogoItemDto>> ActualizarAsync(string catalogo, int id, GuardarCatalogoDto datos)
        {
            var (error, usuarioId) = await AccesoPorRol.ComprobarAsync(_context, _usuario, Rol.SuperAdmin, "Solo el administrador gestiona los catálogos.");
            if (error is not null) return ResultadoServicio<CatalogoItemDto>.DesdeError(error);
            if (Buscar(catalogo) is not { } def) return NoExiste<CatalogoItemDto>();
            var errorDatos = await ValidarAsync(def, datos, id);
            if (errorDatos is not null) return ResultadoServicio<CatalogoItemDto>.DesdeError(errorDatos);

            var nombre = datos.Nombre.Trim();
            var antes = await NombreActualAsync(def, id);
            if (antes is null) return ResultadoServicio<CatalogoItemDto>.NoEncontrado($"No existe el elemento {id}.");
            // El estado Activa es el que deja prestar una herramienta: si se renombrara, nada se podría prestar
            if (def == Estados && EsActiva(antes) && !string.Equals(antes, nombre, StringComparison.Ordinal))
                return ResultadoServicio<CatalogoItemDto>.Conflicto($"El estado \"{Herramienta.EstadoActiva}\" no se puede renombrar: los préstamos dependen de él.");

            // Lo que cambió además del nombre va al detalle de la bitácora (mover un lugar de edificio, activar o desactivar)
            var cambios = new List<string>();
            void CambioDeActivo(bool antes, bool despues)
            {
                if (antes != despues) cambios.Add(despues ? "activado" : "desactivado");
            }

            switch (def.Clave)
            {
                case "edificios":
                    var e = await _context.Edificios.FirstAsync(x => x.Id == id);
                    e.Nombre = nombre; e.Ubicacion = Opcional(datos.Ubicacion); e.Descripcion = Opcional(datos.Descripcion);
                    break;
                case "lugares":
                    var l = await _context.Lugares.FirstAsync(x => x.Id == id);
                    // Las solicitudes que ya lo usan quedaron en su edificio: si cambiara, apuntarían a un lugar de otro edificio
                    if (datos.EdificioId is { } nuevoEdificio && nuevoEdificio != l.EdificioId)
                    {
                        var usos = await EnUsoAsync(def, id);
                        if (usos > 0)
                            return ResultadoServicio<CatalogoItemDto>.Conflicto(
                                $"Lo usan {usos} solicitud(es): no puede cambiar de edificio. Desactívalo y crea uno nuevo en el otro edificio.");
                        var nombres = await _context.Edificios.AsNoTracking().Where(x => x.Id == l.EdificioId || x.Id == nuevoEdificio)
                            .ToDictionaryAsync(x => x.Id, x => x.Nombre);
                        cambios.Add($"edificio: {nombres[l.EdificioId]} -> {nombres[nuevoEdificio]}");
                        l.EdificioId = nuevoEdificio;
                    }
                    l.Nombre = nombre;
                    CambioDeActivo(l.Activo, datos.Activo ?? l.Activo);
                    l.Activo = datos.Activo ?? l.Activo;
                    break;
                case "tipos-servicio":
                    var t = await _context.TiposDeServicio.FirstAsync(x => x.Id == id);
                    t.Nombre = nombre;
                    CambioDeActivo(t.Activo, datos.Activo ?? t.Activo);
                    t.Activo = datos.Activo ?? t.Activo;
                    break;
                case "categorias":
                    var c = await _context.Categorias.FirstAsync(x => x.Id == id);
                    c.Nombre = nombre;
                    CambioDeActivo(c.Activo, datos.Activo ?? c.Activo);
                    c.Activo = datos.Activo ?? c.Activo;
                    break;
                case "condiciones":
                    (await _context.CondicionesHerramienta.FirstAsync(x => x.Id == id)).Nombre = nombre;
                    break;
                default:
                    (await _context.EstadosHerramienta.FirstAsync(x => x.Id == id)).Nombre = nombre;
                    break;
            }

            _context.Bitacora.Add(RegistroBitacora.Crear(EntidadBitacora.Catalogo, Clave(def, id), AccionBitacora.CatalogoActualizado, usuarioId, Ahora(),
                string.Join("; ", [antes == nombre ? nombre : $"{antes} -> {nombre}", .. cambios])));
            try
            {
                await _context.SaveChangesAsync();
            }
            catch (LlaveDuplicadaException)
            {
                return ResultadoServicio<CatalogoItemDto>.Conflicto("Ya existe un elemento con ese nombre.");
            }
            return await LeerAsync(def, id);
        }

        // ---------- Eliminar ----------

        public async Task<ResultadoServicio> EliminarAsync(string catalogo, int id)
        {
            var (error, usuarioId) = await AccesoPorRol.ComprobarAsync(_context, _usuario, Rol.SuperAdmin, "Solo el administrador gestiona los catálogos.");
            if (error is not null) return error;
            if (Buscar(catalogo) is not { } def)
                return ResultadoServicio.NoEncontrado(MensajeNoExiste);

            var nombre = await NombreActualAsync(def, id);
            if (nombre is null) return ResultadoServicio.NoEncontrado($"No existe el elemento {id}.");
            if (def == Estados && EsActiva(nombre))
                return ResultadoServicio.Conflicto($"El estado \"{Herramienta.EstadoActiva}\" no se puede eliminar: los préstamos dependen de él.");

            var enUso = await EnUsoAsync(def, id);
            if (enUso > 0)
                return ResultadoServicio.Conflicto(def.TieneActivo
                    ? $"Lo usan {enUso} registro(s). Desactívalo en lugar de eliminarlo."
                    : def == Edificios
                        ? $"Lo usan {enUso} registro(s) entre áreas, solicitudes y lugares. Cámbialos o elimínalos antes de eliminarlo."
                        : $"Lo usan {enUso} registro(s). Cámbialos antes de eliminarlo.");

            switch (def.Clave)
            {
                case "edificios": _context.Edificios.Remove(await _context.Edificios.FirstAsync(x => x.Id == id)); break;
                case "lugares": _context.Lugares.Remove(await _context.Lugares.FirstAsync(x => x.Id == id)); break;
                case "tipos-servicio": _context.TiposDeServicio.Remove(await _context.TiposDeServicio.FirstAsync(x => x.Id == id)); break;
                case "categorias": _context.Categorias.Remove(await _context.Categorias.FirstAsync(x => x.Id == id)); break;
                case "condiciones": _context.CondicionesHerramienta.Remove(await _context.CondicionesHerramienta.FirstAsync(x => x.Id == id)); break;
                default: _context.EstadosHerramienta.Remove(await _context.EstadosHerramienta.FirstAsync(x => x.Id == id)); break;
            }
            _context.Bitacora.Add(RegistroBitacora.Crear(EntidadBitacora.Catalogo, Clave(def, id), AccionBitacora.CatalogoEliminado, usuarioId, Ahora(), nombre));
            try
            {
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateException)
            {
                // Una llave foránea que esta revisión no contó: la base no deja borrar
                return ResultadoServicio.Conflicto("Todavía hay registros que lo usan.");
            }
            return ResultadoServicio.Ok();
        }

        // ---------- Auxiliares ----------

        private DateTime Ahora() => _reloj.GetLocalNow().DateTime;

        private static string Clave(Definicion def, int id) => $"{def.Clave}:{id}";

        private static bool EsActiva(string nombre) => string.Equals(nombre.Trim(), Herramienta.EstadoActiva, StringComparison.OrdinalIgnoreCase);

        private static string? Opcional(string? texto) => string.IsNullOrWhiteSpace(texto) ? null : texto.Trim();

        private async Task RegistrarAsync(Definicion def, int id, string accion, int usuarioId, string detalle)
        {
            _context.Bitacora.Add(RegistroBitacora.Crear(EntidadBitacora.Catalogo, Clave(def, id), accion, usuarioId, Ahora(), detalle));
            await _context.SaveChangesAsync();
        }

        private async Task<ResultadoServicio?> ValidarAsync(Definicion def, GuardarCatalogoDto datos, int? idActual)
        {
            var nombre = datos.Nombre?.Trim();
            if (string.IsNullOrEmpty(nombre)) return ResultadoServicio.Invalido("Escribe el nombre.");
            if (nombre.Length > def.MaximoNombre) return ResultadoServicio.Invalido($"El nombre no puede pasar de {def.MaximoNombre} caracteres.");
            if ((datos.Ubicacion?.Trim().Length ?? 0) > MaximoUbicacion) return ResultadoServicio.Invalido($"La ubicación no puede pasar de {MaximoUbicacion} caracteres.");
            if ((datos.Descripcion?.Trim().Length ?? 0) > MaximoUbicacion) return ResultadoServicio.Invalido($"La descripción no puede pasar de {MaximoUbicacion} caracteres.");

            // Un lugar vive en un edificio: al crear hay que decir cuál; al editar, sin él se queda el actual
            int? edificioDelLugar = null;
            if (def == Lugares)
            {
                if (datos.EdificioId is { } edificioId)
                {
                    if (!await _context.Edificios.AnyAsync(e => e.Id == edificioId))
                        return ResultadoServicio.Invalido("El edificio seleccionado no existe.");
                    edificioDelLugar = edificioId;
                }
                else if (idActual is null)
                    return ResultadoServicio.Invalido("Selecciona el edificio del lugar.");
                else
                    edificioDelLugar = await _context.Lugares.Where(x => x.Id == idActual).Select(x => (int?)x.EdificioId).FirstOrDefaultAsync();
            }

            // SQL Server compara sin distinguir mayúsculas; los índices únicos lo respaldan donde existen.
            // Los lugares solo no se repiten dentro de su edificio
            var minusculas = nombre.ToLower();
            var repetido = def.Clave switch
            {
                "edificios" => await _context.Edificios.AnyAsync(x => x.Nombre.ToLower() == minusculas && x.Id != idActual),
                "lugares" => await _context.Lugares.AnyAsync(x => x.EdificioId == edificioDelLugar && x.Nombre.ToLower() == minusculas && x.Id != idActual),
                "tipos-servicio" => await _context.TiposDeServicio.AnyAsync(x => x.Nombre.ToLower() == minusculas && x.Id != idActual),
                "categorias" => await _context.Categorias.AnyAsync(x => x.Nombre.ToLower() == minusculas && x.Id != idActual),
                "condiciones" => await _context.CondicionesHerramienta.AnyAsync(x => x.Nombre.ToLower() == minusculas && x.Id != idActual),
                _ => await _context.EstadosHerramienta.AnyAsync(x => x.Nombre.ToLower() == minusculas && x.Id != idActual)
            };
            return repetido ? ResultadoServicio.Conflicto("Ya existe un elemento con ese nombre.") : null;
        }

        private async Task<string?> NombreActualAsync(Definicion def, int id) => def.Clave switch
        {
            "edificios" => await _context.Edificios.AsNoTracking().Where(x => x.Id == id).Select(x => x.Nombre).FirstOrDefaultAsync(),
            "lugares" => await _context.Lugares.AsNoTracking().Where(x => x.Id == id).Select(x => x.Nombre).FirstOrDefaultAsync(),
            "tipos-servicio" => await _context.TiposDeServicio.AsNoTracking().Where(x => x.Id == id).Select(x => x.Nombre).FirstOrDefaultAsync(),
            "categorias" => await _context.Categorias.AsNoTracking().Where(x => x.Id == id).Select(x => x.Nombre).FirstOrDefaultAsync(),
            "condiciones" => await _context.CondicionesHerramienta.AsNoTracking().Where(x => x.Id == id).Select(x => x.Nombre).FirstOrDefaultAsync(),
            _ => await _context.EstadosHerramienta.AsNoTracking().Where(x => x.Id == id).Select(x => x.Nombre).FirstOrDefaultAsync()
        };

        // Cuántos registros usan el elemento (cuentan también los que el catálogo no muestra)
        private async Task<int> EnUsoAsync(Definicion def, int id) => def.Clave switch
        {
            "edificios" => await _context.Areas.CountAsync(a => a.EdificioId == id) + await _context.Solicitudes.CountAsync(s => s.EdificioId == id)
                + await _context.Lugares.CountAsync(l => l.EdificioId == id),
            "lugares" => await _context.Solicitudes.CountAsync(s => s.LugarId == id),
            "tipos-servicio" => await _context.OrdenesDeTrabajo.CountAsync(o => o.TipoServicioId == id),
            "categorias" => await _context.Materiales.CountAsync(m => m.CategoriaId == id) + await _context.Herramientas.CountAsync(h => h.CategoriaId == id),
            "condiciones" => await _context.Herramientas.CountAsync(h => h.CondicionId == id),
            _ => await _context.Herramientas.CountAsync(h => h.EstadoActualId == id)
        };

        // Cuántos registros usan cada elemento del catálogo (Id -> cantidad), contados con una consulta agrupada por tabla que lo usa
        private async Task<Dictionary<int, int>> EnUsoPorIdAsync(Definicion def)
        {
            var conteos = def.Clave switch
            {
                "edificios" => (await _context.Areas.Where(a => a.EdificioId != null).GroupBy(a => a.EdificioId!.Value).Select(g => new { Id = g.Key, N = g.Count() }).ToListAsync())
                    .Concat(await _context.Solicitudes.Where(s => s.EdificioId != null).GroupBy(s => s.EdificioId!.Value).Select(g => new { Id = g.Key, N = g.Count() }).ToListAsync())
                    .Concat(await _context.Lugares.GroupBy(l => l.EdificioId).Select(g => new { Id = g.Key, N = g.Count() }).ToListAsync()),
                "lugares" => await _context.Solicitudes.Where(s => s.LugarId != null).GroupBy(s => s.LugarId!.Value).Select(g => new { Id = g.Key, N = g.Count() }).ToListAsync(),
                "tipos-servicio" => await _context.OrdenesDeTrabajo.GroupBy(o => o.TipoServicioId).Select(g => new { Id = g.Key, N = g.Count() }).ToListAsync(),
                "categorias" => (await _context.Materiales.Where(m => m.CategoriaId != null).GroupBy(m => m.CategoriaId!.Value).Select(g => new { Id = g.Key, N = g.Count() }).ToListAsync())
                    .Concat(await _context.Herramientas.Where(h => h.CategoriaId != null).GroupBy(h => h.CategoriaId!.Value).Select(g => new { Id = g.Key, N = g.Count() }).ToListAsync()),
                "condiciones" => await _context.Herramientas.GroupBy(h => h.CondicionId).Select(g => new { Id = g.Key, N = g.Count() }).ToListAsync(),
                _ => await _context.Herramientas.GroupBy(h => h.EstadoActualId).Select(g => new { Id = g.Key, N = g.Count() }).ToListAsync()
            };
            return conteos.GroupBy(c => c.Id).ToDictionary(g => g.Key, g => g.Sum(c => c.N));
        }

        private async Task<ResultadoServicio<CatalogoItemDto>> LeerAsync(Definicion def, int id)
        {
            var lista = await ListarAsync(def.Clave);   // son catálogos de decenas de filas: con los conteos agrupados es una sola pasada
            var item = lista.Valor?.FirstOrDefault(i => i.Id == id);
            return item is null ? ResultadoServicio<CatalogoItemDto>.NoEncontrado($"No existe el elemento {id}.") : ResultadoServicio<CatalogoItemDto>.Ok(item);
        }
    }
}
