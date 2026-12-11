using Microsoft.EntityFrameworkCore;
using SistemaSolicitudesCore.Entidades.Auditoria;
using SistemaSolicitudesCore.Entidades.Ordenes;
using SistemaSolicitudesCore.Entidades.Solicitudes;
using SistemaSolicitudesCore.Entidades.Usuarios;
using SistemaSolicitudesApplication.Common;
using SistemaSolicitudesApplication.Common.Interfaces;

namespace SistemaSolicitudesApplication.Solicitudes
{
    // Filtros de la tabla de solicitudes (vista Solicitudes y dashboard)
    public class FiltroSolicitudes
    {
        public int Pagina { get; set; } = 1;
        public int TamanoPagina { get; set; } = 10;
        public string? Estado { get; set; }      // nombre de EstadoSolicitud; vacío = todas
        public string? Folio { get; set; }
        public string? Orden { get; set; }       // "recientes" (por defecto) o "antiguas"
        // Solo las que creó quien consulta ("Mis solicitudes"): el jefe ejecutor y el jefe de área ven también las ajenas
        public bool Mias { get; set; }
    }

    public interface ISolicitudService
    {
        Task<ResultadoServicio<PaginaDto<SolicitudRecienteDto>>> ListarAsync(FiltroSolicitudes filtro);
        Task<ResultadoServicio<SolicitudDetalleDto>> ObtenerDetalleAsync(string folio);
        Task<SolicitudesResumenDto> ObtenerResumenAsync();
        Task<ResultadoServicio> AprobarAsync(string folio);
        Task<ResultadoServicio> CancelarAsync(string folio);
        Task<ResultadoServicio> AceptarAsync(string folio);
        Task<ResultadoServicio> RechazarAsync(string folio, string? motivo);
        Task<ResultadoServicio<SolicitudCreadaDto>> CrearAsync(CrearSolicitudDto datos, string correoSolicitante);
    }

    public class SolicitudService : ISolicitudService
    {
        private const int TamanoMaximoPagina = 50;
        private const int IntentosFolio = 3;

        // Solicitudes que una persona puede tener abiertas (por aprobar o pendientes) a la vez; SUPER_ADMIN no tiene tope
        private const int MaximoSolicitudesAbiertas = 5;

        private readonly IAplicacionDbContext _context;
        private readonly TimeProvider _reloj;
        private readonly IUsuarioActual _usuario;

        public SolicitudService(IAplicacionDbContext context, TimeProvider reloj, IUsuarioActual usuario)
        {
            _context = context;
            _reloj = reloj;
            _usuario = usuario;
        }

        // Hora local del servidor; en las pruebas se usa un reloj fijo
        private DateTime Ahora() => _reloj.GetLocalNow().DateTime;

        // Las solicitudes que el usuario puede ver. Todos los roles crean solicitudes, así que cada quien ve siempre las suyas;
        // las ajenas solo el administrador, el jefe ejecutor y el jefe de área. Sin Id en el token (sesión antigua), ninguna
        private async Task<IQueryable<Solicitud>> VisiblesAsync()
        {
            var consulta = _context.Solicitudes.AsQueryable();
            if (_usuario.Rol == Rol.SuperAdmin)
                return consulta;
            if (_usuario.Id is not { } usuarioId)
                return consulta.Where(_ => false);

            switch (_usuario.Rol)
            {
                // Las ajenas le llegan cuando el jefe del área ya las aprobó; las suyas, desde que las crea
                case Rol.JefeEjecutor:
                    return consulta.Where(s => s.Estado != EstadoSolicitud.PorAprobar || s.UsuarioId_Solicitante == usuarioId);

                // Las de las áreas que dirige y sus subáreas, más las que él mismo creó (puede crear en su propia área aunque no la dirija)
                case Rol.JefeAreaSolicitante:
                    var areas = await AmbitoDeAreas.AreasQueDirigeAsync(_context, usuarioId);
                    return consulta.Where(s => areas.Contains(s.AreaID_Solicitante) || s.UsuarioId_Solicitante == usuarioId);

                case Rol.Solicitante or Rol.Tecnico or Rol.JefeOficina or Rol.SubdirAdmin or Rol.Finanzas:
                    return consulta.Where(s => s.UsuarioId_Solicitante == usuarioId);

                // Un rol que no está en la lista no ve nada: cerrado por defecto
                default:
                    return consulta.Where(_ => false);
            }
        }

        public async Task<ResultadoServicio<PaginaDto<SolicitudRecienteDto>>> ListarAsync(FiltroSolicitudes filtro)
        {
            var pagina = Math.Max(1, filtro.Pagina);
            var tamanoPagina = filtro.TamanoPagina is < 1 or > TamanoMaximoPagina ? 10 : filtro.TamanoPagina;

            var consulta = await VisiblesAsync();

            if (filtro.Mias)
                consulta = _usuario.Id is { } usuarioId
                    ? consulta.Where(s => s.UsuarioId_Solicitante == usuarioId)
                    : consulta.Where(_ => false);

            if (!string.IsNullOrWhiteSpace(filtro.Estado))
            {
                if (!Enum.TryParse<EstadoSolicitud>(filtro.Estado, true, out var estado))
                    return ResultadoServicio<PaginaDto<SolicitudRecienteDto>>.Invalido($"Estado no válido: {filtro.Estado}.");
                consulta = consulta.Where(s => s.Estado == estado);
            }

            if (!string.IsNullOrWhiteSpace(filtro.Folio))
            {
                var termino = filtro.Folio.Trim();
                consulta = consulta.Where(s => s.Folio.Contains(termino));
            }

            consulta = filtro.Orden == "antiguas"
                ? consulta.OrderBy(s => s.Fecha_Elaboracion)
                : consulta.OrderByDescending(s => s.Fecha_Elaboracion);

            var total = await consulta.CountAsync();

            // Una página pasada del final devuelve la última (la primera si no hay nada) en vez de una página vacía con un total que no cuadra
            pagina = Math.Min(pagina, Math.Max(1, (int)Math.Ceiling(total / (double)tamanoPagina)));

            var filas = await consulta
                .Skip((pagina - 1) * tamanoPagina)
                .Take(tamanoPagina)
                .Select(s => new
                {
                    s.Folio,
                    // La solicitud no tiene tipo de servicio: se toma el de su orden de trabajo más reciente
                    TipoServicio = s.OrdenesDeTrabajo
                        .OrderByDescending(o => o.FechaRealizacion)
                        .Select(o => o.TipoServicio.Nombre)
                        .FirstOrDefault(),
                    s.Descripcion_Servicio,
                    Solicitante = s.Usuario_Solicitante.Nombre + " " + s.Usuario_Solicitante.Apellido,
                    Area = s.Area.Nombre,
                    s.Fecha_Elaboracion,
                    s.Estado,
                    // El avance del trabajo se toma de la orden más reciente
                    EstadoOrden = s.OrdenesDeTrabajo
                        .OrderByDescending(o => o.FechaRealizacion)
                        .Select(o => (EstadoOrden?)o.Estado)
                        .FirstOrDefault()
                })
                .ToListAsync();

            return ResultadoServicio<PaginaDto<SolicitudRecienteDto>>.Ok(new PaginaDto<SolicitudRecienteDto>
            {
                Pagina = pagina,
                TamanoPagina = tamanoPagina,
                Total = total,
                Datos = filas.Select(f => new SolicitudRecienteDto
                {
                    Folio = f.Folio,
                    TipoServicio = f.TipoServicio ?? "Sin asignar",
                    Descripcion = f.Descripcion_Servicio,
                    Solicitante = f.Solicitante.Trim(),
                    Area = f.Area,
                    Fecha = f.Fecha_Elaboracion,
                    Estado = f.Estado.ToString(),
                    EstadoOrden = f.EstadoOrden?.ToString()
                }).ToList()
            });
        }

        public async Task<ResultadoServicio<SolicitudDetalleDto>> ObtenerDetalleAsync(string folio)
        {
            // Una solicitud que no le toca ver sale igual que una que no existe, para no confirmar que el folio existe
            var detalle = await (await VisiblesAsync())
                .Where(s => s.Folio == folio)
                .Select(s => new SolicitudDetalleDto
                {
                    Folio = s.Folio,
                    TipoServicio = s.OrdenesDeTrabajo
                        .OrderByDescending(o => o.FechaRealizacion)
                        .Select(o => o.TipoServicio.Nombre)
                        .FirstOrDefault() ?? "Sin asignar",
                    Descripcion = s.Descripcion_Servicio,
                    Solicitante = s.Usuario_Solicitante.Nombre + " " + s.Usuario_Solicitante.Apellido,
                    CorreoSolicitante = s.Usuario_Solicitante.Correo,
                    Area = s.Area.Nombre,
                    Edificio = s.Edificio == null ? null : s.Edificio.Nombre,
                    LugarFalla = s.LugarFalla,
                    Ejecucion = s.Ejecucion != null ? s.Ejecucion.ToString() : null,
                    Fecha = s.Fecha_Elaboracion,
                    FechaRespuesta = s.FechaRespuesta,
                    Estado = s.Estado.ToString(),
                    MotivoRechazo = s.MotivoRechazo,
                    // La orden de trabajo más reciente (las solicitudes en proceso la muestran)
                    Orden = s.OrdenesDeTrabajo
                        .OrderByDescending(o => o.FechaRealizacion)
                        .Select(o => new OrdenResumenDto
                        {
                            NumControl = o.Num_control,
                            Estado = o.Estado.ToString(),
                            TipoServicio = o.TipoServicio.Nombre,
                            Tecnico = o.TecnicoAsignado != null
                                ? o.TecnicoAsignado.Nombre + " " + o.TecnicoAsignado.Apellido
                                : o.ProveedorExterno,
                            Fecha = o.FechaRealizacion,
                            TrabajoARealizar = o.TrabajoARealizar,
                            TrabajoRealizado = o.TrabajoRealizado,
                            DiasEstimados = o.DiasEstimados
                        })
                        .FirstOrDefault()
                })
                .FirstOrDefaultAsync();

            if (detalle is null)
                return ResultadoServicio<SolicitudDetalleDto>.NoEncontrado($"No existe la solicitud {folio}.");

            detalle.Solicitante = detalle.Solicitante.Trim();
            return ResultadoServicio<SolicitudDetalleDto>.Ok(detalle);
        }

        public async Task<SolicitudesResumenDto> ObtenerResumenAsync()
        {
            var hoy = Ahora().Date;
            var hace30Dias = hoy.AddDays(-30);

            // Minutos entre que se creó la solicitud y que se aceptó o rechazó (null si no hay respondidas).
            // shortcut: el promedio se calcula en memoria para no usar funciones propias de SQL Server;
            // si las respondidas en 30 días llegan a miles, mover el cálculo a una consulta en Infrastructure
            var visibles = await VisiblesAsync();
            var respondidas = await visibles
                .Where(s => s.FechaRespuesta != null && s.FechaRespuesta >= hace30Dias)
                .Select(s => new { s.Fecha_Elaboracion, FechaRespuesta = s.FechaRespuesta!.Value })
                .ToListAsync();

            return new SolicitudesResumenDto
            {
                SolicitudesHoy = await visibles.CountAsync(s => s.Fecha_Elaboracion >= hoy),
                PorAtender = await visibles.CountAsync(s => s.Estado == EstadoSolicitud.Pendiente),
                TiempoRespuestaMinutos = respondidas.Count == 0
                    ? null
                    : respondidas.Average(s => (s.FechaRespuesta - s.Fecha_Elaboracion).TotalMinutes)
            };
        }

        // El jefe del área del solicitante la aprueba y pasa al departamento ejecutor (SUPER_ADMIN puede hacerlo por él)
        public Task<ResultadoServicio> AprobarAsync(string folio)
        {
            return CambiarEstadoAsync(folio,
                // Un jefe no aprueba una solicitud que él mismo creó (por ejemplo si la hizo antes de ser jefe del área)
                tienePermiso: async s => _usuario.Rol == Rol.SuperAdmin
                    || (_usuario.Rol == Rol.JefeAreaSolicitante && s.UsuarioId_Solicitante != _usuario.Id && await DirigeElAreaAsync(s)),
                estadoValido: s => s.EstaPorAprobar,
                mensajeConflicto: "Solo se pueden aprobar solicitudes que esperan la aprobación del jefe del área.",
                aplicar: s => s.Aprobar(),
                accion: AccionBitacora.AprobadaPorJefe);
        }

        // Una solicitud aceptada queda lista para generar su orden de trabajo
        public Task<ResultadoServicio> AceptarAsync(string folio)
        {
            return CambiarEstadoAsync(folio,
                tienePermiso: s => Task.FromResult(_usuario.Rol is Rol.SuperAdmin or Rol.JefeEjecutor),
                estadoValido: s => s.EstaPendiente,
                mensajeConflicto: "Solo se pueden aceptar solicitudes pendientes.",
                aplicar: s => s.Aceptar(Ahora()),
                accion: AccionBitacora.Aceptada);
        }

        // Una solicitud rechazada guarda el motivo. El jefe del área rechaza las que esperan su aprobación;
        // el departamento ejecutor, las pendientes; SUPER_ADMIN, cualquiera de las dos
        public Task<ResultadoServicio> RechazarAsync(string folio, string? motivo)
        {
            motivo = motivo?.Trim();
            if (string.IsNullOrEmpty(motivo))
                return Task.FromResult(ResultadoServicio.Invalido("El motivo del rechazo es obligatorio."));

            return CambiarEstadoAsync(folio,
                tienePermiso: async s => _usuario.Rol switch
                {
                    Rol.SuperAdmin => true,
                    Rol.JefeEjecutor => s.EstaPendiente,
                    Rol.JefeAreaSolicitante => s.EstaPorAprobar && s.UsuarioId_Solicitante != _usuario.Id && await DirigeElAreaAsync(s),
                    _ => false
                },
                estadoValido: s => s.EstaPorAprobar || s.EstaPendiente,
                mensajeConflicto: "Solo se pueden rechazar solicitudes por aprobar o pendientes.",
                aplicar: s => s.Rechazar(motivo, Ahora()),
                accion: AccionBitacora.Rechazada,
                detalle: motivo);
        }

        // El solicitante cancela la suya mientras nadie la haya aceptado (SUPER_ADMIN, cualquiera)
        public Task<ResultadoServicio> CancelarAsync(string folio)
        {
            return CambiarEstadoAsync(folio,
                tienePermiso: s => Task.FromResult(_usuario.Rol == Rol.SuperAdmin || s.UsuarioId_Solicitante == _usuario.Id),
                estadoValido: s => s.EstaPorAprobar || s.EstaPendiente,
                mensajeConflicto: "Solo se pueden cancelar solicitudes por aprobar o pendientes.",
                aplicar: s => s.Cancelar(),
                accion: AccionBitacora.Cancelada);
        }

        // Registra una solicitud nueva como Pendiente con el siguiente folio del año (SOL-26-001, SOL-26-002...).
        // El solicitante es quien inició sesión (el correo viene del JWT, no del formulario)
        public async Task<ResultadoServicio<SolicitudCreadaDto>> CrearAsync(CrearSolicitudDto datos, string correoSolicitante)
        {
            var descripcion = datos.Descripcion?.Trim();
            if (string.IsNullOrEmpty(descripcion))
                return ResultadoServicio<SolicitudCreadaDto>.Invalido("Describe el servicio solicitado o la falla a reparar.");

            if (!Enum.TryParse<TipoEjecucion>(datos.Ejecucion, true, out var ejecucion) || !Enum.IsDefined(ejecucion))
                return ResultadoServicio<SolicitudCreadaDto>.Invalido("Selecciona si el servicio es interno o externo.");

            if (!await _context.Edificios.AnyAsync(e => e.Id == datos.EdificioId))
                return ResultadoServicio<SolicitudCreadaDto>.Invalido("El edificio seleccionado no existe.");

            // El lugar se elige de la lista del edificio (se guarda su nombre del catálogo, no el texto del cliente) o se escribe en "Otro"
            string lugar;
            if (datos.LugarId is { } lugarId)
            {
                var delCatalogo = await _context.Lugares.AsNoTracking()
                    .Where(l => l.Id == lugarId && l.Activo)
                    .Select(l => new { l.EdificioId, l.Nombre })
                    .FirstOrDefaultAsync();
                if (delCatalogo is null)
                    return ResultadoServicio<SolicitudCreadaDto>.Invalido("El lugar seleccionado no existe o ya no está disponible.");
                if (delCatalogo.EdificioId != datos.EdificioId)
                    return ResultadoServicio<SolicitudCreadaDto>.Invalido("El lugar seleccionado no es de ese edificio.");
                lugar = delCatalogo.Nombre;
            }
            else
            {
                var escrito = datos.LugarFalla?.Trim();
                if (string.IsNullOrEmpty(escrito))
                    return ResultadoServicio<SolicitudCreadaDto>.Invalido("Escribe el lugar de la falla (aula, laboratorio, pasillo...).");
                if (escrito.Length > 100)
                    return ResultadoServicio<SolicitudCreadaDto>.Invalido("El lugar no puede pasar de 100 caracteres.");
                lugar = escrito;
            }

            // Se usa el Id del token; el correo solo cuando el token no lo trae (tokens anteriores), porque si alguien
            // cambia su correo, el correo viejo podría caer en otro usuario
            var solicitante = await (_usuario.Id is { } idToken
                    ? _context.Usuarios.Where(u => u.Id == idToken && u.activo)
                    : _context.Usuarios.Where(u => u.Correo == correoSolicitante && u.activo))
                .Select(u => new { u.Id, u.AreaId })
                .FirstOrDefaultAsync();
            if (solicitante is null)
                return ResultadoServicio<SolicitudCreadaDto>.NoAutorizado("Tu usuario no existe o está inactivo. Vuelve a iniciar sesión.");

            // El área de la solicitud es la de quien reporta: de ella depende qué jefe aprueba. Solo SUPER_ADMIN
            // puede elegirla, cuando registra en nombre de otra persona. El lugar de la falla va aparte (edificio y lugar)
            var areaId = _usuario.Rol == Rol.SuperAdmin ? datos.AreaId ?? solicitante.AreaId : solicitante.AreaId;
            if (areaId is null)
                return ResultadoServicio<SolicitudCreadaDto>.Conflicto(_usuario.Rol == Rol.SuperAdmin
                    ? "Selecciona el área solicitante."
                    : "Tu usuario no tiene área asignada. Pídesela al administrador.");
            if (!await _context.Areas.AnyAsync(a => a.Id == areaId))
                return ResultadoServicio<SolicitudCreadaDto>.Invalido("El área seleccionada no existe.");

            // Tope de solicitudes abiertas (por aprobar o pendientes) por persona, para no saturar a los jefes.
            // shortcut: sin bloqueo; varias peticiones simultáneas de la misma persona podrían pasar de 5. Es una medida de orden,
            // no de seguridad; si hace falta exactitud, bloquear por usuario (sp_getapplock) en Infrastructure antes de contar
            if (_usuario.Rol != Rol.SuperAdmin)
            {
                var abiertas = await _context.Solicitudes.CountAsync(s => s.UsuarioId_Solicitante == solicitante.Id
                    && (s.Estado == EstadoSolicitud.PorAprobar || s.Estado == EstadoSolicitud.Pendiente));
                if (abiertas >= MaximoSolicitudesAbiertas)
                    return ResultadoServicio<SolicitudCreadaDto>.Conflicto(
                        $"Ya tienes {MaximoSolicitudesAbiertas} solicitudes abiertas. Espera a que se atiendan o cancela alguna.");
            }

            // Quien dirige el área de la solicitud (o un área que la contiene) y SUPER_ADMIN no necesitan que nadie la apruebe:
            // pasa directo al departamento ejecutor. Lo decide Area.JefeId, no el rol. Si el área no tiene jefe, nadie puede
            // aprobarla: la alerta del dashboard avisa y SUPER_ADMIN la resuelve
            var requiereAprobacion = _usuario.Rol != Rol.SuperAdmin
                && !(await AmbitoDeAreas.AreasQueDirigeAsync(_context, solicitante.Id)).Contains(areaId.Value);

            // Si dos solicitudes se registran al mismo tiempo pueden calcular el mismo folio:
            // la segunda choca con la llave primaria y se reintenta con el siguiente
            for (var intento = 1; ; intento++)
            {
                var folio = await SiguienteFolioAsync();
                if (folio is null)
                    return ResultadoServicio<SolicitudCreadaDto>.Conflicto(
                        $"Se alcanzó el máximo de {Solicitud.MaximoFoliosPorAnio} folios del año.");

                var solicitud = Solicitud.Crear(folio, descripcion, areaId.Value, solicitante.Id, ejecucion, Ahora(), requiereAprobacion,
                    datos.EdificioId, lugar, datos.LugarId);
                var registro = RegistroBitacora.Crear(EntidadBitacora.Solicitud, folio, AccionBitacora.Creada, solicitante.Id, Ahora(),
                    requiereAprobacion ? "Espera la aprobación del jefe del área." : null);
                _context.Solicitudes.Add(solicitud);
                _context.Bitacora.Add(registro);

                try
                {
                    await _context.SaveChangesAsync();
                    return ResultadoServicio<SolicitudCreadaDto>.Ok(new SolicitudCreadaDto { Folio = solicitud.Folio });
                }
                // Solo se reintenta si chocó el folio; cualquier otro error sube tal cual
                catch (LlaveDuplicadaException) when (intento < IntentosFolio)
                {
                    // Remove sobre una entidad Added solo la deja de rastrear (no borra nada)
                    _context.Solicitudes.Remove(solicitud);
                    _context.Bitacora.Remove(registro);
                }
                // Si el lugar se borró o desactivó entre la validación y el guardado, la llave foránea falla: se responde igual que
                // a un lugar que ya no está. Si el lugar sigue disponible, el error era otro y sube tal cual
                catch (DbUpdateException) when (datos.LugarId is not null)
                {
                    _context.Solicitudes.Remove(solicitud);
                    _context.Bitacora.Remove(registro);
                    if (await _context.Lugares.AsNoTracking().AnyAsync(l => l.Id == datos.LugarId && l.Activo))
                        throw;
                    return ResultadoServicio<SolicitudCreadaDto>.Invalido("El lugar seleccionado no existe o ya no está disponible.");
                }
            }
        }

        // Busca el último folio del año; el formato y el límite por año los decide Solicitud.
        // Devuelve null si ya no quedan folios en el año
        private async Task<string?> SiguienteFolioAsync()
        {
            var anio = Ahora().Year;
            var prefijo = Solicitud.PrefijoFolio(anio);
            var ultimo = await _context.Solicitudes
                .Where(s => s.Folio.StartsWith(prefijo))
                .OrderByDescending(s => s.Folio)
                .Select(s => s.Folio)
                .FirstOrDefaultAsync();

            return Solicitud.SiguienteFolio(anio, ultimo);
        }

        // true si el usuario es jefe del área de la solicitud (o de un área que la contiene)
        private async Task<bool> DirigeElAreaAsync(Solicitud solicitud)
        {
            if (_usuario.Id is not { } id) return false;
            return (await AmbitoDeAreas.AreasQueDirigeAsync(_context, id)).Contains(solicitud.AreaID_Solicitante);
        }

        // Cambia el estado de una solicitud y deja el registro en la bitácora en el mismo guardado.
        // Solo la encuentra si le toca verla (si no, responde como si no existiera); después revisa el permiso (403)
        // y el estado (409). Estado es token de concurrencia: si dos personas responden a la vez, el UPDATE de la
        // segunda no encuentra la fila en el estado que leyó y recibe 409, sin dejar su registro en la bitácora
        private async Task<ResultadoServicio> CambiarEstadoAsync(string folio,
            Func<Solicitud, Task<bool>> tienePermiso, Func<Solicitud, bool> estadoValido, string mensajeConflicto,
            Action<Solicitud> aplicar, string accion, string? detalle = null)
        {
            if (_usuario.Id is not { } usuarioId)
                return ResultadoServicio.NoAutorizado("Tu sesión es anterior a este cambio. Vuelve a iniciar sesión.");

            // Un token de un usuario desactivado o borrado no puede cambiar nada (y la bitácora necesita un usuario que exista)
            if (!await _context.Usuarios.AnyAsync(u => u.Id == usuarioId && u.activo))
                return ResultadoServicio.NoAutorizado("Tu usuario no existe o está inactivo. Vuelve a iniciar sesión.");

            var solicitud = await (await VisiblesAsync()).FirstOrDefaultAsync(s => s.Folio == folio);
            if (solicitud is null)
                return ResultadoServicio.NoEncontrado($"No existe la solicitud {folio}.");

            if (!await tienePermiso(solicitud))
                return ResultadoServicio.Prohibido($"Tu rol no puede hacer esto con la solicitud {folio}.");

            if (!estadoValido(solicitud))
                return ResultadoServicio.Conflicto(mensajeConflicto);

            aplicar(solicitud);
            _context.Bitacora.Add(RegistroBitacora.Crear(EntidadBitacora.Solicitud, solicitud.Folio, accion, usuarioId, Ahora(), detalle));
            try
            {
                await _context.SaveChangesAsync();
                return ResultadoServicio.Ok();
            }
            catch (DbUpdateConcurrencyException)
            {
                return ResultadoServicio.Conflicto(mensajeConflicto);
            }
        }
    }
}
