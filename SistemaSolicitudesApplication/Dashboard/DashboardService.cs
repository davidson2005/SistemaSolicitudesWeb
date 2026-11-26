using Microsoft.EntityFrameworkCore;
using SistemaSolicitudesCore.Entidades.Ordenes;
using SistemaSolicitudesCore.Entidades.Solicitudes;
using SistemaSolicitudesCore.Entidades.Usuarios;
using SistemaSolicitudesApplication.Common.Interfaces;

namespace SistemaSolicitudesApplication.Dashboard
{
    public interface IDashboardService
    {
        // Tarjetas, eficiencia del mes y alertas del panel de control
        Task<DashboardResumenDto> ObtenerResumenAsync();
    }

    public class DashboardService : IDashboardService
    {
        // Porcentaje de órdenes terminadas que se espera alcanzar cada mes
        private const int ObjetivoEficiencia = 85;

        private readonly IAplicacionDbContext _context;
        private readonly TimeProvider _reloj;

        public DashboardService(IAplicacionDbContext context, TimeProvider reloj)
        {
            _context = context;
            _reloj = reloj;
        }

        public async Task<DashboardResumenDto> ObtenerResumenAsync()
        {
            var hoy = _reloj.GetLocalNow().Date;
            var inicioMes = new DateTime(hoy.Year, hoy.Month, 1);

            // Solicitudes
            var solicitudesPendientes = await _context.Solicitudes
                .CountAsync(s => s.Estado == EstadoSolicitud.Pendiente);
            var solicitudesHoy = await _context.Solicitudes
                .CountAsync(s => s.Fecha_Elaboracion >= hoy);

            // Órdenes activas = por asignar, asignadas, en diagnóstico, en proceso o en pausa.
            // Pendientes (todavía no avanzan) = por asignar, asignadas o en pausa; en proceso = en diagnóstico o en proceso
            var ordenesActivas = await _context.OrdenesDeTrabajo
                .CountAsync(o => o.Estado == EstadoOrden.PorAsignar
                              || o.Estado == EstadoOrden.Asignada
                              || o.Estado == EstadoOrden.EnDiagnostico
                              || o.Estado == EstadoOrden.EnProceso
                              || o.Estado == EstadoOrden.EnPausa);

            var ordenesPendientes = await _context.OrdenesDeTrabajo
                .CountAsync(o => o.Estado == EstadoOrden.PorAsignar || o.Estado == EstadoOrden.Asignada || o.Estado == EstadoOrden.EnPausa);
            var ordenesEnProceso = await _context.OrdenesDeTrabajo
                .CountAsync(o => o.Estado == EstadoOrden.EnDiagnostico || o.Estado == EstadoOrden.EnProceso);

            // Finalizada de verdad = cerrada con la conformidad; lo que el técnico terminó y nadie ha firmado se cuenta aparte
            var ordenesFinalizadas = await _context.OrdenesDeTrabajo
                .CountAsync(o => o.Estado == EstadoOrden.Cerrada);
            var ordenesPorConformidad = await _context.OrdenesDeTrabajo
                .CountAsync(o => o.Estado == EstadoOrden.FinalizadaTecnico);

            // Herramientas disponibles = piezas totales - piezas prestadas
            var piezasTotales = await _context.Herramientas.SumAsync(h => h.Cantidad);
            var piezasPrestadas = await _context.OrdenHerramientas
                .Where(OrdenHerramienta.SigueSinDevolver)
                .SumAsync(oh => oh.Cantidad_Utilizada);

            // Técnicos con al menos una orden activa
            var totalTecnicos = await _context.Usuarios
                .CountAsync(u => u.activo && u.Rol != null && u.Rol.RolNombre == Rol.Tecnico);
            var tecnicosAsignados = await _context.OrdenesDeTrabajo
                .Where(o => o.TecnicoIdAsignado != null
                         && (o.Estado == EstadoOrden.Asignada
                          || o.Estado == EstadoOrden.EnDiagnostico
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
                .CountAsync(o => o.Estado == EstadoOrden.Cerrada);

            return new DashboardResumenDto
            {
                SolicitudesPendientes = solicitudesPendientes,
                SolicitudesHoy = solicitudesHoy,
                OrdenesActivas = ordenesActivas,
                OrdenesPendientes = ordenesPendientes,
                OrdenesEnProceso = ordenesEnProceso,
                HerramientasDisponibles = Math.Max(0, piezasTotales - piezasPrestadas),
                TecnicosAsignados = tecnicosAsignados,
                TotalTecnicos = totalTecnicos,
                MantenimientosFinalizados = ordenesFinalizadas,
                OrdenesPorConformidad = ordenesPorConformidad,
                EficienciaMes = totalMes == 0 ? 0 : (int)Math.Round(terminadasMes * 100.0 / totalMes),
                ObjetivoEficiencia = ObjetivoEficiencia,
                Alertas = await ObtenerAlertas(hoy)
            };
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
                    ? new AlertaDto { Severidad = SeveridadAlerta.Alta, Mensaje = $"Material agotado: {m.Nombre}." }
                    : new AlertaDto { Severidad = SeveridadAlerta.Media, Mensaje = $"Material por agotarse: {m.Nombre} (quedan {m.CantidadDisponible} {m.UnidadMedida})." });
            }

            // Órdenes detenidas
            var ordenesEnPausa = await _context.OrdenesDeTrabajo.CountAsync(o => o.Estado == EstadoOrden.EnPausa);
            if (ordenesEnPausa > 0)
                alertas.Add(new AlertaDto { Severidad = SeveridadAlerta.Media, Mensaje = $"{ordenesEnPausa} orden(es) de trabajo en pausa." });

            // Solicitudes sin atender con más de 3 días: pendientes del departamento ejecutor o por aprobar del jefe de área
            // (una por aprobar atorada suele ser un área sin jefe o con el jefe inactivo; solo SUPER_ADMIN puede resolverla)
            var limite = hoy.AddDays(-3);
            var solicitudesAtrasadas = await _context.Solicitudes
                .CountAsync(s => (s.Estado == EstadoSolicitud.Pendiente || s.Estado == EstadoSolicitud.PorAprobar) && s.Fecha_Elaboracion < limite);
            if (solicitudesAtrasadas > 0)
                alertas.Add(new AlertaDto { Severidad = SeveridadAlerta.Alta, Mensaje = $"{solicitudesAtrasadas} solicitud(es) pendiente(s) o por aprobar con más de 3 días sin atender." });

            // Herramientas prestadas con más de 7 días sin devolver
            var limitePrestamo = hoy.AddDays(-7);
            var prestamosAtrasados = await _context.OrdenHerramientas
                .Where(OrdenHerramienta.SigueSinDevolver)
                .CountAsync(oh => oh.FechaPrestamo < limitePrestamo);
            if (prestamosAtrasados > 0)
                alertas.Add(new AlertaDto { Severidad = SeveridadAlerta.Media, Mensaje = $"{prestamosAtrasados} préstamo(s) de herramienta con más de 7 días sin devolver." });

            return alertas;
        }
    }
}
