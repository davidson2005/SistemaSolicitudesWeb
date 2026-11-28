using Microsoft.EntityFrameworkCore;
using SistemaSolicitudesApplication.Common.Interfaces;
using SistemaSolicitudesCore.Entidades.Auditoria;
using SistemaSolicitudesCore.Entidades.Ordenes;
using SistemaSolicitudesCore.Entidades.Solicitudes;
using SistemaSolicitudesCore.Entidades.Usuarios;

namespace SistemaSolicitudesApplication.Avisos
{
    // Un correo ya armado. Los destinatarios son direcciones de usuarios activos del sistema, nunca texto que escribió un usuario
    public record MensajeCorreo(IReadOnlyList<string> Destinatarios, string Asunto, string Cuerpo);

    // Lo implementa Infrastructure (SMTP, o solo el registro cuando los correos están apagados)
    public interface INotificadorCorreo
    {
        // false si falló por un motivo que puede pasar (el servidor SMTP no respondió): se reintenta. Apagado o sin destinatarios válidos cuenta como hecho
        Task<bool> EnviarAsync(MensajeCorreo mensaje, CancellationToken cancellationToken);
    }

    public interface IAvisosService
    {
        // Los correos que debe mandar un registro de la bitácora (RF-018); vacío si ese evento no avisa a nadie
        Task<List<MensajeCorreo>> ConstruirAsync(int registroBitacoraId, CancellationToken cancellationToken = default);
    }

    // Decide a quién avisar según lo que quedó en la bitácora. Así los servicios no saben de correos: cada evento que ya se registra
    // en la bitácora (quién hizo qué) es el que dispara el aviso, y un aviso nunca sale de algo que no se guardó
    public class AvisosService : IAvisosService
    {
        private const int MaximoNivelesDeArea = 20;
        private const string Prefijo = "[Solicitudes de mantenimiento] ";

        private readonly IAplicacionDbContext _context;

        public AvisosService(IAplicacionDbContext context)
        {
            _context = context;
        }

        public async Task<List<MensajeCorreo>> ConstruirAsync(int registroBitacoraId, CancellationToken cancellationToken = default)
        {
            var registro = await _context.Bitacora.AsNoTracking().FirstOrDefaultAsync(b => b.Id == registroBitacoraId, cancellationToken);
            if (registro is null) return [];   // no llegó a guardarse: no se avisa de algo que no pasó

            var aviso = registro.Entidad switch
            {
                EntidadBitacora.Solicitud => await AvisoDeSolicitudAsync(registro, cancellationToken),
                EntidadBitacora.Orden => await AvisoDeOrdenAsync(registro, cancellationToken),
                EntidadBitacora.Usuario => await AvisoDeUsuarioAsync(registro, cancellationToken),
                _ => null
            };
            if (aviso is null) return [];

            // Quien hizo la acción ya lo sabe: no se le manda correo a sí mismo (salvo el aviso de seguridad de una contraseña recuperada, que es justo
            // para que el dueño se entere por otra vía de que alguien usó su enlace)
            var actor = aviso.IncluirActor ? null : await _context.Usuarios.AsNoTracking().Where(u => u.Id == registro.UsuarioId).Select(u => u.Correo).FirstOrDefaultAsync(cancellationToken);
            var destinatarios = aviso.Destinatarios
                .Where(c => !string.IsNullOrWhiteSpace(c))
                .Select(c => c.Trim())
                .Where(c => !string.Equals(c, actor, StringComparison.OrdinalIgnoreCase))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
            return destinatarios.Count == 0 ? [] : [new MensajeCorreo(destinatarios, Prefijo + aviso.Asunto, aviso.Cuerpo)];
        }

        private sealed record Aviso(IEnumerable<string?> Destinatarios, string Asunto, string Cuerpo, bool IncluirActor = false);

        // ---------- Solicitudes ----------

        private async Task<Aviso?> AvisoDeSolicitudAsync(RegistroBitacora registro, CancellationToken ct)
        {
            if (registro.Accion is not (AccionBitacora.Creada or AccionBitacora.AprobadaPorJefe or AccionBitacora.Rechazada))
                return null;

            var solicitud = await _context.Solicitudes.AsNoTracking().Where(s => s.Folio == registro.Clave)
                .Select(s => new { s.Folio, s.Estado, s.AreaID_Solicitante, Solicitante = s.Usuario_Solicitante.activo ? s.Usuario_Solicitante.Correo : null })
                .FirstOrDefaultAsync(ct);
            if (solicitud is null) return null;

            switch (registro.Accion)
            {
                case AccionBitacora.Creada when solicitud.Estado == EstadoSolicitud.PorAprobar:
                    return new Aviso([await CorreoDelJefeDeAreaAsync(solicitud.AreaID_Solicitante, ct)],
                        $"Solicitud {solicitud.Folio} por aprobar",
                        $"Se registró la solicitud {solicitud.Folio} de tu área y espera tu aprobación.");
                case AccionBitacora.AprobadaPorJefe:
                    return new Aviso(await CorreosDeRolAsync(Rol.JefeEjecutor, ct),
                        $"Solicitud {solicitud.Folio} aprobada",
                        $"El jefe de área aprobó la solicitud {solicitud.Folio}. Falta que la aceptes y generes su orden de trabajo.");
                case AccionBitacora.Rechazada:
                    return new Aviso([solicitud.Solicitante],
                        $"Solicitud {solicitud.Folio} rechazada",
                        $"Tu solicitud {solicitud.Folio} fue rechazada." + Motivo(registro));
                default:
                    return null;
            }
        }

        // ---------- Usuarios (seguridad de las contraseñas) ----------

        private async Task<Aviso?> AvisoDeUsuarioAsync(RegistroBitacora registro, CancellationToken ct)
        {
            if (registro.Accion is not (AccionBitacora.ContrasenaRecuperada or AccionBitacora.ContrasenaRestablecida)) return null;
            if (!int.TryParse(registro.Clave, out var usuarioId)) return null;
            var correo = await _context.Usuarios.AsNoTracking().Where(u => u.Id == usuarioId && u.activo).Select(u => u.Correo).FirstOrDefaultAsync(ct);
            if (correo is null) return null;

            return registro.Accion == AccionBitacora.ContrasenaRecuperada
                ? new Aviso([correo], "Tu contraseña cambió", "La contraseña de tu cuenta se restableció con el enlace que pediste. Si no fuiste tú, avisa al administrador.", IncluirActor: true)
                : new Aviso([correo], "Restablecieron tu contraseña", "El administrador restableció la contraseña de tu cuenta con una contraseña temporal. Si no lo esperabas, avísale.");
        }

        // ---------- Órdenes ----------

        private async Task<Aviso?> AvisoDeOrdenAsync(RegistroBitacora registro, CancellationToken ct)
        {
            if (!int.TryParse(registro.Clave, out var numControl)) return null;
            var orden = await _context.OrdenesDeTrabajo.AsNoTracking().Where(o => o.Num_control == numControl)
                .Select(o => new
                {
                    o.Num_control,
                    o.Folio_Solicitud,
                    o.Ejecucion,
                    o.Autorizacion,
                    Tecnico = o.TecnicoAsignado == null || !o.TecnicoAsignado.activo ? null : o.TecnicoAsignado.Correo,
                    Solicitante = o.Solicitud.Usuario_Solicitante.activo ? o.Solicitud.Usuario_Solicitante.Correo : null
                }).FirstOrDefaultAsync(ct);
            if (orden is null) return null;
            var nombre = $"orden {orden.Num_control} (solicitud {orden.Folio_Solicitud})";

            switch (registro.Accion)
            {
                // Creada: solo avisa si nació con técnico (si nació sin él, avisa TecnicoAsignado cuando se le asigna; el técnico que tiene la orden
                // al revisar este registro puede ser el que se asignó después, por eso se mira el detalle de lo que pasó al crearla)
                case AccionBitacora.Creada when orden.Tecnico is not null && registro.Detalle != DetalleBitacora.EsperaTecnico:
                case AccionBitacora.TecnicoAsignado when orden.Tecnico is not null:
                    return new Aviso([orden.Solicitante, orden.Tecnico], $"Orden {orden.Num_control} asignada",
                        $"Se creó y se asignó la {nombre}.");
                case AccionBitacora.DictamenEmitido when orden.Autorizacion == AutorizacionOrden.PorValidar:
                    return new Aviso(await CorreosDeRolAsync(Rol.JefeEjecutor, ct), $"Orden {orden.Num_control}: dictamen por validar",
                        $"El técnico emitió el dictamen de la {nombre} y requiere compra o proveedor. Falta tu validación.");
                case AccionBitacora.AutorizacionValidada:
                    return new Aviso(await CorreosDeRolAsync(Rol.SubdirAdmin, ct), $"Orden {orden.Num_control}: visto bueno",
                        $"El Encargado validó el gasto de la {nombre}. Falta tu visto bueno.");
                case AccionBitacora.VistoBuenoDado:
                    return new Aviso(await CorreosDeRolAsync(Rol.Finanzas, ct), $"Orden {orden.Num_control}: autorización del gasto",
                        $"La {nombre} tiene el visto bueno del Subdirector. Falta la autorización de Recursos Financieros.");
                case AccionBitacora.OrdenAutorizada:
                    // El gasto autorizado se avisa al técnico, o al Encargado si la orden es externa (no tiene técnico)
                    return new Aviso(orden.Ejecucion == TipoEjecucion.Externo ? await CorreosDeRolAsync(Rol.JefeEjecutor, ct) : [orden.Tecnico],
                        $"Orden {orden.Num_control}: gasto autorizado", $"Se autorizó el gasto de la {nombre}. Ya puede continuar.");
                case AccionBitacora.AutorizacionRechazada:
                    return new Aviso(await CorreosDeRolAsync(Rol.JefeEjecutor, ct), $"Orden {orden.Num_control}: autorización rechazada",
                        $"Se rechazó la autorización del gasto de la {nombre}." + Motivo(registro));
                case AccionBitacora.TrabajoFinalizado:
                    return new Aviso(await CorreosDeRolAsync(Rol.JefeEjecutor, ct), $"Orden {orden.Num_control}: trabajo finalizado",
                        $"El técnico finalizó la {nombre}. Falta que la revises y la cierres.");
                case AccionBitacora.CierreRechazado:
                    return new Aviso([orden.Tecnico], $"Orden {orden.Num_control}: cierre rechazado",
                        $"El Encargado no cerró la {nombre} porque no quedó conforme." + Motivo(registro));
                case AccionBitacora.OrdenCerrada:
                    return new Aviso([orden.Solicitante, orden.Tecnico], $"Orden {orden.Num_control} cerrada", $"Se cerró la {nombre}.");
                case AccionBitacora.OrdenCancelada or AccionBitacora.OrdenCanceladaPorRechazo:
                    return new Aviso([orden.Solicitante, orden.Tecnico], $"Orden {orden.Num_control} cancelada",
                        $"Se canceló la {nombre}." + Motivo(registro));
                default:
                    return null;
            }
        }

        // ---------- Destinatarios ----------

        private async Task<string[]> CorreosDeRolAsync(string rol, CancellationToken ct) =>
            await _context.Usuarios.AsNoTracking().Where(u => u.activo && u.Rol!.RolNombre == rol).Select(u => u.Correo).ToArrayAsync(ct);

        // El jefe del área o, si no tiene o está desactivado, el del área de la que depende
        private async Task<string?> CorreoDelJefeDeAreaAsync(int areaId, CancellationToken ct)
        {
            int? actual = areaId;
            for (var nivel = 0; nivel < MaximoNivelesDeArea && actual is { } id; nivel++)
            {
                var area = await _context.Areas.AsNoTracking().Where(a => a.Id == id)
                    .Select(a => new { a.AreaPadreId, Jefe = a.Jefe != null && a.Jefe.activo ? a.Jefe.Correo : null })
                    .FirstOrDefaultAsync(ct);
                if (area is null) return null;
                if (area.Jefe is not null) return area.Jefe;
                actual = area.AreaPadreId;
            }
            return null;
        }

        private static string Motivo(RegistroBitacora registro) =>
            string.IsNullOrWhiteSpace(registro.Detalle) ? string.Empty : $" Motivo: {registro.Detalle}";
    }
}
