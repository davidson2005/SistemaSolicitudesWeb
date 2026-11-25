using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using SistemaSolicitudesApplication.Common;
using SistemaSolicitudesApplication.Common.Interfaces;
using SistemaSolicitudesCore.Entidades.Auditoria;
using SistemaSolicitudesCore.Entidades.Inventario;
using SistemaSolicitudesCore.Entidades.Ordenes;
using SistemaSolicitudesCore.Entidades.Usuarios;

namespace SistemaSolicitudesApplication.Ordenes
{
    public interface IEjecucionService
    {
        Task<ResultadoServicio> PausarAsync(int numControl, string? motivo);
        Task<ResultadoServicio> ReanudarAsync(int numControl);
        Task<ResultadoServicio> FinalizarAsync(int numControl, string? trabajoRealizado, IReadOnlyList<MaterialUsadoDto>? materiales = null);
    }

    // Las acciones de quien ejecuta la orden (el técnico asignado, o el jefe ejecutor si es externa): pausar, reanudar y finalizar.
    // Cada una deja en la bitácora quién y cuándo. Al finalizar se descuenta del almacén el material declarado
    public class EjecucionService : IEjecucionService
    {
        private const int MaximoMotivo = 500;
        private const int MaximoTrabajoRealizado = 1000;
        private const int MaximoMateriales = 30;
        private const string MensajeSesionAnterior = "Tu sesión es anterior a este cambio. Vuelve a iniciar sesión.";

        private readonly IAplicacionDbContext _context;
        private readonly TimeProvider _reloj;
        private readonly IUsuarioActual _usuario;
        private readonly ILogger<EjecucionService> _logger;

        public EjecucionService(IAplicacionDbContext context, TimeProvider reloj, IUsuarioActual usuario, ILogger<EjecucionService> logger)
        {
            _context = context;
            _reloj = reloj;
            _usuario = usuario;
            _logger = logger;
        }

        private DateTime Ahora() => _reloj.GetLocalNow().DateTime;

        // EnProceso -> EnPausa, con el motivo en la bitácora (falta de refacciones, de permisos, etc.)
        public async Task<ResultadoServicio> PausarAsync(int numControl, string? motivo)
        {
            var texto = motivo?.Trim();
            if (string.IsNullOrEmpty(texto))
                return ResultadoServicio.Invalido("Escribe el motivo de la pausa.");
            if (texto.Length > MaximoMotivo)
                return ResultadoServicio.Invalido($"El motivo no puede pasar de {MaximoMotivo} caracteres.");

            var (error, orden, usuarioId) = await CargarOrdenPropiaAsync(numControl, EstadoOrden.EnProceso,
                "Solo se puede pausar una orden en proceso.");
            if (error is not null) return error;

            orden!.Estado = EstadoOrden.EnPausa;
            _context.Bitacora.Add(RegistroBitacora.Crear(EntidadBitacora.Orden, orden.Num_control.ToString(),
                AccionBitacora.ReparacionPausada, usuarioId, Ahora(), texto));
            return await GuardarAsync(numControl);
        }

        // EnPausa -> EnProceso
        public async Task<ResultadoServicio> ReanudarAsync(int numControl)
        {
            var (error, orden, usuarioId) = await CargarOrdenPropiaAsync(numControl, EstadoOrden.EnPausa,
                "Solo se puede reanudar una orden en pausa.");
            if (error is not null) return error;

            orden!.Estado = EstadoOrden.EnProceso;
            _context.Bitacora.Add(RegistroBitacora.Crear(EntidadBitacora.Orden, orden.Num_control.ToString(),
                AccionBitacora.ReparacionReanudada, usuarioId, Ahora()));
            return await GuardarAsync(numControl);
        }

        // EnProceso -> FinalizadaTecnico. El informe queda en la orden; no va a la bitácora porque su Detalle mide 500 y el informe hasta 1000.
        // El material declarado se descuenta del almacén en el mismo guardado (orden, salida y saldo, o nada)
        public async Task<ResultadoServicio> FinalizarAsync(int numControl, string? trabajoRealizado,
            IReadOnlyList<MaterialUsadoDto>? materiales = null)
        {
            var texto = trabajoRealizado?.Trim();
            if (string.IsNullOrEmpty(texto))
                return ResultadoServicio.Invalido("Describe el trabajo realizado.");
            if (texto.Length > MaximoTrabajoRealizado)
                return ResultadoServicio.Invalido($"El trabajo realizado no puede pasar de {MaximoTrabajoRealizado} caracteres.");

            var usados = materiales ?? [];
            if (usados.Count > MaximoMateriales)
                return ResultadoServicio.Invalido($"Una orden no puede declarar más de {MaximoMateriales} materiales.");
            if (usados.Any(m => m is null || m.Cantidad < 1))
                return ResultadoServicio.Invalido("Cada material debe llevar una cantidad mayor a cero.");
            if (usados.Select(m => m.MaterialId).Distinct().Count() != usados.Count)
                return ResultadoServicio.Invalido("No repitas el mismo material: suma sus cantidades en una sola línea.");

            var (error, orden, usuarioId) = await CargarOrdenPropiaAsync(numControl, EstadoOrden.EnProceso,
                "Solo se puede finalizar una orden en proceso. Si está en pausa, reanúdala primero.");
            if (error is not null) return error;

            if (usados.Count > 0)
            {
                // El proveedor de una orden externa pone su propio material
                if (orden!.Ejecucion == TipoEjecucion.Externo)
                    return ResultadoServicio.Invalido("Las órdenes externas no descuentan material del almacén.");

                var descuento = await DescontarMaterialesAsync(numControl, usados, usuarioId);
                if (descuento is not null) return descuento;
            }

            orden!.TrabajoRealizado = texto;
            orden.Estado = EstadoOrden.FinalizadaTecnico;
            _context.Bitacora.Add(RegistroBitacora.Crear(EntidadBitacora.Orden, orden.Num_control.ToString(),
                AccionBitacora.TrabajoFinalizado, usuarioId, Ahora(),
                usados.Count > 0 ? $"{usados.Count} material(es) descontado(s) del almacén." : null));
            return await GuardarAsync(numControl);
        }

        // Revisa que todo alcance antes de tocar nada; después descuenta, registra la salida y la deja en la orden.
        // Devuelve el error, o null si quedó listo para guardar
        private async Task<ResultadoServicio?> DescontarMaterialesAsync(int numControl, IReadOnlyList<MaterialUsadoDto> usados, int usuarioId)
        {
            var ids = usados.Select(m => m.MaterialId).ToList();
            var inventario = await _context.Materiales.Where(m => ids.Contains(m.Id)).ToListAsync();
            var yaEnLaOrden = await _context.OrdenMateriales.Where(om => om.Num_Control == numControl && ids.Contains(om.MaterialId)).ToListAsync();

            foreach (var uso in usados)
            {
                var material = inventario.FirstOrDefault(m => m.Id == uso.MaterialId);
                if (material is null)
                    return ResultadoServicio.Invalido($"No existe el material {uso.MaterialId}.");
                if (!material.PuedeSurtir(uso.Cantidad))
                    return ResultadoServicio.Conflicto(
                        $"No hay suficiente {material.Nombre}. Disponible: {material.CantidadDisponible} {material.UnidadMedida}, solicitado: {uso.Cantidad}.");
            }

            foreach (var uso in usados)
            {
                var material = inventario.First(m => m.Id == uso.MaterialId);
                material.Descontar(uso.Cantidad);
                _context.MovimientosInventario.Add(new MovimientoInventario
                {
                    MaterialId = material.Id,
                    Tipo = TipoMovimiento.Salida,
                    Cantidad = uso.Cantidad,
                    Fecha = Ahora(),
                    UsuarioId = usuarioId
                });

                // Si la orden ya tenía una línea de ese material, se suma en vez de chocar con la llave primaria
                if (yaEnLaOrden.FirstOrDefault(om => om.MaterialId == material.Id) is { } linea)
                    linea.Cantidad_Utilizada = checked(linea.Cantidad_Utilizada + uso.Cantidad);
                else
                    _context.OrdenMateriales.Add(new OrdenMaterial
                    {
                        Num_Control = numControl,
                        MaterialId = material.Id,
                        Cantidad_Utilizada = uso.Cantidad
                    });
            }
            return null;
        }

        // Permiso, dueño y estado. El permiso va antes de consultar la base: un rol sin permiso no descubre qué órdenes existen.
        // Una orden interna la ejecuta su técnico asignado; una externa, el jefe ejecutor (o SUPER_ADMIN), porque el proveedor
        // no usa el sistema. Devuelve el error, o null con la orden cargada
        private async Task<(ResultadoServicio? Error, OrdenDeTrabajo? Orden, int UsuarioId)> CargarOrdenPropiaAsync(
            int numControl, EstadoOrden estadoEsperado, string mensajeEstado)
        {
            if (_usuario.Id is not { } usuarioId)
                return (ResultadoServicio.NoAutorizado(MensajeSesionAnterior), null, 0);
            if (_usuario.Rol is not (Rol.Tecnico or Rol.JefeEjecutor or Rol.SuperAdmin))
                return (ResultadoServicio.Prohibido("Tu rol no puede hacerlo."), null, 0);

            // Un técnico solo encuentra las órdenes que tiene asignadas; los jefes ven todas
            var orden = await OrdenesVisibles.Para(_context, _usuario).FirstOrDefaultAsync(o => o.Num_control == numControl);
            if (orden is null)
                return (ResultadoServicio.NoEncontrado($"No existe la orden {numControl}."), null, 0);
            if (orden.Ejecucion == TipoEjecucion.Externo)
            {
                if (_usuario.Rol == Rol.Tecnico)
                    return (ResultadoServicio.Prohibido("Las órdenes externas las registra el jefe ejecutor."), null, 0);
            }
            else if (_usuario.Rol != Rol.Tecnico || orden.TecnicoIdAsignado != usuarioId)
                return (ResultadoServicio.Prohibido("Solo el técnico asignado puede hacerlo."), null, 0);
            if (orden.Estado != estadoEsperado)
                return (ResultadoServicio.Conflicto(mensajeEstado), null, 0);
            // Defensa en profundidad: el único camino a EnProceso ya exige el gasto resuelto, pero ninguna acción de ejecución
            // debe correr con una autorización pendiente o rechazada
            if (orden.Autorizacion is not (AutorizacionOrden.NoRequiere or AutorizacionOrden.Autorizada))
                return (ResultadoServicio.Conflicto("La orden tiene el gasto pendiente de autorización o rechazado."), null, 0);

            return (null, orden, usuarioId);
        }

        // Estado, el técnico asignado y el saldo del material son tokens de concurrencia: si otra petición ya movió la orden
        // o gastó ese material, no se pisa
        private async Task<ResultadoServicio> GuardarAsync(int numControl)
        {
            try
            {
                await _context.SaveChangesAsync();
                return ResultadoServicio.Ok();
            }
            catch (DbUpdateConcurrencyException)
            {
                return ResultadoServicio.Conflicto("La orden o el inventario cambió mientras la actualizabas. Actualiza e inténtalo de nuevo.");
            }
            catch (DbUpdateException ex)
            {
                // Timeout, deadlock o trigger: no es un conflicto del usuario, pero operación debe enterarse
                _logger.LogError(ex, "No se pudo guardar el cambio de la orden {Orden}", numControl);
                return ResultadoServicio.Conflicto("No se pudo guardar el cambio. Revisa la orden e inténtalo de nuevo.");
            }
        }
    }
}
