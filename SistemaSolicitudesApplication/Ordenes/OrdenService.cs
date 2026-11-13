using Microsoft.EntityFrameworkCore;
using SistemaSolicitudesApplication.Common;
using SistemaSolicitudesApplication.Common.Interfaces;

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
    }

    public class OrdenService : IOrdenService
    {
        private const int TamanoMaximoPagina = 50;

        private readonly IAplicacionDbContext _context;

        public OrdenService(IAplicacionDbContext context)
        {
            _context = context;
        }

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
    }
}
