using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using SistemaSolicitudesApplication.Common;
using SistemaSolicitudesApplication.Common.Interfaces;
using SistemaSolicitudesCore.Entidades.Auditoria;
using SistemaSolicitudesCore.Entidades.Ordenes;
using SistemaSolicitudesCore.Entidades.Usuarios;

namespace SistemaSolicitudesApplication.Ordenes
{
    public interface IEjecucionService
    {
        Task<ResultadoServicio> PausarAsync(int numControl, string? motivo);
        Task<ResultadoServicio> ReanudarAsync(int numControl);
        Task<ResultadoServicio> FinalizarAsync(int numControl, string? trabajoRealizado);
    }

    // Las acciones del técnico asignado mientras repara: pausar, reanudar y finalizar. Cada una deja en la bitácora quién y cuándo
    public class EjecucionService : IEjecucionService
    {
        private const int MaximoMotivo = 500;
        private const int MaximoTrabajoRealizado = 1000;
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

        // EnProceso -> FinalizadaTecnico. El informe queda en la orden; no va a la bitácora porque su Detalle mide 500 y el informe hasta 1000
        public async Task<ResultadoServicio> FinalizarAsync(int numControl, string? trabajoRealizado)
        {
            var texto = trabajoRealizado?.Trim();
            if (string.IsNullOrEmpty(texto))
                return ResultadoServicio.Invalido("Describe el trabajo realizado.");
            if (texto.Length > MaximoTrabajoRealizado)
                return ResultadoServicio.Invalido($"El trabajo realizado no puede pasar de {MaximoTrabajoRealizado} caracteres.");

            var (error, orden, usuarioId) = await CargarOrdenPropiaAsync(numControl, EstadoOrden.EnProceso,
                "Solo se puede finalizar una orden en proceso. Si está en pausa, reanúdala primero.");
            if (error is not null) return error;

            orden!.TrabajoRealizado = texto;
            orden.Estado = EstadoOrden.FinalizadaTecnico;
            _context.Bitacora.Add(RegistroBitacora.Crear(EntidadBitacora.Orden, orden.Num_control.ToString(),
                AccionBitacora.TrabajoFinalizado, usuarioId, Ahora()));
            return await GuardarAsync(numControl);
        }

        // Permiso, dueño y estado. El permiso va antes de consultar la base: un rol sin permiso no descubre qué órdenes existen.
        // Devuelve el error, o null con la orden cargada
        private async Task<(ResultadoServicio? Error, OrdenDeTrabajo? Orden, int UsuarioId)> CargarOrdenPropiaAsync(
            int numControl, EstadoOrden estadoEsperado, string mensajeEstado)
        {
            if (_usuario.Id is not { } usuarioId)
                return (ResultadoServicio.NoAutorizado(MensajeSesionAnterior), null, 0);
            if (_usuario.Rol != Rol.Tecnico)
                return (ResultadoServicio.Prohibido("Solo el técnico asignado puede hacerlo."), null, 0);

            // Un técnico solo encuentra las órdenes que tiene asignadas
            var orden = await OrdenesVisibles.Para(_context, _usuario).FirstOrDefaultAsync(o => o.Num_control == numControl);
            if (orden is null)
                return (ResultadoServicio.NoEncontrado($"No existe la orden {numControl}."), null, 0);
            if (orden.TecnicoIdAsignado != usuarioId)
                return (ResultadoServicio.Prohibido("Solo el técnico asignado puede hacerlo."), null, 0);
            if (orden.Estado != estadoEsperado)
                return (ResultadoServicio.Conflicto(mensajeEstado), null, 0);

            return (null, orden, usuarioId);
        }

        // Estado y el técnico asignado son tokens de concurrencia: si otra petición ya movió la orden, no se pisa
        private async Task<ResultadoServicio> GuardarAsync(int numControl)
        {
            try
            {
                await _context.SaveChangesAsync();
                return ResultadoServicio.Ok();
            }
            catch (DbUpdateConcurrencyException)
            {
                return ResultadoServicio.Conflicto("La orden cambió mientras la actualizabas. Actualiza la lista e inténtalo de nuevo.");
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
