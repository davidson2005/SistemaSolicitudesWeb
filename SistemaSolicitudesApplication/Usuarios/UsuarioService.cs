using System.Net.Mail;
using Microsoft.EntityFrameworkCore;
using SistemaSolicitudesApplication.Auth;
using SistemaSolicitudesApplication.Avisos;
using SistemaSolicitudesApplication.Common;
using SistemaSolicitudesApplication.Common.Interfaces;
using SistemaSolicitudesCore.Entidades.Auditoria;
using SistemaSolicitudesCore.Entidades.Ordenes;
using SistemaSolicitudesCore.Entidades.Usuarios;

namespace SistemaSolicitudesApplication.Usuarios
{
    public interface IUsuarioService
    {
        Task<ResultadoServicio<List<UsuarioDto>>> ListarAsync(string? texto, bool? activo, int? rolId);
        Task<ResultadoServicio<UsuarioDto>> ObtenerAsync(int id);
        Task<ResultadoServicio<UsuarioDto>> CrearAsync(CrearUsuarioDto datos);
        Task<ResultadoServicio<UsuarioDto>> ActualizarAsync(int id, ActualizarUsuarioDto datos);
        Task<ResultadoServicio<UsuarioDto>> DesactivarAsync(int id, string? motivo);
        Task<ResultadoServicio<UsuarioDto>> ReactivarAsync(int id);
        // Genera una contraseña temporal y la devuelve una sola vez; el usuario tiene que cambiarla al entrar (RF-025)
        Task<ResultadoServicio<ContrasenaTemporalDto>> RestablecerContrasenaAsync(int id);

        // Cualquier usuario con sesión cambia la suya (RF-025)
        Task<ResultadoServicio> CambiarContrasenaPropiaAsync(string? contrasenaActual, string? contrasenaNueva);
    }

    // Gestión de usuarios (RF-003, RF-025, RF-026). Solo SUPER_ADMIN, salvo cambiar la contraseña propia. Un usuario nunca se borra
    // (tiene historial en la bitácora y en las órdenes): se desactiva, y la API deja de aceptar su token en la siguiente petición
    public class UsuarioService : IUsuarioService
    {
        public const int MaximoContrasena = PoliticaContrasena.Maximo;
        private const int MaximoNombre = 25;
        private const int MaximoApellido = 50;
        private const int MaximoCorreo = 50;
        private const int MaximoMotivo = 300;
        private const string MensajeSesionAnterior = "Tu sesión es anterior a este cambio. Vuelve a iniciar sesión.";

        private static readonly EstadoOrden[] EstadosAbiertos =
        [
            EstadoOrden.PorAsignar, EstadoOrden.EnDiagnostico, EstadoOrden.Asignada, EstadoOrden.EnProceso,
            EstadoOrden.EnPausa, EstadoOrden.FinalizadaTecnico
        ];

        private readonly IAplicacionDbContext _context;
        private readonly TimeProvider _reloj;
        private readonly IUsuarioActual _usuario;
        private readonly IContrasenaHasher _hasher;
        private readonly IIntentosLoginService _intentos;

        private readonly ICorreoSaliente? _correo;

        // correo puede ser null (pruebas): sin él no se avisa por correo y el administrador puede restablecer a cualquiera. Es un parámetro
        // obligatorio a propósito: si dejara de registrarse en la inyección de dependencias, el arranque fallaría en lugar de abrir el control
        public UsuarioService(IAplicacionDbContext context, TimeProvider reloj, IUsuarioActual usuario,
            IContrasenaHasher hasher, IIntentosLoginService intentos, ICorreoSaliente? correo)
        {
            _correo = correo;
            _context = context;
            _reloj = reloj;
            _usuario = usuario;
            _hasher = hasher;
            _intentos = intentos;
        }

        private DateTime Ahora() => _reloj.GetLocalNow().DateTime;

        // ---------- Consultas ----------

        public async Task<ResultadoServicio<List<UsuarioDto>>> ListarAsync(string? texto, bool? activo, int? rolId)
        {
            var error = await ComprobarAdministradorAsync();
            if (error is not null) return ResultadoServicio<List<UsuarioDto>>.DesdeError(error);

            var consulta = _context.Usuarios.AsNoTracking().AsQueryable();
            if (activo is { } estado) consulta = consulta.Where(u => u.activo == estado);
            if (rolId is { } rol) consulta = consulta.Where(u => u.RolId == rol);
            if (!string.IsNullOrWhiteSpace(texto))
            {
                var buscado = texto.Trim();
                consulta = consulta.Where(u => u.Nombre.Contains(buscado) || u.Apellido.Contains(buscado) || u.Correo.Contains(buscado));
            }

            var usuarios = await Proyectar(consulta).OrderBy(u => u.Apellido).ThenBy(u => u.Nombre).ThenBy(u => u.Id).ToListAsync();
            return ResultadoServicio<List<UsuarioDto>>.Ok(usuarios);
        }

        public async Task<ResultadoServicio<UsuarioDto>> ObtenerAsync(int id)
        {
            var error = await ComprobarAdministradorAsync();
            if (error is not null) return ResultadoServicio<UsuarioDto>.DesdeError(error);

            var dto = await Proyectar(_context.Usuarios.AsNoTracking().Where(u => u.Id == id)).FirstOrDefaultAsync();
            return dto is null
                ? ResultadoServicio<UsuarioDto>.NoEncontrado($"No existe el usuario {id}.")
                : ResultadoServicio<UsuarioDto>.Ok(dto);
        }

        // ---------- Alta y edición ----------

        public async Task<ResultadoServicio<UsuarioDto>> CrearAsync(CrearUsuarioDto datos)
        {
            var error = await ComprobarAdministradorAsync();
            if (error is not null) return ResultadoServicio<UsuarioDto>.DesdeError(error);

            var (errorDatos, nombre, apellido, correo) = await ValidarDatosAsync(datos.Nombre, datos.Apellido, datos.Correo, datos.RolId, datos.AreaId, usuarioId: null);
            if (errorDatos is not null) return ResultadoServicio<UsuarioDto>.DesdeError(errorDatos);
            var errorContrasena = PoliticaContrasena.Validar(datos.Contrasena);
            if (errorContrasena is not null) return ResultadoServicio<UsuarioDto>.DesdeError(errorContrasena);

            // La contraseña que fija el administrador es temporal: Usuario.Crear exige que el usuario la cambie al entrar
            var usuario = Usuario.Crear(nombre!, apellido!, correo!, _hasher.Hashear(datos.Contrasena), datos.RolId, datos.AreaId, Ahora());
            _context.Usuarios.Add(usuario);
            // El Id del usuario nace al guardar, y la bitácora lo necesita: dos guardados en una transacción
            await using var transaccion = await _context.Database.BeginTransactionAsync();
            try
            {
                await _context.SaveChangesAsync();
                Registrar(usuario.Id, AccionBitacora.UsuarioCreado, $"Correo {usuario.Correo}, rol {await NombreRolAsync(usuario.RolId)}");
                await _context.SaveChangesAsync();
                await transaccion.CommitAsync();
            }
            catch (LlaveDuplicadaException)
            {
                return ResultadoServicio<UsuarioDto>.Conflicto("Ya existe un usuario con ese correo.");
            }

            return await ObtenerAsync(usuario.Id);
        }

        public async Task<ResultadoServicio<UsuarioDto>> ActualizarAsync(int id, ActualizarUsuarioDto datos)
        {
            var error = await ComprobarAdministradorAsync();
            if (error is not null) return ResultadoServicio<UsuarioDto>.DesdeError(error);

            var usuario = await _context.Usuarios.Include(u => u.Rol).FirstOrDefaultAsync(u => u.Id == id);
            if (usuario is null)
                return ResultadoServicio<UsuarioDto>.NoEncontrado($"No existe el usuario {id}.");

            var (errorDatos, nombre, apellido, correo) = await ValidarDatosAsync(datos.Nombre, datos.Apellido, datos.Correo, datos.RolId, datos.AreaId, id);
            if (errorDatos is not null) return ResultadoServicio<UsuarioDto>.DesdeError(errorDatos);

            var cambiaRol = usuario.RolId != datos.RolId;
            var cambiaArea = usuario.AreaId != datos.AreaId;

            if (cambiaRol)
            {
                // Con el correo funcionando, el jefe ejecutor recupera su contraseña solo con "olvidé mi contraseña". Si el administrador pudiera
                // cambiarle el rol, restablecerle la contraseña y devolvérselo, esa regla no valdría nada
                if (usuario.Rol!.RolNombre == Rol.JefeEjecutor && _correo is { Habilitado: true })
                    return ResultadoServicio<UsuarioDto>.Prohibido("Con el correo activo no se le quita el rol de jefe ejecutor desde aquí. Desactiva la cuenta si ya no debe entrar.");

                // Un administrador no puede quitarse el rol (se quedaría sin forma de volver) ni dejar al sistema sin ninguno
                if (usuario.Rol!.RolNombre == Rol.SuperAdmin && usuario.activo)
                {
                    var errorUltimo = await ComprobarQueQuedaOtroAdministradorAsync(id);
                    if (errorUltimo is not null) return ResultadoServicio<UsuarioDto>.DesdeError(errorUltimo);
                }
                var errorTrabajo = await ComprobarSinTrabajoPendienteAsync(usuario, "cambiar su rol");
                if (errorTrabajo is not null) return ResultadoServicio<UsuarioDto>.DesdeError(errorTrabajo);
            }

            // El jefe de un área tiene que pertenecer a ella: moverlo de área dejaría un área con un jefe de fuera
            if (cambiaArea && await _context.Areas.AnyAsync(a => a.JefeId == id))
                return ResultadoServicio<UsuarioDto>.Conflicto("El usuario es jefe de un área. Asigna otro jefe antes de cambiarlo de área.");

            var detalle = new List<string>();
            if (cambiaRol) detalle.Add($"rol {usuario.Rol!.RolNombre} a {await NombreRolAsync(datos.RolId)}");
            if (cambiaArea) detalle.Add("área");
            if (usuario.Correo != correo) detalle.Add("correo");
            if (usuario.Nombre != nombre || usuario.Apellido != apellido) detalle.Add("nombre");

            usuario.ActualizarDatos(nombre!, apellido!, correo!, datos.RolId, datos.AreaId);
            if (detalle.Count > 0)
                Registrar(id, AccionBitacora.UsuarioActualizado, "Cambió: " + string.Join(", ", detalle));
            try
            {
                await _context.SaveChangesAsync();
            }
            catch (LlaveDuplicadaException)
            {
                return ResultadoServicio<UsuarioDto>.Conflicto("Ya existe un usuario con ese correo.");
            }

            return await ObtenerAsync(id);
        }

        // ---------- Baja y reactivación ----------

        public async Task<ResultadoServicio<UsuarioDto>> DesactivarAsync(int id, string? motivo)
        {
            var error = await ComprobarAdministradorAsync();
            if (error is not null) return ResultadoServicio<UsuarioDto>.DesdeError(error);

            var texto = motivo?.Trim();
            if (string.IsNullOrEmpty(texto))
                return ResultadoServicio<UsuarioDto>.Invalido("Escribe el motivo de la baja.");
            if (texto.Length > MaximoMotivo)
                return ResultadoServicio<UsuarioDto>.Invalido($"El motivo no puede pasar de {MaximoMotivo} caracteres.");

            var usuario = await _context.Usuarios.Include(u => u.Rol).FirstOrDefaultAsync(u => u.Id == id);
            if (usuario is null)
                return ResultadoServicio<UsuarioDto>.NoEncontrado($"No existe el usuario {id}.");
            if (!usuario.activo)
                return ResultadoServicio<UsuarioDto>.Conflicto("El usuario ya está desactivado.");
            if (id == _usuario.Id)
                return ResultadoServicio<UsuarioDto>.Conflicto("No puedes desactivar tu propia cuenta.");

            if (usuario.Rol!.RolNombre == Rol.SuperAdmin)
            {
                var errorUltimo = await ComprobarQueQuedaOtroAdministradorAsync(id);
                if (errorUltimo is not null) return ResultadoServicio<UsuarioDto>.DesdeError(errorUltimo);
            }
            if (await _context.Areas.AnyAsync(a => a.JefeId == id))
                return ResultadoServicio<UsuarioDto>.Conflicto("El usuario es jefe de un área. Asigna otro jefe antes de desactivarlo.");
            var errorTrabajo = await ComprobarSinTrabajoPendienteAsync(usuario, "desactivarlo");
            if (errorTrabajo is not null) return ResultadoServicio<UsuarioDto>.DesdeError(errorTrabajo);

            usuario.Desactivar();
            Registrar(id, AccionBitacora.UsuarioDesactivado, texto);
            await _context.SaveChangesAsync();
            return await ObtenerAsync(id);
        }

        public async Task<ResultadoServicio<UsuarioDto>> ReactivarAsync(int id)
        {
            var error = await ComprobarAdministradorAsync();
            if (error is not null) return ResultadoServicio<UsuarioDto>.DesdeError(error);

            var usuario = await _context.Usuarios.FirstOrDefaultAsync(u => u.Id == id);
            if (usuario is null)
                return ResultadoServicio<UsuarioDto>.NoEncontrado($"No existe el usuario {id}.");
            if (usuario.activo)
                return ResultadoServicio<UsuarioDto>.Conflicto("El usuario ya está activo.");

            usuario.Reactivar();
            Registrar(id, AccionBitacora.UsuarioReactivado, null);
            await _context.SaveChangesAsync();
            // Si estaba bloqueado por intentos fallidos antes de la baja, vuelve a entrar sin esperar
            _intentos.Reiniciar(usuario.Correo);
            return await ObtenerAsync(id);
        }

        // ---------- Contraseñas ----------

        public async Task<ResultadoServicio<ContrasenaTemporalDto>> RestablecerContrasenaAsync(int id)
        {
            var error = await ComprobarAdministradorAsync();
            if (error is not null) return ResultadoServicio<ContrasenaTemporalDto>.DesdeError(error);

            var usuario = await _context.Usuarios.Include(u => u.Rol).FirstOrDefaultAsync(u => u.Id == id);
            if (usuario is null)
                return ResultadoServicio<ContrasenaTemporalDto>.NoEncontrado($"No existe el usuario {id}.");

            // Con el correo funcionando, quien firma los cierres recupera su contraseña solo con "olvidé mi contraseña": así el administrador
            // no puede entrar con su cuenta y cerrar órdenes a su nombre. Sin correo (todavía no hay SMTP) no habría otra forma de ayudarle
            if (usuario.Rol!.RolNombre == Rol.JefeEjecutor && _correo is { Habilitado: true })
                return ResultadoServicio<ContrasenaTemporalDto>.Prohibido("La contraseña del jefe ejecutor la recupera él mismo con \"Olvidé mi contraseña\".");

            // La contraseña la genera el sistema: el administrador solo la ve esta vez y no queda en ningún registro
            var temporal = GenerarContrasenaTemporal();
            usuario.RestablecerContrasena(_hasher.Hashear(temporal), _reloj.GetUtcNow().UtcDateTime);
            await InvalidarEnlacesPendientesAsync(usuario.Id);
            Registrar(id, AccionBitacora.ContrasenaRestablecida, null);
            await _context.SaveChangesAsync();
            _intentos.Reiniciar(usuario.Correo);
            // El dueño de la cuenta se entera de que se la restablecieron (el administrador ve la contraseña temporal, él no)
            _correo?.Encolar(new MensajeCorreo([usuario.Correo], "[Solicitudes de mantenimiento] Restablecieron tu contraseña",
                "El administrador restableció la contraseña de tu cuenta con una contraseña temporal. Si no lo esperabas, avísale."));
            return ResultadoServicio<ContrasenaTemporalDto>.Ok(new ContrasenaTemporalDto { ContrasenaTemporal = temporal });
        }

        public async Task<ResultadoServicio> CambiarContrasenaPropiaAsync(string? contrasenaActual, string? contrasenaNueva)
        {
            if (_usuario.Id is not { } usuarioId)
                return ResultadoServicio.NoAutorizado(MensajeSesionAnterior);
            if (string.IsNullOrEmpty(contrasenaActual))
                return ResultadoServicio.Invalido("Escribe tu contraseña actual.");
            if (contrasenaActual.Length > MaximoContrasena)
                return ResultadoServicio.Invalido("La contraseña actual no es correcta.");
            var errorContrasena = PoliticaContrasena.Validar(contrasenaNueva);
            if (errorContrasena is not null) return errorContrasena;

            // El token dura horas: la cuenta debe seguir activa y con el mismo rol
            var usuario = await _context.Usuarios.FirstOrDefaultAsync(u => u.Id == usuarioId && u.activo && u.Rol!.RolNombre == _usuario.Rol);
            if (usuario is null)
                return ResultadoServicio.NoAutorizado("Tu cuenta cambió o ya no está activa. Vuelve a iniciar sesión.");

            // Quien robe un token no puede adivinar la contraseña actual sin límite: mismo bloqueo por intentos que el login, en su ámbito
            var restante = _intentos.TiempoBloqueoRestante(usuario.Correo, IIntentosLoginService.AmbitoContrasena);
            if (restante is not null)
                return ResultadoServicio.DemasiadosIntentos(IntentosLoginService.MensajeBloqueo(restante.Value));

            if (_hasher.Verificar(usuario.Contrasena, contrasenaActual) == VerificacionContrasena.Incorrecta)
            {
                if (_intentos.RegistrarFallo(usuario.Correo, IIntentosLoginService.AmbitoContrasena))
                    return ResultadoServicio.DemasiadosIntentos(IntentosLoginService.MensajeBloqueo(IntentosLoginService.DuracionBloqueo));
                return ResultadoServicio.Invalido("La contraseña actual no es correcta.");
            }
            _intentos.Reiniciar(usuario.Correo, IIntentosLoginService.AmbitoContrasena);

            if (_hasher.Verificar(usuario.Contrasena, contrasenaNueva!) != VerificacionContrasena.Incorrecta)
                return ResultadoServicio.Invalido("La contraseña nueva debe ser distinta de la actual.");

            usuario.CambiarContrasena(_hasher.Hashear(contrasenaNueva!), _reloj.GetUtcNow().UtcDateTime);
            await InvalidarEnlacesPendientesAsync(usuario.Id);
            Registrar(usuarioId, AccionBitacora.ContrasenaCambiada, null);
            await _context.SaveChangesAsync();
            return ResultadoServicio.Ok();
        }

        // ---------- Validaciones ----------

        // Solo SUPER_ADMIN, y con la cuenta vigente en la base (el token dura horas)
        private async Task<ResultadoServicio?> ComprobarAdministradorAsync()
        {
            if (_usuario.Id is not { } usuarioId)
                return ResultadoServicio.NoAutorizado(MensajeSesionAnterior);
            if (_usuario.Rol != Rol.SuperAdmin)
                return ResultadoServicio.Prohibido("Solo el administrador puede gestionar usuarios.");
            if (!await CuentaVigente.EsVigenteAsync(_context, usuarioId, Rol.SuperAdmin))
                return ResultadoServicio.NoAutorizado("Tu cuenta cambió o ya no está activa. Vuelve a iniciar sesión.");
            return null;
        }

        private async Task<(ResultadoServicio? Error, string? Nombre, string? Apellido, string? Correo)> ValidarDatosAsync(
            string? nombre, string? apellido, string? correo, int rolId, int? areaId, int? usuarioId)
        {
            nombre = nombre?.Trim();
            apellido = apellido?.Trim();
            correo = correo?.Trim();

            if (string.IsNullOrEmpty(nombre)) return (ResultadoServicio.Invalido("Escribe el nombre."), null, null, null);
            if (nombre.Length > MaximoNombre) return (ResultadoServicio.Invalido($"El nombre no puede pasar de {MaximoNombre} caracteres."), null, null, null);
            if (string.IsNullOrEmpty(apellido)) return (ResultadoServicio.Invalido("Escribe el apellido."), null, null, null);
            if (apellido.Length > MaximoApellido) return (ResultadoServicio.Invalido($"El apellido no puede pasar de {MaximoApellido} caracteres."), null, null, null);
            if (string.IsNullOrEmpty(correo)) return (ResultadoServicio.Invalido("Escribe el correo."), null, null, null);
            if (correo.Length > MaximoCorreo) return (ResultadoServicio.Invalido($"El correo no puede pasar de {MaximoCorreo} caracteres."), null, null, null);
            if (!EsCorreoValido(correo)) return (ResultadoServicio.Invalido("El correo no tiene un formato válido."), null, null, null);

            if (!await _context.Roles.AnyAsync(r => r.Id == rolId))
                return (ResultadoServicio.Invalido("El rol elegido no existe."), null, null, null);
            if (areaId is { } area && !await _context.Areas.AnyAsync(a => a.Id == area))
                return (ResultadoServicio.Invalido("El área elegida no existe."), null, null, null);

            // SQL Server compara sin distinguir mayúsculas; el índice único lo respalda si dos altas llegan a la vez
            var buscado = correo.ToLower();
            if (await _context.Usuarios.AnyAsync(u => u.Correo.ToLower() == buscado && u.Id != usuarioId))
                return (ResultadoServicio.Conflicto("Ya existe un usuario con ese correo."), null, null, null);

            return (null, nombre, apellido, correo);
        }

        private static bool EsCorreoValido(string correo) =>
            MailAddress.TryCreate(correo, out var direccion) && direccion.Address == correo && correo.Contains('@') && !correo.Any(char.IsWhiteSpace);

        // Sin 0/O ni 1/l/I para que se pueda dictar o leer sin confundirse. 12 caracteres de un alfabeto de 54 pasan de 69 bits
        private const string AlfabetoTemporal = "abcdefghijkmnpqrstuvwxyzABCDEFGHJKLMNPQRSTUVWXYZ23456789";

        private static string GenerarContrasenaTemporal() =>
            System.Security.Cryptography.RandomNumberGenerator.GetString(AlfabetoTemporal, 12);

        // Una contraseña nueva deja sin efecto los enlaces de "olvidé mi contraseña" que seguían en el buzón
        private async Task InvalidarEnlacesPendientesAsync(int usuarioId)
        {
            var ahora = _reloj.GetUtcNow().UtcDateTime;
            foreach (var enlace in await _context.RestablecimientosContrasena.Where(r => r.UsuarioId == usuarioId && r.UsadoEn == null).ToListAsync())
                enlace.Invalidar(ahora);
        }

        private async Task<ResultadoServicio?> ComprobarQueQuedaOtroAdministradorAsync(int excluirId)
        {
            var otros = await _context.Usuarios.AnyAsync(u => u.Id != excluirId && u.activo && u.Rol!.RolNombre == Rol.SuperAdmin);
            return otros ? null : ResultadoServicio.Conflicto("Es el único administrador activo. Crea otro antes de quitarle el acceso.");
        }

        // Un técnico con órdenes abiertas o herramientas sin devolver no se da de baja ni cambia de rol: el trabajo quedaría sin dueño
        private async Task<ResultadoServicio?> ComprobarSinTrabajoPendienteAsync(Usuario usuario, string accion)
        {
            if (await _context.OrdenesDeTrabajo.AnyAsync(o => o.TecnicoIdAsignado == usuario.Id && EstadosAbiertos.Contains(o.Estado)))
                return ResultadoServicio.Conflicto($"El usuario tiene órdenes abiertas. Reasígnalas antes de {accion}.");
            if (await _context.OrdenHerramientas.AnyAsync(oh => oh.TecnicoId == usuario.Id && (oh.Estado == EstadoPrestamo.Prestada || oh.Estado == EstadoPrestamo.Solicitada)))
                return ResultadoServicio.Conflicto($"El usuario tiene herramientas prestadas o pedidas sin resolver. Recíbelas o rechaza las peticiones antes de {accion}.");
            return null;
        }

        // ---------- Auxiliares ----------

        private static IQueryable<UsuarioDto> Proyectar(IQueryable<Usuario> consulta) =>
            consulta.Select(u => new UsuarioDto
            {
                Id = u.Id,
                Nombre = u.Nombre,
                Apellido = u.Apellido,
                Correo = u.Correo,
                Activo = u.activo,
                FechaCreacion = u.FechaCreacion,
                RolId = u.RolId,
                Rol = u.Rol!.RolNombre,
                AreaId = u.AreaId,
                Area = u.Area == null ? null : u.Area.Nombre
            });

        private async Task<string> NombreRolAsync(int rolId) =>
            await _context.Roles.Where(r => r.Id == rolId).Select(r => r.RolNombre).FirstOrDefaultAsync() ?? rolId.ToString();

        // La bitácora de usuarios es del usuario afectado; quien actuó es el usuario actual
        // y se agrega antes de guardar, para que el cambio y su registro se guarden juntos o ninguno
        private void Registrar(int usuarioAfectadoId, string accion, string? detalle) =>
            _context.Bitacora.Add(RegistroBitacora.Crear(EntidadBitacora.Usuario, usuarioAfectadoId.ToString(), accion, _usuario.Id!.Value, Ahora(), detalle));
    }
}
