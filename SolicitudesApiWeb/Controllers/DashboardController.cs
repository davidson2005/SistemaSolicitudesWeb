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
    public class DashboardController : ControllerBase
    {
        // Porcentaje de órdenes terminadas que se espera alcanzar cada mes
        private const int ObjetivoEficiencia = 85;

        private readonly AplicacionDbContext _context;

        public DashboardController(AplicacionDbContext context)
        {
            _context = context;
        }

        // GET api/Dashboard/Resumen
        [HttpGet("Resumen")]
        public async Task<ActionResult<DashboardResumenDto>> Resumen()
        {
            var hoy = DateTime.Today;
            var inicioMes = new DateTime(hoy.Year, hoy.Month, 1);

            // Solicitudes
            var solicitudesPendientes = await _context.Solicitudes
                .CountAsync(s => s.Estado == EstadoSolicitud.Pendiente);
            var solicitudesHoy = await _context.Solicitudes
                .CountAsync(s => s.Fecha_Elaboracion >= hoy);

            // Órdenes activas = asignadas, en proceso o en pausa
            var ordenesActivas = await _context.OrdenesDeTrabajo
                .CountAsync(o => o.Estado == EstadoOrden.Asignada
                              || o.Estado == EstadoOrden.EnProceso
                              || o.Estado == EstadoOrden.EnPausa);

            var ordenesFinalizadas = await _context.OrdenesDeTrabajo
                .CountAsync(o => o.Estado == EstadoOrden.FinalizadaTecnico
                              || o.Estado == EstadoOrden.Cerrada);

            // Herramientas disponibles = piezas totales - piezas prestadas
            var piezasTotales = await _context.Herramientas.SumAsync(h => h.Cantidad);
            var piezasPrestadas = await _context.OrdenHerramientas
                .Where(oh => oh.Estado == EstadoPrestamo.Prestada)
                .SumAsync(oh => oh.Cantidad_Utilizada);

            // Técnicos con al menos una orden activa
            var totalTecnicos = await _context.Usuarios
                .CountAsync(u => u.activo && u.Rol != null && u.Rol.RolNombre == "Tecnico");
            var tecnicosAsignados = await _context.OrdenesDeTrabajo
                .Where(o => o.TecnicoIdAsignado != null
                         && (o.Estado == EstadoOrden.Asignada
                          || o.Estado == EstadoOrden.EnProceso
                          || o.Estado == EstadoOrden.EnPausa))
                .Select(o => o.TecnicoIdAsignado)
                .Distinct()
                .CountAsync();

            // Eficiencia del mes: órdenes terminadas / órdenes del mes (sin canceladas)
            var ordenesMes = _context.OrdenesDeTrabajo
                .Where(o => o.FechaRealizacion >= inicioMes && o.Estado != EstadoOrden.Cancelada);
            var totalMes = await ordenesMes.CountAsync();
            var terminadasMes = await ordenesMes
                .CountAsync(o => o.Estado == EstadoOrden.FinalizadaTecnico || o.Estado == EstadoOrden.Cerrada);

            return Ok(new DashboardResumenDto
            {
                SolicitudesPendientes = solicitudesPendientes,
                SolicitudesHoy = solicitudesHoy,
                OrdenesActivas = ordenesActivas,
                HerramientasDisponibles = Math.Max(0, piezasTotales - piezasPrestadas),
                TecnicosAsignados = tecnicosAsignados,
                TotalTecnicos = totalTecnicos,
                MantenimientosFinalizados = ordenesFinalizadas,
                EficienciaMes = totalMes == 0 ? 0 : (int)Math.Round(terminadasMes * 100.0 / totalMes),
                ObjetivoEficiencia = ObjetivoEficiencia,
                Alertas = await ObtenerAlertas(hoy)
            });
        }

        // GET api/Dashboard/SolicitudesRecientes?pagina=1&tamanoPagina=5
        [HttpGet("SolicitudesRecientes")]
        public async Task<ActionResult<PaginaDto<SolicitudRecienteDto>>> SolicitudesRecientes(int pagina = 1, int tamanoPagina = 5)
        {
            if (pagina < 1) pagina = 1;
            if (tamanoPagina < 1 || tamanoPagina > 50) tamanoPagina = 5;

            var total = await _context.Solicitudes.CountAsync();

            var filas = await _context.Solicitudes
                .OrderByDescending(s => s.Fecha_Elaboracion)
                .Skip((pagina - 1) * tamanoPagina)
                .Take(tamanoPagina)
                .Select(s => new
                {
                    s.Folio,
                    // La solicitud ya no tiene tipo de servicio: se toma el de su orden de trabajo más reciente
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

        private async Task<List<AlertaDto>> ObtenerAlertas(DateTime hoy)
        {
            var alertas = new List<AlertaDto>();

            // Materiales agotados o por agotarse
            var materialesBajos = await _context.Materiales
                .Where(m => m.CantidadDisponible <= m.CantidadMinima)
                .OrderBy(m => m.CantidadDisponible)
                .Select(m => new { m.Nombre, m.CantidadDisponible, m.UnidadMedida })
                .Take(5)
                .ToListAsync();

            foreach (var m in materialesBajos)
            {
                alertas.Add(m.CantidadDisponible <= 0
                    ? new AlertaDto { Tipo = "danger", Mensaje = $"Material agotado: {m.Nombre}." }
                    : new AlertaDto { Tipo = "warning", Mensaje = $"Material por agotarse: {m.Nombre} (quedan {m.CantidadDisponible} {m.UnidadMedida})." });
            }

            // Órdenes detenidas
            var ordenesEnPausa = await _context.OrdenesDeTrabajo.CountAsync(o => o.Estado == EstadoOrden.EnPausa);
            if (ordenesEnPausa > 0)
                alertas.Add(new AlertaDto { Tipo = "warning", Mensaje = $"{ordenesEnPausa} orden(es) de trabajo en pausa." });

            // Solicitudes pendientes con más de 3 días
            var limite = hoy.AddDays(-3);
            var solicitudesAtrasadas = await _context.Solicitudes
                .CountAsync(s => s.Estado == EstadoSolicitud.Pendiente && s.Fecha_Elaboracion < limite);
            if (solicitudesAtrasadas > 0)
                alertas.Add(new AlertaDto { Tipo = "danger", Mensaje = $"{solicitudesAtrasadas} solicitud(es) pendiente(s) con más de 3 días sin atender." });

            // Herramientas prestadas con más de 7 días sin devolver
            var limitePrestamo = hoy.AddDays(-7);
            var prestamosAtrasados = await _context.OrdenHerramientas
                .CountAsync(oh => oh.Estado == EstadoPrestamo.Prestada && oh.FechaPrestamo < limitePrestamo);
            if (prestamosAtrasados > 0)
                alertas.Add(new AlertaDto { Tipo = "warning", Mensaje = $"{prestamosAtrasados} préstamo(s) de herramienta con más de 7 días sin devolver." });

            return alertas;
        }
    }
}
