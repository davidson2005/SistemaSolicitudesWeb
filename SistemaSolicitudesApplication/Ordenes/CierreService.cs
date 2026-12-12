using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using SistemaSolicitudesApplication.Auth;
using SistemaSolicitudesApplication.Common;
using SistemaSolicitudesApplication.Common.Interfaces;
using SistemaSolicitudesCore.Entidades.Auditoria;
using SistemaSolicitudesCore.Entidades.Ordenes;
using SistemaSolicitudesCore.Entidades.Usuarios;

namespace SistemaSolicitudesApplication.Ordenes
{
    public interface ICierreService
    {
        // FinalizadaTecnico -> Cerrada. Pide la contraseña otra vez: de esta firma depende el cierre de la orden
        Task<ResultadoServicio> CerrarAsync(int numControl, string? contrasena);

        // FinalizadaTecnico -> EnProceso, con el motivo en la bitácora; el técnico vuelve a trabajar la orden
        Task<ResultadoServicio> RechazarAsync(int numControl, string? motivo);
    }

    // El cierre de la orden: el jefe ejecutor (el Encargado) revisa el trabajo que el técnico terminó y la cierra, o la devuelve
    // con un motivo. SUPER_ADMIN también puede. El solicitante no cierra (David, 2026-11-26). Si el proceso cambia, solo cambia esta clase
    public class CierreService : ICierreService
    {
        private const int MaximoMotivo = 500;
        private const int MaximoContrasena = 256;
        private const string MensajeSesionAnterior = "Tu sesión es anterior a este cambio. Vuelve a iniciar sesión.";

        private readonly IAplicacionDbContext _context;
        private readonly TimeProvider _reloj;
        private readonly IUsuarioActual _usuario;
        private readonly IContrasenaHasher _hasher;
        private readonly IIntentosLoginService _intentos;
        private readonly ILogger<CierreService> _logger;

        public CierreService(IAplicacionDbContext context, TimeProvider reloj, IUsuarioActual usuario,
            IContrasenaHasher hasher, IIntentosLoginService intentos, ILogger<CierreService> logger)
        {
            _context = context;
            _reloj = reloj;
            _usuario = usuario;
            _hasher = hasher;
            _intentos = intentos;
            _logger = logger;
        }

        private DateTime Ahora() => _reloj.GetLocalNow().DateTime;

        public async Task<ResultadoServicio> CerrarAsync(int numControl, string? contrasena)
        {
            // Revisar los préstamos y guardar el cierre van en una transacción serializable (ver CerrarSinInterbloqueoAsync); si pierde un
            // interbloqueo contra una entrega, se reintenta, no es un error 500
            try { return await CerrarSinInterbloqueoAsync(numControl, contrasena); }
            catch (Exception ex) when (Interbloqueo.Es(ex)) { return ResultadoServicio.Conflicto("Otra operación está usando la orden. Inténtalo de nuevo."); }
        }

        private async Task<ResultadoServicio> CerrarSinInterbloqueoAsync(int numControl, string? contrasena)
        {
            if (string.IsNullOrEmpty(contrasena))
                return ResultadoServicio.Invalido("Escribe tu contraseña para cerrar la orden.");
            if (contrasena.Length > MaximoContrasena)
                return ResultadoServicio.Invalido("La contraseña no es correcta.");

            // La contraseña es lo primero que se valida y cuenta intentos: eso no necesita la transacción, pero el resto sí. Si una entrega
            // de herramienta llega entre la revisión de los préstamos y el cierre, SQL Server hace esperar a una de las dos
            await using var transaccion = await _context.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);

            var (error, orden, cuenta) = await CargarOrdenAsync(numControl);
            if (error is not null) return error;

            // Una orden no se cierra mientras un técnico tenga herramientas suyas sin devolver (RF-013): primero se reciben o se reportan perdidas
            if (await _context.OrdenHerramientas.AnyAsync(oh => oh.Num_Control == numControl && oh.Estado == EstadoPrestamo.Prestada))
                return ResultadoServicio.Conflicto("La orden tiene herramientas prestadas sin devolver. Recíbelas o repórtalas como perdidas antes de cerrarla.");

            var errorContrasena = ComprobarContrasena(cuenta!, contrasena);
            if (errorContrasena is not null) return errorContrasena;

            // Las peticiones de herramienta que seguían sin entregarse ya no tienen a quién entregarse
            foreach (var peticion in await _context.OrdenHerramientas.Where(oh => oh.Num_Control == numControl && oh.Estado == EstadoPrestamo.Solicitada).ToListAsync())
                peticion.RechazarPeticion("La orden se cerró antes de la entrega.");

            var ahora = Ahora();
            orden!.Cerrar(cuenta!.Id, ahora);
            _context.Bitacora.Add(RegistroBitacora.Crear(EntidadBitacora.Orden, orden.Num_control.ToString(),
                AccionBitacora.OrdenCerrada, cuenta.Id, ahora));
            return await GuardarAsync(numControl, transaccion);
        }

        public async Task<ResultadoServicio> RechazarAsync(int numControl, string? motivo)
        {
            var texto = motivo?.Trim();
            if (string.IsNullOrEmpty(texto))
                return ResultadoServicio.Invalido("Escribe el motivo por el que no cierras la orden.");
            if (texto.Length > MaximoMotivo)
                return ResultadoServicio.Invalido($"El motivo no puede pasar de {MaximoMotivo} caracteres.");

            // Rechazar no pide la contraseña: no cierra nada, es reversible (el técnico vuelve a finalizar) y queda en la bitácora
            var (error, orden, cuenta) = await CargarOrdenAsync(numControl);
            if (error is not null) return error;

            orden!.RechazarCierre();
            _context.Bitacora.Add(RegistroBitacora.Crear(EntidadBitacora.Orden, orden.Num_control.ToString(),
                AccionBitacora.CierreRechazado, cuenta!.Id, Ahora(), texto));
            return await GuardarAsync(numControl);
        }

        private sealed record Cuenta(int Id, string Correo, string Contrasena);

        // Rol, cuenta y estado. Devuelve el error, o null con la orden y la cuenta cargadas
        private async Task<(ResultadoServicio? Error, OrdenDeTrabajo? Orden, Cuenta? Cuenta)> CargarOrdenAsync(int numControl)
        {
            if (_usuario.Id is not { } usuarioId)
                return (ResultadoServicio.NoAutorizado(MensajeSesionAnterior), null, null);
            if (_usuario.Rol is not (Rol.JefeEjecutor or Rol.SuperAdmin))
                return (ResultadoServicio.Prohibido("Solo el jefe ejecutor puede cerrar la orden."), null, null);

            // El token dura horas: se revisa en la base que la cuenta siga activa y con el mismo rol
            var cuenta = await _context.Usuarios.AsNoTracking()
                .Where(u => u.Id == usuarioId && u.activo && u.Rol!.RolNombre == _usuario.Rol)
                .Select(u => new Cuenta(u.Id, u.Correo, u.Contrasena))
                .FirstOrDefaultAsync();
            if (cuenta is null)
                return (ResultadoServicio.NoAutorizado("Tu cuenta cambió o ya no está activa. Vuelve a iniciar sesión."), null, null);

            // La misma regla de visibilidad que el resto de las acciones sobre la orden (cuando se separe por ramo, esta también se separa)
            var orden = await OrdenesVisibles.Para(_context, _usuario).FirstOrDefaultAsync(o => o.Num_control == numControl);
            if (orden is null)
                return (ResultadoServicio.NoEncontrado($"No existe la orden {numControl}."), null, null);
            if (orden.Estado != EstadoOrden.FinalizadaTecnico)
                return (ResultadoServicio.Conflicto("Solo se puede cerrar una orden que el técnico ya finalizó."), null, null);

            return (null, orden, cuenta);
        }

        // Compara la contraseña con la guardada. Los fallos se cuentan aparte del inicio de sesión (ámbito propio): quien teclea
        // mal aquí no se queda sin entrar, pero una sesión robada tampoco puede probar contraseñas sin límite
        private ResultadoServicio? ComprobarContrasena(Cuenta cuenta, string contrasena)
        {
            if (_intentos.TiempoBloqueoRestante(cuenta.Correo, IIntentosLoginService.AmbitoCierre) is { } restante)
                return ResultadoServicio.DemasiadosIntentos(IntentosLoginService.MensajeBloqueo(restante));

            if (_hasher.Verificar(cuenta.Contrasena, contrasena) != VerificacionContrasena.Incorrecta)
            {
                _intentos.Reiniciar(cuenta.Correo, IIntentosLoginService.AmbitoCierre);
                return null;
            }

            if (!_intentos.RegistrarFallo(cuenta.Correo, IIntentosLoginService.AmbitoCierre))
                return ResultadoServicio.Invalido("La contraseña no es correcta.");

            _logger.LogWarning("Cierre de orden bloqueado {Minutos} minutos para el usuario {Usuario} por {Intentos} contraseñas incorrectas.",
                IntentosLoginService.DuracionBloqueo.TotalMinutes, cuenta.Id, IntentosLoginService.MaximoIntentos);
            return ResultadoServicio.DemasiadosIntentos(IntentosLoginService.MensajeBloqueo(IntentosLoginService.DuracionBloqueo));
        }

        // El estado de la orden es token de concurrencia: si otra petición ya la movió, no se pisa
        private async Task<ResultadoServicio> GuardarAsync(int numControl, Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction? transaccion = null)
        {
            try
            {
                await _context.SaveChangesAsync();
                if (transaccion is not null) await transaccion.CommitAsync();
                return ResultadoServicio.Ok();
            }
            catch (DbUpdateConcurrencyException)
            {
                return ResultadoServicio.Conflicto("La orden cambió mientras la actualizabas. Actualiza e inténtalo de nuevo.");
            }
            catch (Exception ex) when (Interbloqueo.Es(ex))
            {
                return ResultadoServicio.Conflicto("Otra operación está usando la orden. Inténtalo de nuevo.");
            }
            catch (DbUpdateException ex)
            {
                _logger.LogError(ex, "No se pudo guardar el cierre de la orden {Orden}", numControl);
                return ResultadoServicio.Conflicto("No se pudo guardar el cambio. Revisa la orden e inténtalo de nuevo.");
            }
        }
    }
}
