using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SistemaSolicitudesCore.Entidades;
using SistemaSolicitudesInfrastructure.Data;
using SolicitudesApiWeb.DTOs;

namespace SolicitudesApiWeb.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [Authorize]
    public class SolicitudesController : ControllerBase
    {
        private readonly AplicacionDbContext _context;

        public SolicitudesController(AplicacionDbContext context)
        {
            _context = context;
        }

        // GET api/Solicitudes?pagina=1&tamanoPagina=10&estado=Pendiente&folio=SOL-01&orden=antiguas
        // estado: nombre de EstadoSolicitud (vacío = todas); orden: "recientes" (por defecto) o "antiguas"
        [HttpGet]
        public async Task<ActionResult<PaginaDto<SolicitudRecienteDto>>> Listar(
            int pagina = 1, int tamanoPagina = 10, string? estado = null, string? folio = null, string? orden = null)
        {
            if (pagina < 1) pagina = 1;
            if (tamanoPagina < 1 || tamanoPagina > 50) tamanoPagina = 10;

            var consulta = _context.Solicitudes.AsQueryable();

            if (!string.IsNullOrWhiteSpace(estado))
            {
                if (!Enum.TryParse<EstadoSolicitud>(estado, true, out var estadoFiltro))
                    return BadRequest(new { mensaje = $"Estado no válido: {estado}." });
                consulta = consulta.Where(s => s.Estado == estadoFiltro);
            }

            if (!string.IsNullOrWhiteSpace(folio))
            {
                var termino = folio.Trim();
                consulta = consulta.Where(s => s.Folio.Contains(termino));
            }

            consulta = orden == "antiguas"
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
                    s.Estado
                })
                .ToListAsync();

            return Ok(new PaginaDto<SolicitudRecienteDto>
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
                    Estado = f.Estado.ToString()
                }).ToList()
            });
        }
    }
}
