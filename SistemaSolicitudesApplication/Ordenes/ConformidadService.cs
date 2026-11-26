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
    public interface IConformidadService
    {
        // FinalizadaTecnico -> Cerrada. Pide la contraseña otra vez: de esta firma depende el cierre de la orden
        Task<ResultadoServicio> FirmarAsync(int numControl, string? contrasena);

        // FinalizadaTecnico -> EnProceso, con el motivo en la bitácora; el técnico vuelve a trabajar la orden
        Task<ResultadoServicio> RechazarAsync(int numControl, string? motivo);
    }

    // La conformidad del solicitante con el trabajo terminado. La firma el solicitante de la solicitud, el jefe de su área
    // (o de un área superior) o SUPER_ADMIN. Si el Encargado decide que el cierre lo hace otro rol, solo cambia esta clase
    public class ConformidadService : IConformidadService
    {
        private const int MaximoMotivo = 500;
        private const int MaximoContrasena = 256;
        private const string MensajeSesionAnterior = "Tu sesión es anterior a este cambio. Vuelve a iniciar sesión.";

        private readonly IAplicacionDbContext _context;
        private readonly TimeProvider _reloj;
        private readonly IUsuarioActual _usuario;
        private readonly IContrasenaHasher _hasher;
        private readonly IIntentosLoginService _intentos;
        private readonly ILogger<ConformidadService> _logger;

        public ConformidadService(IAplicacionDbContext context, TimeProvider reloj, IUsuarioActual usuario,
            IContrasenaHasher hasher, IIntentosLoginService intentos, ILogger<ConformidadService> logger)
        {
            _context = context;
            _reloj = reloj;
            _usuario = usuario;
            _hasher = hasher;
            _intentos = intentos;
            _logger = logger;
        }

        private DateTime Ahora() => _reloj.GetLocalNow().DateTime;

        public async Task<ResultadoServicio> FirmarAsync(int numControl, string? contrasena)
        {
            if (string.IsNullOrEmpty(contrasena))
                return ResultadoServicio.Invalido("Escribe tu contraseña para firmar la conformidad.");
            if (contrasena.Length > MaximoContrasena)
                return ResultadoServicio.Invalido("La contraseña no es correcta.");

            var (error, orden, cuenta, esSolicitante) = await CargarOrdenAsync(numControl);
            if (error is not null) return error;

            var errorContrasena = ComprobarContrasena(cuenta!, contrasena);
            if (errorContrasena is not null) return errorContrasena;

            var ahora = Ahora();
            orden!.Estado = EstadoOrden.Cerrada;
            orden.FechaVerificacion = ahora;
            orden.UsuarioId_Verificador = cuenta!.Id;
            _context.Bitacora.Add(RegistroBitacora.Crear(EntidadBitacora.Orden, orden.Num_control.ToString(),
                AccionBitacora.ConformidadFirmada, cuenta.Id, ahora,
                esSolicitante ? null : $"Firmó un usuario con rol {_usuario.Rol} en lugar del solicitante."));
            return await GuardarAsync(numControl);
        }

        public async Task<ResultadoServicio> RechazarAsync(int numControl, string? motivo)
        {
            var texto = motivo?.Trim();
            if (string.IsNullOrEmpty(texto))
                return ResultadoServicio.Invalido("Escribe el motivo por el que no estás conforme.");
            if (texto.Length > MaximoMotivo)
                return ResultadoServicio.Invalido($"El motivo no puede pasar de {MaximoMotivo} caracteres.");

            // Rechazar no pide la contraseña: no cierra nada, es reversible (el técnico vuelve a finalizar) y queda en la bitácora
            var (error, orden, cuenta, _) = await CargarOrdenAsync(numControl);
            if (error is not null) return error;

            orden!.Estado = EstadoOrden.EnProceso;
            _context.Bitacora.Add(RegistroBitacora.Crear(EntidadBitacora.Orden, orden.Num_control.ToString(),
                AccionBitacora.ConformidadRechazada, cuenta!.Id, Ahora(), texto));
            return await GuardarAsync(numControl);
        }

        private sealed record Cuenta(int Id, string Correo, string Contrasena);

        // Rol, cuenta, relación con la orden y estado. Quien no tiene relación con la orden recibe "no existe": así un solicitante
        // no descubre qué órdenes hay. Devuelve el error, o null con la orden y la cuenta cargadas
        private async Task<(ResultadoServicio? Error, OrdenDeTrabajo? Orden, Cuenta? Cuenta, bool EsSolicitante)> CargarOrdenAsync(int numControl)
        {
            if (_usuario.Id is not { } usuarioId)
                return (ResultadoServicio.NoAutorizado(MensajeSesionAnterior), null, null, false);
            if (_usuario.Rol is not (Rol.SuperAdmin or Rol.Solicitante or Rol.Tecnico or Rol.JefeAreaSolicitante))
                return (ResultadoServicio.Prohibido("Tu rol no puede dar la conformidad."), null, null, false);

            // El token dura horas: se revisa en la base que la cuenta siga activa y con el mismo rol
            var cuenta = await _context.Usuarios.AsNoTracking()
                .Where(u => u.Id == usuarioId && u.activo && u.Rol!.RolNombre == _usuario.Rol)
                .Select(u => new Cuenta(u.Id, u.Correo, u.Contrasena))
                .FirstOrDefaultAsync();
            if (cuenta is null)
                return (ResultadoServicio.NoAutorizado("Tu cuenta cambió o ya no está activa. Vuelve a iniciar sesión."), null, null, false);

            var noExiste = ResultadoServicio.NoEncontrado($"No existe la orden {numControl}.");
            var orden = await _context.OrdenesDeTrabajo.Include(o => o.Solicitud)
                .FirstOrDefaultAsync(o => o.Num_control == numControl);
            if (orden is null)
                return (noExiste, null, null, false);

            var esSolicitante = orden.Solicitud.UsuarioId_Solicitante == usuarioId;
            var tienePermiso = esSolicitante || _usuario.Rol == Rol.SuperAdmin
                || (_usuario.Rol == Rol.JefeAreaSolicitante
                    && (await AmbitoDeAreas.AreasQueDirigeAsync(_context, usuarioId)).Contains(orden.Solicitud.AreaID_Solicitante));
            if (!tienePermiso)
                return (noExiste, null, null, false);

            if (orden.Estado != EstadoOrden.FinalizadaTecnico)
                return (ResultadoServicio.Conflicto("Solo se puede dar la conformidad de una orden que el técnico ya finalizó."), null, null, false);

            return (null, orden, cuenta, esSolicitante);
        }

        // Compara la contraseña con la guardada. Los fallos se cuentan aparte del inicio de sesión (ámbito propio): quien teclea
        // mal aquí no se queda sin entrar, pero una sesión robada tampoco puede probar contraseñas sin límite
        private ResultadoServicio? ComprobarContrasena(Cuenta cuenta, string contrasena)
        {
            if (_intentos.TiempoBloqueoRestante(cuenta.Correo, IIntentosLoginService.AmbitoConformidad) is { } restante)
                return ResultadoServicio.DemasiadosIntentos(IntentosLoginService.MensajeBloqueo(restante));

            if (_hasher.Verificar(cuenta.Contrasena, contrasena) != VerificacionContrasena.Incorrecta)
            {
                _intentos.Reiniciar(cuenta.Correo, IIntentosLoginService.AmbitoConformidad);
                return null;
            }

            if (!_intentos.RegistrarFallo(cuenta.Correo, IIntentosLoginService.AmbitoConformidad))
                return ResultadoServicio.Invalido("La contraseña no es correcta.");

            _logger.LogWarning("Firma de conformidad bloqueada {Minutos} minutos para el usuario {Usuario} por {Intentos} contraseñas incorrectas.",
                IntentosLoginService.DuracionBloqueo.TotalMinutes, cuenta.Id, IntentosLoginService.MaximoIntentos);
            return ResultadoServicio.DemasiadosIntentos(IntentosLoginService.MensajeBloqueo(IntentosLoginService.DuracionBloqueo));
        }

        // El estado de la orden es token de concurrencia: si otra petición ya la movió, no se pisa
        private async Task<ResultadoServicio> GuardarAsync(int numControl)
        {
            try
            {
                await _context.SaveChangesAsync();
                return ResultadoServicio.Ok();
            }
            catch (DbUpdateConcurrencyException)
            {
                return ResultadoServicio.Conflicto("La orden cambió mientras la actualizabas. Actualiza e inténtalo de nuevo.");
            }
            catch (DbUpdateException ex)
            {
                _logger.LogError(ex, "No se pudo guardar la conformidad de la orden {Orden}", numControl);
                return ResultadoServicio.Conflicto("No se pudo guardar el cambio. Revisa la orden e inténtalo de nuevo.");
            }
        }
    }
}
