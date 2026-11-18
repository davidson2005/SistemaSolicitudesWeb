using Microsoft.EntityFrameworkCore;
using SistemaSolicitudesApplication.Common;
using SistemaSolicitudesApplication.Common.Interfaces;
using SistemaSolicitudesCore.Entidades.Ordenes;
using SistemaSolicitudesCore.Entidades.Solicitudes;
using SistemaSolicitudesCore.Entidades.Usuarios;

namespace SistemaSolicitudesApplication.Ordenes
{
    public class FiltroOrdenes
    {
        public int Pagina { get; set; } = 1;
        public int TamanoPagina { get; set; } = 10;
        public string? Orden { get; set; }       // "recientes" (por defecto) o "antiguas"
        public DateTime? Fecha { get; set; }     // solo las órdenes de ese día; vacío = todas
    }

    public interface IOrdenService
    {
        Task<ResultadoServicio<PaginaDto<OrdenListaDto>>> ListarAsync(FiltroOrdenes filtro);
        Task<ResultadoServicio<List<OrdenMaterialDto>>> ObtenerMaterialesAsync(int numControl);
        Task<List<SolicitudParaOrdenDto>> ListarSolicitudesSinOrdenAsync();
        Task<ResultadoServicio<OrdenCreadaDto>> CrearAsync(CrearOrdenDto datos);
    }

    public class OrdenService : IOrdenService
    {
        private const int TamanoMaximoPagina = 50;

        private readonly IAplicacionDbContext _context;
        private readonly TimeProvider _reloj;

        public OrdenService(IAplicacionDbContext context, TimeProvider reloj)
        {
            _context = context;
            _reloj = reloj;
        }

        // Hora local del servidor; en las pruebas se usa un reloj fijo
        private DateTime Ahora() => _reloj.GetLocalNow().DateTime;

        // Solo aceptadas y sin orden de trabajo, de la más antigua a la más reciente
        private IQueryable<Solicitud> SolicitudesSinOrden() =>
            _context.Solicitudes.Where(s => s.Estado == EstadoSolicitud.Aceptada && !s.OrdenesDeTrabajo.Any());

        public async Task<ResultadoServicio<PaginaDto<OrdenListaDto>>> ListarAsync(FiltroOrdenes filtro)
        {
            var pagina = Math.Max(1, filtro.Pagina);
            var tamanoPagina = filtro.TamanoPagina is < 1 or > TamanoMaximoPagina ? 10 : filtro.TamanoPagina;

            var consulta = _context.OrdenesDeTrabajo.AsQueryable();

            if (filtro.Fecha is { } fecha)
            {
                var inicio = fecha.Date;
                var fin = inicio.AddDays(1);
                consulta = consulta.Where(o => o.FechaRealizacion >= inicio && o.FechaRealizacion < fin);
            }

            // Num_control desempata las órdenes del mismo día para que las páginas no se repitan
            consulta = filtro.Orden == "antiguas"
                ? consulta.OrderBy(o => o.FechaRealizacion).ThenBy(o => o.Num_control)
                : consulta.OrderByDescending(o => o.FechaRealizacion).ThenByDescending(o => o.Num_control);

            var total = await consulta.CountAsync();

            var filas = await consulta
                .Skip((pagina - 1) * tamanoPagina)
                .Take(tamanoPagina)
                .Select(o => new
                {
                    o.Num_control,
                    o.TipoGestion,
                    TipoServicio = o.TipoServicio.Nombre,
                    Tecnico = o.TecnicoAsignado == null ? null : o.TecnicoAsignado.Nombre + " " + o.TecnicoAsignado.Apellido,
                    o.ProveedorExterno,
                    o.FechaRealizacion,
                    o.TrabajoRealizado,
                    o.Programa,
                    o.Estado,
                    o.Prioridad,
                    o.FechaVerificacion,
                    CantidadMateriales = o.OrdenMateriales.Count
                })
                .ToListAsync();

            return ResultadoServicio<PaginaDto<OrdenListaDto>>.Ok(new PaginaDto<OrdenListaDto>
            {
                Pagina = pagina,
                TamanoPagina = tamanoPagina,
                Total = total,
                Datos = filas.Select(f => new OrdenListaDto
                {
                    NumControl = f.Num_control,
                    TipoGestion = f.TipoGestion.ToString(),
                    TipoServicio = f.TipoServicio,
                    Tecnico = f.Tecnico,
                    ProveedorExterno = f.ProveedorExterno,
                    FechaRealizacion = f.FechaRealizacion,
                    TrabajoRealizado = f.TrabajoRealizado,
                    Programa = f.Programa?.ToString(),
                    Estado = f.Estado.ToString(),
                    Prioridad = f.Prioridad.ToString(),
                    FechaVerificacion = f.FechaVerificacion,
                    CantidadMateriales = f.CantidadMateriales
                }).ToList()
            });
        }

        public async Task<ResultadoServicio<List<OrdenMaterialDto>>> ObtenerMaterialesAsync(int numControl)
        {
            if (!await _context.OrdenesDeTrabajo.AnyAsync(o => o.Num_control == numControl))
                return ResultadoServicio<List<OrdenMaterialDto>>.NoEncontrado($"No existe la orden {numControl}.");

            var materiales = await _context.OrdenMateriales
                .Where(m => m.Num_Control == numControl)
                .OrderBy(m => m.Material.Nombre)
                .Select(m => new OrdenMaterialDto
                {
                    Nombre = m.Material.Nombre,
                    Cantidad = m.Cantidad_Utilizada,
                    UnidadMedida = m.Material.UnidadMedida
                })
                .ToListAsync();

            return ResultadoServicio<List<OrdenMaterialDto>>.Ok(materiales);
        }

        public Task<List<SolicitudParaOrdenDto>> ListarSolicitudesSinOrdenAsync()
        {
            return SolicitudesSinOrden()
                .OrderBy(s => s.Fecha_Elaboracion)
                .Select(s => new SolicitudParaOrdenDto
                {
                    Folio = s.Folio,
                    Descripcion = s.Descripcion_Servicio,
                    Area = s.Area.Nombre,
                    Ejecucion = s.Ejecucion != null ? s.Ejecucion.ToString() : null
                })
                .ToListAsync();
        }

        // Genera la orden de trabajo de una solicitud aceptada. Nace Asignada, con la fecha de hoy
        // y el área de la solicitud. Interna = técnico activo; externa = nombre del proveedor
        public async Task<ResultadoServicio<OrdenCreadaDto>> CrearAsync(CrearOrdenDto datos)
        {
            static ResultadoServicio<OrdenCreadaDto> Invalido(string mensaje) => ResultadoServicio<OrdenCreadaDto>.Invalido(mensaje);

            var trabajo = datos.TrabajoARealizar?.Trim();
            if (string.IsNullOrEmpty(trabajo))
                return Invalido("Describe el trabajo a realizar.");

            if (!Enum.TryParse<GestionMantenimiento>(datos.TipoGestion, true, out var gestion) || !Enum.IsDefined(gestion))
                return Invalido("Selecciona el tipo de mantenimiento.");

            // El programa solo aplica a las programadas
            ProgramaMantenimiento? programa = null;
            if (gestion == GestionMantenimiento.Programada)
            {
                if (!Enum.TryParse<ProgramaMantenimiento>(datos.Programa, true, out var elegido) || !Enum.IsDefined(elegido))
                    return Invalido("Selecciona el programa de mantenimiento.");
                programa = elegido;
            }

            var prioridad = PrioridadOrden.Normal;
            if (!string.IsNullOrWhiteSpace(datos.Prioridad)
                && (!Enum.TryParse(datos.Prioridad, true, out prioridad) || !Enum.IsDefined(prioridad)))
                return Invalido("La prioridad no es válida.");

            if (!Enum.TryParse<TipoEjecucion>(datos.Ejecucion, true, out var ejecucion) || !Enum.IsDefined(ejecucion))
                return Invalido("Selecciona si la orden es interna o externa.");

            int? tecnicoId = null;
            string? proveedor = null;
            if (ejecucion == TipoEjecucion.Interno)
            {
                var esTecnicoActivo = datos.TecnicoId is { } id && await _context.Usuarios
                    .AnyAsync(u => u.Id == id && u.activo && u.Rol!.RolNombre == Rol.Tecnico);
                if (!esTecnicoActivo)
                    return Invalido("Selecciona un técnico activo.");
                tecnicoId = datos.TecnicoId;
            }
            else
            {
                proveedor = datos.ProveedorExterno?.Trim();
                if (string.IsNullOrEmpty(proveedor))
                    return Invalido("Escribe el nombre del proveedor externo.");
            }

            if (!await _context.TiposDeServicio.AnyAsync(t => t.Id == datos.TipoServicioId && t.Activo))
                return Invalido("El tipo de servicio seleccionado no existe.");

            var solicitud = await _context.Solicitudes
                .Where(s => s.Folio == datos.FolioSolicitud)
                .Select(s => new { s.Estado, TieneOrden = s.OrdenesDeTrabajo.Any() })
                .FirstOrDefaultAsync();
            if (solicitud is null)
                return ResultadoServicio<OrdenCreadaDto>.NoEncontrado($"No existe la solicitud {datos.FolioSolicitud}.");
            if (solicitud.Estado != EstadoSolicitud.Aceptada)
                return ResultadoServicio<OrdenCreadaDto>.Conflicto("Solo se generan órdenes de solicitudes aceptadas.");
            if (solicitud.TieneOrden)
                return ResultadoServicio<OrdenCreadaDto>.Conflicto($"La solicitud {datos.FolioSolicitud} ya tiene orden de trabajo.");

            var orden = new OrdenDeTrabajo
            {
                Folio_Solicitud = datos.FolioSolicitud,
                TipoServicioId = datos.TipoServicioId,
                TecnicoIdAsignado = tecnicoId,
                FechaRealizacion = Ahora(),
                TrabajoARealizar = trabajo,
                Ejecucion = ejecucion,
                ProveedorExterno = proveedor,
                TipoGestion = gestion,
                Programa = programa,
                Prioridad = prioridad,
                Estado = EstadoOrden.Asignada
            };
            _context.OrdenesDeTrabajo.Add(orden);
            await _context.SaveChangesAsync();

            return ResultadoServicio<OrdenCreadaDto>.Ok(new OrdenCreadaDto { NumControl = orden.Num_control });
        }
    }
}
