using Microsoft.EntityFrameworkCore;
using SistemaSolicitudesApplication.Common;
using SistemaSolicitudesApplication.Common.Interfaces;
using SistemaSolicitudesCore.Entidades.Auditoria;
using SistemaSolicitudesCore.Entidades.Inventario;
using SistemaSolicitudesCore.Entidades.Usuarios;

namespace SistemaSolicitudesApplication.Inventario
{
    public interface IMaterialService
    {
        Task<ResultadoServicio<List<MaterialDto>>> ListarAsync(string? texto, string? estado);
        Task<ResultadoServicio<MaterialDto>> ObtenerAsync(int id);
        Task<ResultadoServicio<MaterialDto>> CrearAsync(CrearMaterialDto datos);
        Task<ResultadoServicio<MaterialDto>> ActualizarAsync(int id, ActualizarMaterialDto datos);
        Task<ResultadoServicio<MaterialDto>> RegistrarEntradaAsync(int id, EntradaMaterialDto datos);
    }

    // Catálogo de materiales (RF-006) y entradas de almacén (RF-024). Ver: administrador, Encargado y técnico; cambiar: el administrador.
    // La existencia solo sube con una entrada y solo baja cuando una orden consume el material (EjecucionService)
    public class MaterialService : IMaterialService
    {
        private const int MaximoCodigo = 20;
        private const int MaximoNombre = 50;
        private const int MaximoUnidad = 20;
        private const int MaximoCantidad = 1_000_000;
        private const int MaximoObservaciones = 300;

        private readonly IAplicacionDbContext _context;
        private readonly TimeProvider _reloj;
        private readonly IUsuarioActual _usuario;

        public MaterialService(IAplicacionDbContext context, TimeProvider reloj, IUsuarioActual usuario)
        {
            _context = context;
            _reloj = reloj;
            _usuario = usuario;
        }

        private DateTime Ahora() => _reloj.GetLocalNow().DateTime;

        public async Task<ResultadoServicio<List<MaterialDto>>> ListarAsync(string? texto, string? estado)
        {
            var (error, _) = await AccesoPorRol.ComprobarAsync(_context, _usuario, Rol.VenInventario, "Tu rol no puede consultar los materiales.");
            if (error is not null) return ResultadoServicio<List<MaterialDto>>.DesdeError(error);

            EstadoInventario? filtro = null;
            if (!string.IsNullOrWhiteSpace(estado))
            {
                if (!Enum.TryParse<EstadoInventario>(estado.Trim(), ignoreCase: true, out var parseado) || !Enum.IsDefined(parseado))
                    return ResultadoServicio<List<MaterialDto>>.Invalido("El estado debe ser Disponible, PorAgotarse o Agotado.");
                filtro = parseado;
            }

            var consulta = _context.Materiales.AsNoTracking().Include(m => m.Categoria).AsQueryable();
            if (!string.IsNullOrWhiteSpace(texto))
            {
                var buscado = texto.Trim();
                consulta = consulta.Where(m => m.Nombre.Contains(buscado) || m.Codigo.Contains(buscado));
            }
            // El estado se calcula con la existencia y el mínimo (no se guarda), así que el filtro lo repite en SQL
            consulta = filtro switch
            {
                EstadoInventario.Agotado => consulta.Where(m => m.CantidadDisponible <= 0),
                EstadoInventario.PorAgotarse => consulta.Where(m => m.CantidadDisponible > 0 && m.CantidadDisponible <= m.CantidadMinima),
                EstadoInventario.Disponible => consulta.Where(m => m.CantidadDisponible > m.CantidadMinima),
                _ => consulta
            };

            var materiales = await consulta.OrderBy(m => m.Nombre).ThenBy(m => m.Id).ToListAsync();
            return ResultadoServicio<List<MaterialDto>>.Ok(materiales.Select(ADto).ToList());
        }

        public async Task<ResultadoServicio<MaterialDto>> ObtenerAsync(int id)
        {
            var (error, _) = await AccesoPorRol.ComprobarAsync(_context, _usuario, Rol.VenInventario, "Tu rol no puede consultar los materiales.");
            if (error is not null) return ResultadoServicio<MaterialDto>.DesdeError(error);

            return await LeerAsync(id);
        }

        public async Task<ResultadoServicio<MaterialDto>> CrearAsync(CrearMaterialDto datos)
        {
            var (error, usuarioId) = await AccesoPorRol.ComprobarAsync(_context, _usuario, Rol.AdministranInventario, "Solo el administrador gestiona los materiales.");
            if (error is not null) return ResultadoServicio<MaterialDto>.DesdeError(error);

            var codigo = datos.Codigo?.Trim();
            if (string.IsNullOrEmpty(codigo)) return ResultadoServicio<MaterialDto>.Invalido("Escribe el código del material.");
            if (codigo.Length > MaximoCodigo) return ResultadoServicio<MaterialDto>.Invalido($"El código no puede pasar de {MaximoCodigo} caracteres.");
            var errorDatos = await ValidarAsync(datos.Nombre, datos.UnidadMedida, datos.CantidadMinima, datos.CategoriaId);
            if (errorDatos is not null) return ResultadoServicio<MaterialDto>.DesdeError(errorDatos);
            if (datos.CantidadInicial is < 0 or > MaximoCantidad)
                return ResultadoServicio<MaterialDto>.Invalido($"La cantidad inicial debe estar entre 0 y {MaximoCantidad}.");

            var buscado = codigo.ToLower();
            if (await _context.Materiales.AnyAsync(m => m.Codigo.ToLower() == buscado))
                return ResultadoServicio<MaterialDto>.Conflicto("Ya existe un material con ese código.");

            // Se da de alta en cero y la existencia inicial entra como una entrada: así el saldo siempre tiene su movimiento
            var material = Material.Crear(codigo, datos.Nombre, datos.UnidadMedida, 0, datos.CantidadMinima, datos.CategoriaId);
            _context.Materiales.Add(material);

            await using var transaccion = await _context.Database.BeginTransactionAsync();
            try
            {
                await _context.SaveChangesAsync();
                if (datos.CantidadInicial > 0)
                    material.Recibir(datos.CantidadInicial, Ahora(), usuarioId);
                Registrar(material.Id, AccionBitacora.MaterialCreado, usuarioId, $"{material.Codigo} {material.Nombre}, existencia inicial {datos.CantidadInicial}");
                await _context.SaveChangesAsync();
                await transaccion.CommitAsync();
            }
            catch (LlaveDuplicadaException)
            {
                return ResultadoServicio<MaterialDto>.Conflicto("Ya existe un material con ese código.");
            }
            return await LeerAsync(material.Id);
        }

        public async Task<ResultadoServicio<MaterialDto>> ActualizarAsync(int id, ActualizarMaterialDto datos)
        {
            var (error, usuarioId) = await AccesoPorRol.ComprobarAsync(_context, _usuario, Rol.AdministranInventario, "Solo el administrador gestiona los materiales.");
            if (error is not null) return ResultadoServicio<MaterialDto>.DesdeError(error);

            var material = await _context.Materiales.FirstOrDefaultAsync(m => m.Id == id);
            if (material is null)
                return ResultadoServicio<MaterialDto>.NoEncontrado($"No existe el material {id}.");
            var errorDatos = await ValidarAsync(datos.Nombre, datos.UnidadMedida, datos.CantidadMinima, datos.CategoriaId);
            if (errorDatos is not null) return ResultadoServicio<MaterialDto>.DesdeError(errorDatos);

            material.ActualizarDatos(datos.Nombre, datos.UnidadMedida, datos.CantidadMinima, datos.CategoriaId);
            Registrar(id, AccionBitacora.MaterialActualizado, usuarioId, null);
            try
            {
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateConcurrencyException)
            {
                return ResultadoServicio<MaterialDto>.Conflicto("El material cambió mientras lo editabas. Actualiza e inténtalo de nuevo.");
            }
            return await LeerAsync(id);
        }

        public async Task<ResultadoServicio<MaterialDto>> RegistrarEntradaAsync(int id, EntradaMaterialDto datos)
        {
            var (error, usuarioId) = await AccesoPorRol.ComprobarAsync(_context, _usuario, Rol.AdministranInventario, "Solo el administrador registra entradas de material.");
            if (error is not null) return ResultadoServicio<MaterialDto>.DesdeError(error);

            if (datos.Cantidad is < 1 or > MaximoCantidad)
                return ResultadoServicio<MaterialDto>.Invalido($"La cantidad debe estar entre 1 y {MaximoCantidad}.");
            var observaciones = datos.Observaciones?.Trim();
            if ((observaciones?.Length ?? 0) > MaximoObservaciones)
                return ResultadoServicio<MaterialDto>.Invalido($"Las observaciones no pueden pasar de {MaximoObservaciones} caracteres.");

            var material = await _context.Materiales.FirstOrDefaultAsync(m => m.Id == id);
            if (material is null)
                return ResultadoServicio<MaterialDto>.NoEncontrado($"No existe el material {id}.");
            if ((long)material.CantidadDisponible + datos.Cantidad > MaximoCantidad)
                return ResultadoServicio<MaterialDto>.Invalido($"La existencia no puede pasar de {MaximoCantidad}.");

            material.Recibir(datos.Cantidad, Ahora(), usuarioId);
            Registrar(id, AccionBitacora.EntradaDeMaterial, usuarioId,
                string.IsNullOrEmpty(observaciones) ? $"{datos.Cantidad} {material.UnidadMedida}" : $"{datos.Cantidad} {material.UnidadMedida}. {observaciones}");
            try
            {
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateConcurrencyException)
            {
                // Otra orden gastó (u otra entrada sumó) el mismo material a la vez: el saldo ya es otro
                return ResultadoServicio<MaterialDto>.Conflicto("La existencia cambió mientras registrabas la entrada. Inténtalo de nuevo.");
            }
            return await LeerAsync(id);
        }

        // ---------- Auxiliares ----------

        private async Task<ResultadoServicio?> ValidarAsync(string? nombre, string? unidad, int cantidadMinima, int? categoriaId)
        {
            var texto = nombre?.Trim();
            if (string.IsNullOrEmpty(texto)) return ResultadoServicio.Invalido("Escribe el nombre del material.");
            if (texto.Length > MaximoNombre) return ResultadoServicio.Invalido($"El nombre no puede pasar de {MaximoNombre} caracteres.");
            var medida = unidad?.Trim();
            if (string.IsNullOrEmpty(medida)) return ResultadoServicio.Invalido("Escribe la unidad de medida.");
            if (medida.Length > MaximoUnidad) return ResultadoServicio.Invalido($"La unidad de medida no puede pasar de {MaximoUnidad} caracteres.");
            if (cantidadMinima is < 0 or > MaximoCantidad) return ResultadoServicio.Invalido($"La cantidad mínima debe estar entre 0 y {MaximoCantidad}.");
            if (categoriaId is { } categoria && !await _context.Categorias.AnyAsync(c => c.Id == categoria))
                return ResultadoServicio.Invalido("La categoría elegida no existe.");
            return null;
        }

        private void Registrar(int materialId, string accion, int usuarioId, string? detalle) =>
            _context.Bitacora.Add(RegistroBitacora.Crear(EntidadBitacora.Material, materialId.ToString(), accion, usuarioId, Ahora(), detalle));

        private async Task<ResultadoServicio<MaterialDto>> LeerAsync(int id)
        {
            var material = await _context.Materiales.AsNoTracking().Include(m => m.Categoria).FirstOrDefaultAsync(m => m.Id == id);
            return material is null
                ? ResultadoServicio<MaterialDto>.NoEncontrado($"No existe el material {id}.")
                : ResultadoServicio<MaterialDto>.Ok(ADto(material));
        }

        private static MaterialDto ADto(Material m) => new()
        {
            Id = m.Id,
            Codigo = m.Codigo,
            Nombre = m.Nombre,
            UnidadMedida = m.UnidadMedida,
            CantidadDisponible = m.CantidadDisponible,
            CantidadMinima = m.CantidadMinima,
            Estado = m.EstadoInventario.ToString(),
            CategoriaId = m.CategoriaId,
            Categoria = m.Categoria?.Nombre
        };
    }
}
