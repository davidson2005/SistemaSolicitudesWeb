using Microsoft.EntityFrameworkCore;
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
    }

    public interface ISolicitudService
    {
        Task<ResultadoServicio<PaginaDto<SolicitudRecienteDto>>> ListarAsync(FiltroSolicitudes filtro);
        Task<ResultadoServicio<SolicitudDetalleDto>> ObtenerDetalleAsync(string folio);
        Task<SolicitudesResumenDto> ObtenerResumenAsync();
        Task<ResultadoServicio> AceptarAsync(string folio);
        Task<ResultadoServicio> RechazarAsync(string folio, string? motivo);
        Task<ResultadoServicio<SolicitudCreadaDto>> CrearAsync(CrearSolicitudDto datos, string correoSolicitante);
    }

    public class SolicitudService : ISolicitudService
    {
        private const int TamanoMaximoPagina = 50;
        private const int IntentosFolio = 3;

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

        // Las solicitudes que el usuario puede ver. Los roles de oficina, técnico, subdirección y finanzas
        // no ven ninguna todavía: se amplía cuando existan sus pasos del flujo (aprobación, diagnóstico, presupuesto)
        private async Task<IQueryable<Solicitud>> VisiblesAsync()
        {
            var consulta = _context.Solicitudes.AsQueryable();
            switch (_usuario.Rol)
            {
                case Rol.SuperAdmin:
                case Rol.JefeEjecutor:
                    return consulta;

                case Rol.Solicitante when _usuario.Id is { } solicitanteId:
                    return consulta.Where(s => s.UsuarioId_Solicitante == solicitanteId);

                // Las de las áreas que dirige y sus subáreas, más las que él mismo creó (puede crear en su propia área aunque no la dirija)
                case Rol.JefeAreaSolicitante when _usuario.Id is { } jefeId:
                    var areas = await AmbitoDeAreas.AreasQueDirigeAsync(_context, jefeId);
                    return consulta.Where(s => areas.Contains(s.AreaID_Solicitante) || s.UsuarioId_Solicitante == jefeId);

                default:
                    return consulta.Where(_ => false);
            }
        }

        public async Task<ResultadoServicio<PaginaDto<SolicitudRecienteDto>>> ListarAsync(FiltroSolicitudes filtro)
        {
            var pagina = Math.Max(1, filtro.Pagina);
            var tamanoPagina = filtro.TamanoPagina is < 1 or > TamanoMaximoPagina ? 10 : filtro.TamanoPagina;

            var consulta = await VisiblesAsync();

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
                            TrabajoRealizado = o.TrabajoRealizado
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

        // Una solicitud aceptada queda lista para generar su orden de trabajo
        public Task<ResultadoServicio> AceptarAsync(string folio)
        {
            return ResponderAsync(folio, s => s.Aceptar(Ahora()), "aceptar");
        }

        // Una solicitud rechazada guarda el motivo
        public Task<ResultadoServicio> RechazarAsync(string folio, string? motivo)
        {
            motivo = motivo?.Trim();
            if (string.IsNullOrEmpty(motivo))
                return Task.FromResult(ResultadoServicio.Invalido("El motivo del rechazo es obligatorio."));

            return ResponderAsync(folio, s => s.Rechazar(motivo, Ahora()), "rechazar");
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

            if (!await _context.Areas.AnyAsync(a => a.Id == datos.AreaId))
                return ResultadoServicio<SolicitudCreadaDto>.Invalido("El área seleccionada no existe.");

            // Se usa el Id del token; el correo solo cuando el token no lo trae (tokens anteriores), porque si alguien
            // cambia su correo, el correo viejo podría caer en otro usuario
            var solicitanteId = await (_usuario.Id is { } idToken
                    ? _context.Usuarios.Where(u => u.Id == idToken && u.activo)
                    : _context.Usuarios.Where(u => u.Correo == correoSolicitante && u.activo))
                .Select(u => (int?)u.Id)
                .FirstOrDefaultAsync();
            if (solicitanteId is null)
                return ResultadoServicio<SolicitudCreadaDto>.NoAutorizado("Tu usuario no existe o está inactivo. Vuelve a iniciar sesión.");

            // Solo SUPER_ADMIN puede crear para cualquier área; los demás, para la suya, las que dirigen y sus subáreas
            if (_usuario.Rol != Rol.SuperAdmin
                && !(await AmbitoDeAreas.AreasDondeTrabajaAsync(_context, solicitanteId.Value)).Contains(datos.AreaId))
                return ResultadoServicio<SolicitudCreadaDto>.Conflicto(
                    "Solo puedes crear solicitudes para tu área o sus subáreas. Si no tienes área asignada, pídesela al administrador.");

            // Si dos solicitudes se registran al mismo tiempo pueden calcular el mismo folio:
            // la segunda choca con la llave primaria y se reintenta con el siguiente
            for (var intento = 1; ; intento++)
            {
                var folio = await SiguienteFolioAsync();
                if (folio is null)
                    return ResultadoServicio<SolicitudCreadaDto>.Conflicto(
                        $"Se alcanzó el máximo de {Solicitud.MaximoFoliosPorAnio} folios del año.");

                var solicitud = Solicitud.Crear(folio, descripcion, datos.AreaId, solicitanteId.Value, ejecucion, Ahora());
                _context.Solicitudes.Add(solicitud);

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

        // La entidad valida que siga Pendiente. Estado es token de concurrencia: si dos administradores
        // responden a la vez, el UPDATE del segundo no encuentra la fila en Pendiente y recibe 409
        private async Task<ResultadoServicio> ResponderAsync(string folio, Action<Solicitud> responder, string accion)
        {
            // También aquí solo las que le toca ver, para no depender de que el atributo del controlador no se amplíe
            var solicitud = await (await VisiblesAsync()).FirstOrDefaultAsync(s => s.Folio == folio);
            if (solicitud is null)
                return ResultadoServicio.NoEncontrado($"No existe la solicitud {folio}.");

            var conflicto = ResultadoServicio.Conflicto($"Solo se pueden {accion} solicitudes pendientes.");
            if (!solicitud.EstaPendiente)
                return conflicto;

            responder(solicitud);
            try
            {
                await _context.SaveChangesAsync();
                return ResultadoServicio.Ok();
            }
            catch (DbUpdateConcurrencyException)
            {
                return conflicto;
            }
        }
    }
}
