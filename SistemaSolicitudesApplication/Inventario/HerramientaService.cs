using Microsoft.EntityFrameworkCore;
using SistemaSolicitudesApplication.Common;
using SistemaSolicitudesApplication.Common.Interfaces;
using SistemaSolicitudesCore.Entidades.Auditoria;
using SistemaSolicitudesCore.Entidades.Inventario;
using SistemaSolicitudesCore.Entidades.Ordenes;
using SistemaSolicitudesCore.Entidades.Usuarios;

namespace SistemaSolicitudesApplication.Inventario
{
    public interface IHerramientaService
    {
        Task<ResultadoServicio<List<HerramientaDto>>> ListarAsync(string? texto, int? areaId, int? estadoId);
        Task<ResultadoServicio<HerramientaDto>> ObtenerAsync(int id);
        Task<ResultadoServicio<HerramientaDto>> CrearAsync(CrearHerramientaDto datos);
        Task<ResultadoServicio<HerramientaDto>> ActualizarAsync(int id, ActualizarHerramientaDto datos);
        Task<ResultadoServicio<HerramientaDto>> AjustarPiezasAsync(int id, AjustarPiezasDto datos);
    }

    // Catálogo de herramientas (RF-005) y altas o bajas de piezas con motivo (RF-024). Ver, solo SUPER_ADMIN, el Encargado y el técnico;
    // cambiar, solo el administrador. Los préstamos son de PrestamoService
    public class HerramientaService : IHerramientaService
    {
        private const int MaximoTexto = 20;           // varchar(20) en la base
        private const int MaximoMotivo = 200;
        private const int MaximoPiezas = 100_000;
        private const decimal MaximoValor = 99_999_999.99m;

        private readonly IAplicacionDbContext _context;
        private readonly TimeProvider _reloj;
        private readonly IUsuarioActual _usuario;

        public HerramientaService(IAplicacionDbContext context, TimeProvider reloj, IUsuarioActual usuario)
        {
            _context = context;
            _reloj = reloj;
            _usuario = usuario;
        }

        private DateTime Ahora() => _reloj.GetLocalNow().DateTime;

        // ---------- Consultas ----------

        public async Task<ResultadoServicio<List<HerramientaDto>>> ListarAsync(string? texto, int? areaId, int? estadoId)
        {
            var (error, _) = await AccesoPorRol.ComprobarAsync(_context, _usuario, Rol.VenInventario, "Tu rol no puede consultar las herramientas.");
            if (error is not null) return ResultadoServicio<List<HerramientaDto>>.DesdeError(error);

            var consulta = _context.Herramientas.AsNoTracking().AsQueryable();
            if (areaId is { } area) consulta = consulta.Where(h => h.AreaId == area);
            if (estadoId is { } estado) consulta = consulta.Where(h => h.EstadoActualId == estado);
            if (!string.IsNullOrWhiteSpace(texto))
            {
                var buscado = texto.Trim();
                consulta = consulta.Where(h => h.Nombre_Herramientas.Contains(buscado) || h.Marca.Contains(buscado) ||
                    (h.Numero_Serie != null && h.Numero_Serie.Contains(buscado)));
            }

            var herramientas = await Proyectar(consulta).OrderBy(h => h.Nombre).ThenBy(h => h.Id).ToListAsync();
            return ResultadoServicio<List<HerramientaDto>>.Ok(herramientas);
        }

        public async Task<ResultadoServicio<HerramientaDto>> ObtenerAsync(int id)
        {
            var (error, _) = await AccesoPorRol.ComprobarAsync(_context, _usuario, Rol.VenInventario, "Tu rol no puede consultar las herramientas.");
            if (error is not null) return ResultadoServicio<HerramientaDto>.DesdeError(error);

            return await LeerAsync(id);
        }

        // ---------- Cambios ----------

        public async Task<ResultadoServicio<HerramientaDto>> CrearAsync(CrearHerramientaDto datos)
        {
            var (error, usuarioId) = await AccesoPorRol.ComprobarAsync(_context, _usuario, Rol.AdministranInventario, "Solo el administrador gestiona las herramientas.");
            if (error is not null) return ResultadoServicio<HerramientaDto>.DesdeError(error);

            var errorDatos = await ValidarAsync(datos.Nombre, datos.Marca, datos.NumeroSerie, datos.Cantidad, datos.ValorReposicion,
                datos.CondicionId, datos.EstadoId, datos.AreaId, datos.CategoriaId);
            if (errorDatos is not null) return ResultadoServicio<HerramientaDto>.DesdeError(errorDatos);
            // Sin número de serie puede nacer con 0 piezas (las trae una compra); con número de serie es una pieza única
            if (!string.IsNullOrWhiteSpace(datos.NumeroSerie) && datos.Cantidad != 1)
                return ResultadoServicio<HerramientaDto>.Invalido("Una herramienta con número de serie se da de alta con su única pieza.");
            if (datos.FechaAdquisicion == default || datos.FechaAdquisicion.Date > Ahora().Date)
                return ResultadoServicio<HerramientaDto>.Invalido("La fecha de adquisición no es válida.");

            var ahora = Ahora();
            var herramienta = Herramienta.Crear(datos.Nombre, datos.Marca ?? string.Empty, datos.NumeroSerie, datos.Cantidad, datos.ValorReposicion,
                datos.FechaAdquisicion, datos.CondicionId, datos.EstadoId, datos.AreaId, datos.CategoriaId, ahora, usuarioId);
            _context.Herramientas.Add(herramienta);

            // El Id nace al guardar y la bitácora lo necesita: dos guardados en una transacción
            await using var transaccion = await _context.Database.BeginTransactionAsync();
            await _context.SaveChangesAsync();
            Registrar(herramienta.Cod_Herramientas, AccionBitacora.HerramientaCreada, usuarioId, $"{herramienta.Nombre_Herramientas} x {herramienta.Cantidad}");
            await _context.SaveChangesAsync();
            await transaccion.CommitAsync();

            return await LeerAsync(herramienta.Cod_Herramientas);
        }

        public async Task<ResultadoServicio<HerramientaDto>> ActualizarAsync(int id, ActualizarHerramientaDto datos)
        {
            var (error, usuarioId) = await AccesoPorRol.ComprobarAsync(_context, _usuario, Rol.AdministranInventario, "Solo el administrador gestiona las herramientas.");
            if (error is not null) return ResultadoServicio<HerramientaDto>.DesdeError(error);

            var herramienta = await _context.Herramientas.FirstOrDefaultAsync(h => h.Cod_Herramientas == id);
            if (herramienta is null)
                return ResultadoServicio<HerramientaDto>.NoEncontrado($"No existe la herramienta {id}.");

            // Con el total actual: el número de serie solo vale con una pieza (o ninguna, si se perdieron todas)
            var errorDatos = await ValidarAsync(datos.Nombre, datos.Marca, datos.NumeroSerie, herramienta.Cantidad, datos.ValorReposicion,
                datos.CondicionId, datos.EstadoId, datos.AreaId, datos.CategoriaId);
            if (errorDatos is not null) return ResultadoServicio<HerramientaDto>.DesdeError(errorDatos);

            herramienta.ActualizarDatos(datos.Nombre, datos.Marca ?? string.Empty, datos.NumeroSerie, datos.ValorReposicion,
                datos.CondicionId, datos.EstadoId, datos.AreaId, datos.CategoriaId);
            Registrar(id, AccionBitacora.HerramientaActualizada, usuarioId, null);
            try
            {
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateConcurrencyException)
            {
                return ResultadoServicio<HerramientaDto>.Conflicto("La herramienta cambió mientras la editabas. Actualiza e inténtalo de nuevo.");
            }
            return await LeerAsync(id);
        }

        public async Task<ResultadoServicio<HerramientaDto>> AjustarPiezasAsync(int id, AjustarPiezasDto datos)
        {
            // Las lecturas dentro de la transacción serializable también pueden ser la víctima de un interbloqueo: se reintenta, no es un error 500
            try { return await AjustarSinInterbloqueoAsync(id, datos); }
            catch (Exception ex) when (Interbloqueo.Es(ex)) { return ResultadoServicio<HerramientaDto>.Conflicto("Otra operación está usando la herramienta. Inténtalo de nuevo."); }
        }

        private async Task<ResultadoServicio<HerramientaDto>> AjustarSinInterbloqueoAsync(int id, AjustarPiezasDto datos)
        {
            var (error, usuarioId) = await AccesoPorRol.ComprobarAsync(_context, _usuario, Rol.AdministranInventario, "Solo el administrador gestiona las herramientas.");
            if (error is not null) return ResultadoServicio<HerramientaDto>.DesdeError(error);

            var tipo = datos.Tipo?.Trim();
            var esEntrada = string.Equals(tipo, nameof(TipoMovimiento.Entrada), StringComparison.OrdinalIgnoreCase);
            if (!esEntrada && !string.Equals(tipo, nameof(TipoMovimiento.Salida), StringComparison.OrdinalIgnoreCase))
                return ResultadoServicio<HerramientaDto>.Invalido("El tipo debe ser Entrada (altas) o Salida (bajas).");
            if (datos.Cantidad is < 1 or > MaximoPiezas)
                return ResultadoServicio<HerramientaDto>.Invalido($"La cantidad debe estar entre 1 y {MaximoPiezas}.");
            var motivo = datos.Motivo?.Trim();
            if (string.IsNullOrEmpty(motivo))
                return ResultadoServicio<HerramientaDto>.Invalido("Escribe el motivo.");
            if (motivo.Length > MaximoMotivo)
                return ResultadoServicio<HerramientaDto>.Invalido($"El motivo no puede pasar de {MaximoMotivo} caracteres.");

            // Prestadas y baja van en una transacción serializable: si otra petición presta piezas a la vez, una de las dos espera o falla
            await using var transaccion = await _context.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
            var herramienta = await _context.Herramientas.FirstOrDefaultAsync(h => h.Cod_Herramientas == id);
            if (herramienta is null)
                return ResultadoServicio<HerramientaDto>.NoEncontrado($"No existe la herramienta {id}.");

            var ahora = Ahora();
            try
            {
                if (esEntrada)
                {
                    if (herramienta.Numero_Serie is not null)
                        return ResultadoServicio<HerramientaDto>.Conflicto("Una herramienta con número de serie es una sola pieza. Da de alta otra herramienta.");
                    if ((long)herramienta.Cantidad + datos.Cantidad > MaximoPiezas)
                        return ResultadoServicio<HerramientaDto>.Invalido($"No puede haber más de {MaximoPiezas} piezas.");
                    herramienta.AgregarPiezas(datos.Cantidad, ahora, usuarioId);
                }
                else
                {
                    var prestadas = await PiezasPrestadasAsync(id);
                    if (!herramienta.PuedePrestar(datos.Cantidad, prestadas))
                        return ResultadoServicio<HerramientaDto>.Conflicto(
                            $"Solo hay {herramienta.CantidadDisponible(prestadas)} pieza(s) sin prestar; las prestadas no se pueden dar de baja.");
                    herramienta.QuitarPiezas(datos.Cantidad, prestadas, ahora, usuarioId);
                }

                Registrar(id, esEntrada ? AccionBitacora.PiezasAgregadas : AccionBitacora.PiezasDadasDeBaja, usuarioId, $"{datos.Cantidad} pieza(s). {motivo}");
                await _context.SaveChangesAsync();
                await transaccion.CommitAsync();
            }
            catch (DbUpdateConcurrencyException)
            {
                return ResultadoServicio<HerramientaDto>.Conflicto("La herramienta cambió mientras la ajustabas. Actualiza e inténtalo de nuevo.");
            }
            catch (Exception ex) when (Interbloqueo.Es(ex))
            {
                return ResultadoServicio<HerramientaDto>.Conflicto("Otra operación está usando la herramienta. Inténtalo de nuevo.");
            }
            return await LeerAsync(id);
        }

        // ---------- Auxiliares ----------

        private async Task<ResultadoServicio?> ValidarAsync(string? nombre, string? marca, string? numeroSerie, int cantidad, decimal valorReposicion,
            int condicionId, int estadoId, int? areaId, int? categoriaId)
        {
            var texto = nombre?.Trim();
            if (string.IsNullOrEmpty(texto)) return ResultadoServicio.Invalido("Escribe el nombre de la herramienta.");
            if (texto.Length > MaximoTexto) return ResultadoServicio.Invalido($"El nombre no puede pasar de {MaximoTexto} caracteres.");
            if ((marca?.Trim().Length ?? 0) > MaximoTexto) return ResultadoServicio.Invalido($"La marca no puede pasar de {MaximoTexto} caracteres.");
            var serie = numeroSerie?.Trim();
            if ((serie?.Length ?? 0) > MaximoTexto) return ResultadoServicio.Invalido($"El número de serie no puede pasar de {MaximoTexto} caracteres.");
            if (cantidad < 0 || cantidad > MaximoPiezas) return ResultadoServicio.Invalido($"La cantidad debe estar entre 0 y {MaximoPiezas}.");
            if (!string.IsNullOrEmpty(serie) && cantidad > 1) return ResultadoServicio.Invalido("El número de serie solo se registra cuando hay una sola pieza.");
            if (valorReposicion < 0 || valorReposicion > MaximoValor) return ResultadoServicio.Invalido("El valor de reposición no es válido.");

            if (!await _context.CondicionesHerramienta.AnyAsync(c => c.Id == condicionId)) return ResultadoServicio.Invalido("La condición elegida no existe.");
            if (!await _context.EstadosHerramienta.AnyAsync(e => e.Id == estadoId)) return ResultadoServicio.Invalido("El estado elegido no existe.");
            if (areaId is { } area && !await _context.Areas.AnyAsync(a => a.Id == area)) return ResultadoServicio.Invalido("El área elegida no existe.");
            if (categoriaId is { } categoria && !await _context.Categorias.AnyAsync(c => c.Id == categoria)) return ResultadoServicio.Invalido("La categoría elegida no existe.");
            return null;
        }

        private Task<int> PiezasPrestadasAsync(int codHerramientas) =>
            _context.OrdenHerramientas.Where(OrdenHerramienta.SigueSinDevolver).Where(oh => oh.Cod_Herramientas == codHerramientas)
                .SumAsync(oh => oh.Cantidad_Utilizada);

        private void Registrar(int herramientaId, string accion, int usuarioId, string? detalle) =>
            _context.Bitacora.Add(RegistroBitacora.Crear(EntidadBitacora.Herramienta, herramientaId.ToString(), accion, usuarioId, Ahora(), detalle));

        private async Task<ResultadoServicio<HerramientaDto>> LeerAsync(int id)
        {
            var dto = await Proyectar(_context.Herramientas.AsNoTracking().Where(h => h.Cod_Herramientas == id)).FirstOrDefaultAsync();
            return dto is null
                ? ResultadoServicio<HerramientaDto>.NoEncontrado($"No existe la herramienta {id}.")
                : ResultadoServicio<HerramientaDto>.Ok(dto);
        }

        // Prestadas y Pedidas se cuentan con subconsultas: no dependen de haber cargado los préstamos
        private IQueryable<HerramientaDto> Proyectar(IQueryable<Herramienta> consulta) =>
            consulta.Select(h => new
            {
                Herramienta = h,
                Prestadas = _context.OrdenHerramientas
                    .Where(oh => oh.Cod_Herramientas == h.Cod_Herramientas && oh.Estado == EstadoPrestamo.Prestada)
                    .Sum(oh => (int?)oh.Cantidad_Utilizada) ?? 0,
                Pedidas = _context.OrdenHerramientas
                    .Where(oh => oh.Cod_Herramientas == h.Cod_Herramientas && oh.Estado == EstadoPrestamo.Solicitada)
                    .Sum(oh => (int?)oh.Cantidad_Utilizada) ?? 0
            }).Select(x => new HerramientaDto
            {
                Id = x.Herramienta.Cod_Herramientas,
                Nombre = x.Herramienta.Nombre_Herramientas,
                Marca = x.Herramienta.Marca,
                NumeroSerie = x.Herramienta.Numero_Serie,
                Cantidad = x.Herramienta.Cantidad,
                Prestadas = x.Prestadas,
                Disponibles = x.Herramienta.Cantidad - x.Prestadas < 0 ? 0 : x.Herramienta.Cantidad - x.Prestadas,
                Pedidas = x.Pedidas,
                ValorReposicion = x.Herramienta.ValorReposicion,
                FechaAdquisicion = x.Herramienta.Fecha_Adquisicion,
                CondicionId = x.Herramienta.CondicionId,
                Condicion = x.Herramienta.Condicion.Nombre,
                EstadoId = x.Herramienta.EstadoActualId,
                Estado = x.Herramienta.EstadoActual.Nombre,
                AreaId = x.Herramienta.AreaId,
                Area = x.Herramienta.Area == null ? null : x.Herramienta.Area.Nombre,
                CategoriaId = x.Herramienta.CategoriaId,
                Categoria = x.Herramienta.Categoria == null ? null : x.Herramienta.Categoria.Nombre
            });
    }
}
