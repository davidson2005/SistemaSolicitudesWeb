using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using SistemaSolicitudesApplication.Common;
using SistemaSolicitudesApplication.Common.Interfaces;
using SistemaSolicitudesCore.Entidades.Auditoria;
using SistemaSolicitudesCore.Entidades.Ordenes;
using SistemaSolicitudesCore.Entidades.Usuarios;
using System.Globalization;
using System.Security.Cryptography;

namespace SistemaSolicitudesApplication.Ordenes
{
    public interface IAutorizacionService
    {
        Task<ResultadoServicio> ValidarAsync(int numControl);
        Task<ResultadoServicio> DarVistoBuenoAsync(int numControl);
        // Revisa lo mismo que AutorizarAsync antes de leer la cotización, para no cargar 5 MB por una petición que se va a rechazar
        Task<ResultadoServicio> PuedeAutorizarAsync(int numControl);
        Task<ResultadoServicio> AutorizarAsync(int numControl, AutorizarOrdenDto datos, byte[] cotizacion);
        Task<ResultadoServicio> RechazarAsync(int numControl, string? motivo);
        Task<ResultadoServicio> ReabrirAsync(int numControl, string? motivo);
        Task<ResultadoServicio> CancelarAsync(int numControl, string? motivo);
        Task<ResultadoServicio<AutorizacionDto>> ObtenerAsync(int numControl);
        Task<ResultadoServicio<EvidenciaArchivoDto>> AbrirCotizacionAsync(int numControl);
    }

    // La autorización del gasto de una orden: el jefe ejecutor valida, el subdirector da el visto bueno y Finanzas fija la
    // partida y el monto y sube la cotización. Al autorizarse, la orden pasa sola a EnProceso. Cada decisión queda en la tabla
    // inmutable DecisionesAutorizacion (que la purga de la bitácora no toca) y también en la bitácora
    public class AutorizacionService : IAutorizacionService
    {
        private const int MaximoMotivo = DecisionAutorizacion.MaximoMotivo;
        private const int MaximoDetalle = 500;
        private const decimal MaximoMonto = 99_999_999.99m;
        private const string MensajeSesionAnterior = "Tu sesión es anterior a este cambio. Vuelve a iniciar sesión.";

        private readonly IAplicacionDbContext _context;
        private readonly TimeProvider _reloj;
        private readonly IUsuarioActual _usuario;
        private readonly IAlmacenEvidencias _almacen;
        private readonly ILogger<AutorizacionService> _logger;

        public AutorizacionService(IAplicacionDbContext context, TimeProvider reloj, IUsuarioActual usuario,
            IAlmacenEvidencias almacen, ILogger<AutorizacionService> logger)
        {
            _context = context;
            _reloj = reloj;
            _usuario = usuario;
            _almacen = almacen;
            _logger = logger;
        }

        private DateTime Ahora() => _reloj.GetLocalNow().DateTime;

        // ---------- Pasos que solo avanzan ----------

        // PorValidar -> PorVoBo
        public Task<ResultadoServicio> ValidarAsync(int numControl) =>
            AvanzarAsync(numControl, Rol.ValidanAutorizacion, "Solo el jefe ejecutor puede validar el dictamen.",
                AutorizacionOrden.PorValidar, AutorizacionOrden.PorVoBo, AccionBitacora.AutorizacionValidada);

        // PorVoBo -> PorPresupuesto
        public Task<ResultadoServicio> DarVistoBuenoAsync(int numControl) =>
            AvanzarAsync(numControl, Rol.DanVistoBueno, "Solo el subdirector puede dar el visto bueno.",
                AutorizacionOrden.PorVoBo, AutorizacionOrden.PorPresupuesto, AccionBitacora.VistoBuenoDado);

        private async Task<ResultadoServicio> AvanzarAsync(int numControl, string rolesPermitidos, string mensajeRol,
            AutorizacionOrden desde, AutorizacionOrden hacia, string accion)
        {
            var (permiso, usuarioId) = await ComprobarPermisoAsync(rolesPermitidos, mensajeRol);
            if (permiso is not null) return permiso;

            var (error, orden) = await CargarOrdenAsync(numControl, desde);
            if (error is not null) return error;

            orden!.AvanzarAutorizacion(desde, hacia);
            _context.DecisionesAutorizacion.Add(DecisionAutorizacion.Crear(numControl, desde, ResolucionAutorizacion.Aprobada, usuarioId, Ahora()));
            _context.Bitacora.Add(RegistroBitacora.Crear(EntidadBitacora.Orden, numControl.ToString(), accion, usuarioId, Ahora()));
            return await GuardarAsync(numControl);
        }

        // ---------- Autorizar (Finanzas) ----------

        public async Task<ResultadoServicio> PuedeAutorizarAsync(int numControl)
        {
            var (permiso, _) = await ComprobarPermisoAsync(Rol.AutorizanGasto, "Solo Finanzas puede autorizar el gasto.");
            if (permiso is not null) return permiso;

            var (error, _) = await CargarOrdenAsync(numControl, AutorizacionOrden.PorPresupuesto);
            return error ?? ResultadoServicio.Ok();
        }

        // PorPresupuesto -> Autorizada, y la orden pasa a EnProceso (la interna desde EnDiagnostico, la externa desde Asignada)
        public async Task<ResultadoServicio> AutorizarAsync(int numControl, AutorizarOrdenDto datos, byte[] cotizacion)
        {
            var (permiso, usuarioId) = await ComprobarPermisoAsync(Rol.AutorizanGasto, "Solo Finanzas puede autorizar el gasto.");
            if (permiso is not null) return permiso;

            var (error, orden) = await CargarOrdenAsync(numControl, AutorizacionOrden.PorPresupuesto);
            if (error is not null) return error;

            // ---- Datos: todo se revisa antes de guardar algo ----
            var partida = datos.Partida?.Trim();
            if (partida is not { Length: 5 } || !partida.All(char.IsAsciiDigit))
                return ResultadoServicio.Invalido("La partida debe tener exactamente 5 dígitos, por ejemplo 35101.");

            // Más de 2 decimales se rechazan: la columna es decimal(18,2) y redondearía por debajo de cero o por encima del tope
            if (datos.MontoAutorizado is not ({ } monto and > 0 and <= MaximoMonto) || decimal.Round(monto, 2) != monto)
                return ResultadoServicio.Invalido("Escribe el monto autorizado (mayor a cero y con máximo 2 decimales).");

            // Una orden externa no tiene dictamen, así que no hay costo contra el cual justificar el monto
            var costoEstimado = await _context.Dictamenes
                .Where(d => d.Num_Control == numControl).Select(d => d.CostoEstimado).FirstOrDefaultAsync();
            string? motivoMonto = null;
            if (costoEstimado is { } estimado && monto != estimado)
            {
                motivoMonto = datos.MotivoCambioMonto?.Trim();
                if (string.IsNullOrEmpty(motivoMonto))
                    return ResultadoServicio.Invalido($"El monto es distinto al costo estimado ({estimado:0.00}). Escribe el motivo del cambio.");
                if (motivoMonto.Length > MaximoMotivo)
                    return ResultadoServicio.Invalido($"El motivo no puede pasar de {MaximoMotivo} caracteres.");
            }

            // ---- Cotización ----
            if (cotizacion.Length == 0 || cotizacion.Length > CotizacionOrden.MaximoBytes)
                return ResultadoServicio.Invalido($"La cotización debe pesar entre 1 byte y {CotizacionOrden.MaximoBytes / (1024 * 1024)} MB.");
            if (TipoDocumento.Detectar(cotizacion) is not { } tipo)
                return ResultadoServicio.Invalido("La cotización no es un PDF, JPG o PNG válido.");

            // ---- Guardado: el archivo primero, luego una sola grabación en la base ----
            string? nombre = null;
            try
            {
                nombre = await _almacen.GuardarAsync(cotizacion, tipo.Extension);
                var hash = Convert.ToHexString(SHA256.HashData(cotizacion)).ToLowerInvariant();

                orden!.Autorizar(partida, monto);

                _context.CotizacionesOrden.Add(CotizacionOrden.Crear(numControl, usuarioId, nombre, tipo.Tipo, cotizacion.Length, hash, Ahora()));
                _context.DecisionesAutorizacion.Add(DecisionAutorizacion.Crear(numControl, AutorizacionOrden.PorPresupuesto,
                    ResolucionAutorizacion.Aprobada, usuarioId, Ahora(), motivoMonto, partida, monto));

                var detalle = $"Partida {partida}; monto {monto.ToString("0.00", CultureInfo.InvariantCulture)}"
                    + (motivoMonto is null ? "" : $"; {motivoMonto}");
                _context.Bitacora.Add(RegistroBitacora.Crear(EntidadBitacora.Orden, numControl.ToString(),
                    AccionBitacora.OrdenAutorizada, usuarioId, Ahora(), Recortar(detalle)));

                await _context.SaveChangesAsync();
                return ResultadoServicio.Ok();
            }
            catch (DbUpdateException ex)
            {
                await DescartarSiNoSeGuardoAsync(nombre);
                // Concurrencia: otra persona ya movió la autorización. LlaveDuplicada: ya hay cotización de esta orden.
                // Cualquier otra falla (timeout, deadlock, trigger) no debe hacerle creer a Finanzas que ya quedó autorizada
                if (ex is DbUpdateConcurrencyException)
                    return ResultadoServicio.Conflicto("La orden cambió mientras la autorizabas. Actualiza e inténtalo de nuevo.");
                if (ex is LlaveDuplicadaException)
                    return ResultadoServicio.Conflicto("Esta orden ya tiene cotización y no se puede reemplazar.");
                _logger.LogError(ex, "No se pudo guardar la autorización de la orden {Orden}", numControl);
                return ResultadoServicio.Conflicto("No se pudo guardar la autorización. Revisa la orden e inténtalo de nuevo.");
            }
            catch
            {
                await DescartarSiNoSeGuardoAsync(nombre);
                throw;
            }
        }

        // ---------- Rechazar, reabrir y cancelar ----------

        // PorValidar, PorVoBo o PorPresupuesto -> Rechazada. Rechaza quien tiene el paso en que está la orden (o SUPER_ADMIN).
        // La orden no cambia de Estado: sigue en EnDiagnostico (interna) o Asignada (externa)
        public async Task<ResultadoServicio> RechazarAsync(int numControl, string? motivo)
        {
            var (permiso, usuarioId) = await ComprobarPermisoAsync(Rol.RechazanAutorizacion, "Tu rol no puede rechazar la autorización.");
            if (permiso is not null) return permiso;
            if (ValidarMotivo(motivo, "Escribe el motivo del rechazo.", out var texto) is { } invalido) return invalido;

            var (error, orden) = await CargarOrdenAsync(numControl,
                AutorizacionOrden.PorValidar, AutorizacionOrden.PorVoBo, AutorizacionOrden.PorPresupuesto);
            if (error is not null) return error;

            var paso = orden!.Autorizacion;
            if (_usuario.Rol != Rol.SuperAdmin && _usuario.Rol != RolDelPaso(paso))
                return ResultadoServicio.Prohibido("Solo quien tiene el paso actual de la autorización puede rechazarla.");

            orden.RechazarAutorizacion();
            _context.DecisionesAutorizacion.Add(DecisionAutorizacion.Crear(numControl, paso, ResolucionAutorizacion.Rechazada, usuarioId, Ahora(), texto));
            _context.Bitacora.Add(RegistroBitacora.Crear(EntidadBitacora.Orden, numControl.ToString(),
                AccionBitacora.AutorizacionRechazada, usuarioId, Ahora(), texto));
            return await GuardarAsync(numControl);
        }

        // Rechazada -> otra vez al principio: PorValidar si es interna, PorVoBo si es externa (nace ahí). Con una nota
        public async Task<ResultadoServicio> ReabrirAsync(int numControl, string? motivo)
        {
            var (permiso, usuarioId) = await ComprobarPermisoAsync(Rol.ResuelvenRechazo, "Solo el jefe ejecutor puede reabrir la autorización.");
            if (permiso is not null) return permiso;
            if (ValidarMotivo(motivo, "Escribe la nota para reabrir la autorización.", out var texto) is { } invalido) return invalido;

            var (error, orden) = await CargarOrdenAsync(numControl, AutorizacionOrden.Rechazada);
            if (error is not null) return error;

            orden!.ReabrirAutorizacion();
            _context.DecisionesAutorizacion.Add(DecisionAutorizacion.Crear(numControl, AutorizacionOrden.Rechazada,
                ResolucionAutorizacion.Reabierta, usuarioId, Ahora(), texto));
            _context.Bitacora.Add(RegistroBitacora.Crear(EntidadBitacora.Orden, numControl.ToString(),
                AccionBitacora.AutorizacionReabierta, usuarioId, Ahora(), texto));
            return await GuardarAsync(numControl);
        }

        // Rechazada -> la orden se cancela. La autorización queda Rechazada
        public async Task<ResultadoServicio> CancelarAsync(int numControl, string? motivo)
        {
            var (permiso, usuarioId) = await ComprobarPermisoAsync(Rol.ResuelvenRechazo, "Solo el jefe ejecutor puede cancelar la orden.");
            if (permiso is not null) return permiso;
            if (ValidarMotivo(motivo, "Escribe el motivo de la cancelación.", out var texto) is { } invalido) return invalido;

            var (error, orden) = await CargarOrdenAsync(numControl, AutorizacionOrden.Rechazada);
            if (error is not null) return error;

            orden!.CancelarPorRechazo();
            _context.DecisionesAutorizacion.Add(DecisionAutorizacion.Crear(numControl, AutorizacionOrden.Rechazada,
                ResolucionAutorizacion.Cancelada, usuarioId, Ahora(), texto));
            _context.Bitacora.Add(RegistroBitacora.Crear(EntidadBitacora.Orden, numControl.ToString(),
                AccionBitacora.OrdenCanceladaPorRechazo, usuarioId, Ahora(), texto));
            return await GuardarAsync(numControl);
        }

        // ---------- Consultas ----------

        public async Task<ResultadoServicio<AutorizacionDto>> ObtenerAsync(int numControl)
        {
            if (!await PuedeVerOrdenAsync(numControl))
                return ResultadoServicio<AutorizacionDto>.NoEncontrado($"No existe la orden {numControl}.");

            var datos = await _context.OrdenesDeTrabajo
                .Where(o => o.Num_control == numControl)
                .Select(o => new
                {
                    o.Autorizacion,
                    o.Partida,
                    o.MontoAutorizado,
                    CostoEstimado = o.Dictamen == null ? (decimal?)null : o.Dictamen.CostoEstimado,
                    Cotizacion = o.Cotizacion == null ? null : new EvidenciaDto
                    {
                        Id = o.Cotizacion.Id,
                        TipoContenido = o.Cotizacion.TipoContenido,
                        Tamano = o.Cotizacion.Tamano,
                        HashSha256 = o.Cotizacion.HashSha256,
                        Fecha = o.Cotizacion.Fecha
                    },
                    Decisiones = o.Decisiones.OrderBy(d => d.Id).Select(d => new
                    {
                        d.Paso,
                        d.Resolucion,
                        Usuario = d.Usuario.Nombre + " " + d.Usuario.Apellido,
                        d.Fecha,
                        d.Motivo,
                        d.Partida,
                        d.MontoAutorizado
                    }).ToList()
                })
                .FirstOrDefaultAsync();
            if (datos is null)
                return ResultadoServicio<AutorizacionDto>.NoEncontrado($"No existe la orden {numControl}.");

            return ResultadoServicio<AutorizacionDto>.Ok(new AutorizacionDto
            {
                NumControl = numControl,
                Autorizacion = datos.Autorizacion.ToString(),
                Partida = datos.Partida,
                MontoAutorizado = datos.MontoAutorizado,
                CostoEstimado = datos.CostoEstimado,
                Cotizacion = datos.Cotizacion,
                Decisiones = datos.Decisiones.Select(d => new DecisionAutorizacionDto
                {
                    Paso = d.Paso.ToString(),
                    Resolucion = d.Resolucion.ToString(),
                    Usuario = d.Usuario,
                    Fecha = d.Fecha,
                    Motivo = d.Motivo,
                    Partida = d.Partida,
                    MontoAutorizado = d.MontoAutorizado
                }).ToList()
            });
        }

        // La cotización solo la ve quien puede ver la orden; una que no le toca ver sale como si no existiera
        public async Task<ResultadoServicio<EvidenciaArchivoDto>> AbrirCotizacionAsync(int numControl)
        {
            if (!await PuedeVerOrdenAsync(numControl))
                return ResultadoServicio<EvidenciaArchivoDto>.NoEncontrado("No existe esa cotización.");

            var cotizacion = await _context.CotizacionesOrden
                .Where(c => c.Num_Control == numControl)
                .Select(c => new { c.Id, c.NombreArchivo, c.TipoContenido })
                .FirstOrDefaultAsync();
            if (cotizacion is null)
                return ResultadoServicio<EvidenciaArchivoDto>.NoEncontrado("No existe esa cotización.");

            var contenido = await _almacen.AbrirAsync(cotizacion.NombreArchivo);
            if (contenido is null)
            {
                // Hay fila pero no archivo: evidencia de auditoría perdida. Operación debe enterarse, no solo el usuario
                _logger.LogError("Falta en el almacén el archivo {Archivo} de la cotización {Cotizacion} de la orden {Orden}",
                    cotizacion.NombreArchivo, cotizacion.Id, numControl);
                return ResultadoServicio<EvidenciaArchivoDto>.NoEncontrado("El archivo de la cotización no está en el almacén.");
            }

            return ResultadoServicio<EvidenciaArchivoDto>.Ok(new EvidenciaArchivoDto { Contenido = contenido, TipoContenido = cotizacion.TipoContenido });
        }

        // ---------- Ayudas ----------

        // Primero se comprueba que la orden le toca ver (en otra consulta: el filtro por rol no se puede traducir a SQL dentro de ésta)
        private Task<bool> PuedeVerOrdenAsync(int numControl) =>
            OrdenesVisibles.Para(_context, _usuario).AnyAsync(o => o.Num_control == numControl);

        // Sesión y rol del token primero, sin consultar la base: un rol sin permiso no descubre qué órdenes existen. Después se revisa
        // en la base que la cuenta siga activa y con el mismo rol: el token dura horas y autorizar un gasto no puede depender de él
        private async Task<(ResultadoServicio? Error, int UsuarioId)> ComprobarPermisoAsync(string rolesPermitidos, string mensajeRol)
        {
            if (_usuario.Id is not { } id) return (ResultadoServicio.NoAutorizado(MensajeSesionAnterior), 0);
            if (_usuario.Rol is not { } rol || !rolesPermitidos.Split(',').Contains(rol)) return (ResultadoServicio.Prohibido(mensajeRol), 0);

            var vigente = await CuentaVigente.EsVigenteAsync(_context, id, rol);
            if (!vigente)
                return (ResultadoServicio.NoAutorizado("Tu cuenta cambió o ya no está activa. Vuelve a iniciar sesión."), 0);
            return (null, id);
        }

        // La orden (solo si la puede ver el usuario) y que su autorización esté en uno de los pasos esperados
        private async Task<(ResultadoServicio? Error, OrdenDeTrabajo? Orden)> CargarOrdenAsync(int numControl, params AutorizacionOrden[] pasosValidos)
        {
            var orden = await OrdenesVisibles.Para(_context, _usuario).FirstOrDefaultAsync(o => o.Num_control == numControl);
            if (orden is null)
                return (ResultadoServicio.NoEncontrado($"No existe la orden {numControl}."), null);
            // La autorización solo se mueve mientras la orden espera el gasto: la interna en diagnóstico, la externa recién asignada.
            // Sin esto, una orden ya cancelada podría reabrirse y, al autorizarse, volver a EnProceso
            if (orden.Estado is not (EstadoOrden.EnDiagnostico or EstadoOrden.Asignada))
                return (ResultadoServicio.Conflicto("La orden ya no está esperando autorización de gasto."), null);
            if (!pasosValidos.Contains(orden.Autorizacion))
                return (ResultadoServicio.Conflicto("La autorización de esta orden no está en el paso que pide esta acción."), null);
            return (null, orden);
        }

        // Quién decide en cada paso (SUPER_ADMIN siempre puede)
        private static string? RolDelPaso(AutorizacionOrden paso) => paso switch
        {
            AutorizacionOrden.PorValidar => Rol.JefeEjecutor,
            AutorizacionOrden.PorVoBo => Rol.SubdirAdmin,
            AutorizacionOrden.PorPresupuesto => Rol.Finanzas,
            _ => null
        };

        private static ResultadoServicio? ValidarMotivo(string? motivo, string mensajeVacio, out string texto)
        {
            texto = motivo?.Trim() ?? string.Empty;
            if (texto.Length == 0) return ResultadoServicio.Invalido(mensajeVacio);
            if (texto.Length > MaximoMotivo) return ResultadoServicio.Invalido($"El motivo no puede pasar de {MaximoMotivo} caracteres.");
            return null;
        }

        private static string Recortar(string texto) => texto.Length <= MaximoDetalle ? texto : texto[..MaximoDetalle];

        // Estado y Autorizacion son tokens de concurrencia: si otra persona ya movió la orden, no se pisa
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
                // Timeout, deadlock o trigger: no es un conflicto del usuario, pero operación debe enterarse
                _logger.LogError(ex, "No se pudo guardar el cambio de la autorización de la orden {Orden}", numControl);
                return ResultadoServicio.Conflicto("No se pudo guardar el cambio. Revisa la orden e inténtalo de nuevo.");
            }
        }

        // El archivo solo se borra si está comprobado que no quedó registrado en la base. Si no se puede comprobar (por ejemplo,
        // se cayó la conexión justo al confirmar) se deja: es preferible un archivo huérfano que perder evidencia
        private async Task DescartarSiNoSeGuardoAsync(string? nombre)
        {
            if (nombre is null) return;

            try
            {
                if (await _context.CotizacionesOrden.AnyAsync(c => c.NombreArchivo == nombre))
                    return;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "No se pudo comprobar si se guardó la cotización; se conserva el archivo de evidencia {Archivo}", nombre);
                return;
            }

            try { await _almacen.DescartarAsync(nombre); }
            catch (Exception ex)
            {
                // Un archivo huérfano no debe tapar el error original, pero queda anotado para limpiarlo a mano
                _logger.LogWarning(ex, "No se pudo descartar el archivo de cotización {Archivo} que no llegó a registrarse", nombre);
            }
        }
    }
}
