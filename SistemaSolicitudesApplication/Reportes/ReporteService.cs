using System.Globalization;
using Microsoft.EntityFrameworkCore;
using SistemaSolicitudesApplication.Common;
using SistemaSolicitudesApplication.Common.Interfaces;
using SistemaSolicitudesApplication.Ordenes;
using SistemaSolicitudesCore.Entidades.Ordenes;
using SistemaSolicitudesCore.Entidades.Usuarios;

namespace SistemaSolicitudesApplication.Reportes
{
    // Un reporte ya armado como tabla: lo mismo sirve para devolverlo como JSON y para dibujarlo en PDF
    public class ReporteDto
    {
        public string Titulo { get; set; } = string.Empty;
        public DateTime Desde { get; set; }
        public DateTime Hasta { get; set; }
        public List<string> Filtros { get; set; } = new();
        public List<string> Columnas { get; set; } = new();
        public List<List<string>> Filas { get; set; } = new();
        public List<string> Totales { get; set; } = new();
        public DateTime Generado { get; set; }
        public string GeneradoPor { get; set; } = string.Empty;
    }

    public class FiltroReporte
    {
        // Sin fechas: los últimos 30 días hasta hoy
        public DateTime? Desde { get; set; }
        public DateTime? Hasta { get; set; }
        public string? Estado { get; set; }
        public int? TecnicoId { get; set; }
        public int? AreaId { get; set; }
        // Dónde está la falla (de la solicitud). Una falla escrita en "Otro" no tiene lugar del catálogo: solo sale por su edificio
        public int? EdificioId { get; set; }
        public int? LugarId { get; set; }
    }

    public interface IReporteService
    {
        Task<ResultadoServicio<ReporteDto>> OrdenesAsync(FiltroReporte filtro);
        Task<ResultadoServicio<ReporteDto>> PrestamosAsync(FiltroReporte filtro);
        Task<ResultadoServicio<ReporteDto>> ConsumoDeMaterialesAsync(FiltroReporte filtro);
        Task<ResultadoServicio<ArchivoPdfDto>> PdfAsync(ResultadoServicio<ReporteDto> reporte);
    }

    // Reportes de órdenes, préstamos de herramientas y consumo de materiales por rango de fechas, con filtros por estado, técnico y área
    // (RF-019). El área es la de la solicitud de la orden. Las fechas son la de realización de la orden (órdenes y materiales) y la de
    // salida de la herramienta (préstamos). Un reporte tiene un tope de filas y de rango para no cargar la base ni la memoria
    public class ReporteService : IReporteService
    {
        public const int MaximoFilas = 2000;
        public const int MaximoDias = 366;
        private const int DiasPorOmision = 30;
        private const string FormatoFecha = "dd/MM/yyyy";

        private readonly IAplicacionDbContext _context;
        private readonly TimeProvider _reloj;
        private readonly IUsuarioActual _usuario;
        private readonly IGeneradorPdfReporte _generador;

        public ReporteService(IAplicacionDbContext context, TimeProvider reloj, IUsuarioActual usuario, IGeneradorPdfReporte generador)
        {
            _context = context;
            _reloj = reloj;
            _usuario = usuario;
            _generador = generador;
        }

        private DateTime Ahora() => _reloj.GetLocalNow().DateTime;

        // ---------- Órdenes ----------

        public async Task<ResultadoServicio<ReporteDto>> OrdenesAsync(FiltroReporte filtro)
        {
            var (error, generador) = await ComenzarAsync();
            if (error is not null) return ResultadoServicio<ReporteDto>.DesdeError(error);
            var (errorRango, desde, hasta) = Rango(filtro);
            if (errorRango is not null) return ResultadoServicio<ReporteDto>.DesdeError(errorRango);
            var (errorEstado, estado) = Estado<EstadoOrden>(filtro.Estado);
            if (errorEstado is not null) return ResultadoServicio<ReporteDto>.DesdeError(errorEstado);

            var consulta = OrdenesVisibles.Para(_context, _usuario).AsNoTracking()
                .Where(o => o.FechaRealizacion >= desde && o.FechaRealizacion < hasta.AddDays(1));
            if (estado is { } e) consulta = consulta.Where(o => o.Estado == e);
            if (filtro.TecnicoId is { } t) consulta = consulta.Where(o => o.TecnicoIdAsignado == t);
            if (filtro.AreaId is { } a) consulta = consulta.Where(o => o.Solicitud.AreaID_Solicitante == a);
            if (await UbicacionInvalidaAsync(filtro) is { } errorUbicacion) return ResultadoServicio<ReporteDto>.DesdeError(errorUbicacion);
            if (filtro.EdificioId is { } ed) consulta = consulta.Where(o => o.Solicitud.EdificioId == ed);
            if (filtro.LugarId is { } lu) consulta = consulta.Where(o => o.Solicitud.LugarId == lu);

            var total = await consulta.CountAsync();
            if (total > MaximoFilas) return ResultadoServicio<ReporteDto>.Invalido(MensajeDemasiadas(total));

            var filas = await consulta.OrderBy(o => o.FechaRealizacion).ThenBy(o => o.Num_control).Select(o => new
            {
                o.Num_control,
                o.Folio_Solicitud,
                Servicio = o.TipoServicio.Nombre,
                Area = o.Solicitud.Area.Nombre,
                Responsable = o.TecnicoAsignado != null ? o.TecnicoAsignado.Nombre + " " + o.TecnicoAsignado.Apellido : o.ProveedorExterno,
                o.FechaRealizacion,
                o.Estado,
                o.Prioridad,
                o.Autorizacion,
                o.MontoAutorizado
            }).ToListAsync();

            var reporte = Nuevo("Reporte de órdenes de trabajo", desde, hasta, generador, filtro, await Descripcion(filtro, estado?.ToString()));
            reporte.Columnas = ["Orden", "Folio", "Servicio", "Área", "Responsable", "Fecha", "Estado", "Prioridad", "Gasto", "Monto"];
            reporte.Filas = filas.Select(f => new List<string>
            {
                f.Num_control.ToString(), f.Folio_Solicitud, f.Servicio, f.Area, f.Responsable ?? "Sin asignar",
                f.FechaRealizacion.ToString(FormatoFecha), f.Estado.ToString(), f.Prioridad.ToString(), f.Autorizacion.ToString(),
                f.MontoAutorizado is { } m ? Dinero(m) : "—"
            }).ToList();
            reporte.Totales.Add($"Órdenes: {filas.Count}");
            foreach (var grupo in filas.GroupBy(f => f.Estado).OrderBy(g => g.Key))
                reporte.Totales.Add($"{grupo.Key}: {grupo.Count()}");
            reporte.Totales.Add($"Monto autorizado: {Dinero(filas.Sum(f => f.MontoAutorizado ?? 0))}");
            return ResultadoServicio<ReporteDto>.Ok(reporte);
        }

        // ---------- Préstamos ----------

        public async Task<ResultadoServicio<ReporteDto>> PrestamosAsync(FiltroReporte filtro)
        {
            var (error, generador) = await ComenzarAsync();
            if (error is not null) return ResultadoServicio<ReporteDto>.DesdeError(error);
            var (errorRango, desde, hasta) = Rango(filtro);
            if (errorRango is not null) return ResultadoServicio<ReporteDto>.DesdeError(errorRango);
            var (errorEstado, estado) = Estado<EstadoPrestamo>(filtro.Estado);
            if (errorEstado is not null) return ResultadoServicio<ReporteDto>.DesdeError(errorEstado);

            // Los préstamos no cuelgan de OrdenesVisibles: hoy solo los generan el administrador y el Encargado, que ven todo. Si se abre el
            // reporte a un rol que ve menos, filtrar aquí por las órdenes visibles como en los otros dos
            var consulta = _context.OrdenHerramientas.AsNoTracking()
                .Where(oh => oh.FechaPrestamo >= desde && oh.FechaPrestamo < hasta.AddDays(1));
            if (estado is { } e) consulta = consulta.Where(oh => oh.Estado == e);
            if (filtro.TecnicoId is { } t) consulta = consulta.Where(oh => oh.TecnicoId == t);
            if (filtro.AreaId is { } a) consulta = consulta.Where(oh => oh.OrdenDeTrabajo.Solicitud.AreaID_Solicitante == a);
            if (await UbicacionInvalidaAsync(filtro) is { } errorUbicacion) return ResultadoServicio<ReporteDto>.DesdeError(errorUbicacion);
            if (filtro.EdificioId is { } ed) consulta = consulta.Where(oh => oh.OrdenDeTrabajo.Solicitud.EdificioId == ed);
            if (filtro.LugarId is { } lu) consulta = consulta.Where(oh => oh.OrdenDeTrabajo.Solicitud.LugarId == lu);

            var total = await consulta.CountAsync();
            if (total > MaximoFilas) return ResultadoServicio<ReporteDto>.Invalido(MensajeDemasiadas(total));

            var filas = await consulta.OrderBy(oh => oh.FechaPrestamo).ThenBy(oh => oh.Id).Select(oh => new
            {
                oh.Num_Control,
                Herramienta = oh.Herramienta.Nombre_Herramientas,
                Tecnico = oh.Tecnico.Nombre + " " + oh.Tecnico.Apellido,
                Area = oh.OrdenDeTrabajo.Solicitud.Area.Nombre,
                oh.Cantidad_Utilizada,
                oh.FechaPrestamo,
                oh.FechaDevolucion,
                oh.Estado,
                oh.MontoCobrado
            }).ToListAsync();

            var reporte = Nuevo("Reporte de préstamos de herramientas", desde, hasta, generador, filtro, await Descripcion(filtro, estado?.ToString()));
            reporte.Columnas = ["Orden", "Herramienta", "Técnico", "Área", "Piezas", "Prestada", "Devuelta", "Estado", "Cobrado"];
            reporte.Filas = filas.Select(f => new List<string>
            {
                f.Num_Control.ToString(), f.Herramienta, f.Tecnico, f.Area, f.Cantidad_Utilizada.ToString(),
                f.FechaPrestamo.ToString(FormatoFecha), f.FechaDevolucion?.ToString(FormatoFecha) ?? "—", f.Estado.ToString(),
                f.MontoCobrado is { } m ? Dinero(m) : "—"
            }).ToList();
            reporte.Totales.Add($"Préstamos: {filas.Count}");
            foreach (var grupo in filas.GroupBy(f => f.Estado).OrderBy(g => g.Key))
                reporte.Totales.Add($"{grupo.Key}: {grupo.Count()} ({grupo.Sum(f => f.Cantidad_Utilizada)} pieza(s))");
            reporte.Totales.Add($"Cobrado por pérdidas: {Dinero(filas.Sum(f => f.MontoCobrado ?? 0))}");
            return ResultadoServicio<ReporteDto>.Ok(reporte);
        }

        // ---------- Consumo de materiales ----------

        public async Task<ResultadoServicio<ReporteDto>> ConsumoDeMaterialesAsync(FiltroReporte filtro)
        {
            var (error, generador) = await ComenzarAsync();
            if (error is not null) return ResultadoServicio<ReporteDto>.DesdeError(error);
            var (errorRango, desde, hasta) = Rango(filtro);
            if (errorRango is not null) return ResultadoServicio<ReporteDto>.DesdeError(errorRango);
            var (errorEstado, estado) = Estado<EstadoOrden>(filtro.Estado);
            if (errorEstado is not null) return ResultadoServicio<ReporteDto>.DesdeError(errorEstado);

            var visibles = OrdenesVisibles.Para(_context, _usuario).AsNoTracking()
                .Where(o => o.FechaRealizacion >= desde && o.FechaRealizacion < hasta.AddDays(1));
            if (estado is { } e) visibles = visibles.Where(o => o.Estado == e);
            if (filtro.TecnicoId is { } t) visibles = visibles.Where(o => o.TecnicoIdAsignado == t);
            if (filtro.AreaId is { } a) visibles = visibles.Where(o => o.Solicitud.AreaID_Solicitante == a);
            if (await UbicacionInvalidaAsync(filtro) is { } errorUbicacion) return ResultadoServicio<ReporteDto>.DesdeError(errorUbicacion);
            if (filtro.EdificioId is { } ed) visibles = visibles.Where(o => o.Solicitud.EdificioId == ed);
            if (filtro.LugarId is { } lu) visibles = visibles.Where(o => o.Solicitud.LugarId == lu);

            // Las líneas de consumo de las órdenes que pasaron los filtros (se parte de las líneas, no de las órdenes: una orden tiene varias)
            var numeros = visibles.Select(o => o.Num_control);
            var consulta = _context.OrdenMateriales.AsNoTracking().Where(m => numeros.Contains(m.Num_Control));
            var total = await consulta.CountAsync();
            if (total > MaximoFilas) return ResultadoServicio<ReporteDto>.Invalido(MensajeDemasiadas(total));

            var filas = await consulta.OrderBy(m => m.OrdenDeTrabajo.FechaRealizacion).ThenBy(m => m.Num_Control).ThenBy(m => m.MaterialId).Select(m => new
            {
                m.Num_Control,
                Area = m.OrdenDeTrabajo.Solicitud.Area.Nombre,
                Responsable = m.OrdenDeTrabajo.TecnicoAsignado != null ? m.OrdenDeTrabajo.TecnicoAsignado.Nombre + " " + m.OrdenDeTrabajo.TecnicoAsignado.Apellido : m.OrdenDeTrabajo.ProveedorExterno,
                m.OrdenDeTrabajo.FechaRealizacion,
                m.OrdenDeTrabajo.Estado,
                m.MaterialId,
                m.Material.Codigo,
                Material = m.Material.Nombre,
                m.Material.UnidadMedida,
                m.Cantidad_Utilizada
            }).ToListAsync();

            var reporte = Nuevo("Reporte de consumo de materiales", desde, hasta, generador, filtro, await Descripcion(filtro, estado?.ToString()));
            reporte.Columnas = ["Orden", "Fecha", "Área", "Responsable", "Estado", "Código", "Material", "Cantidad", "Unidad"];
            reporte.Filas = filas.Select(f => new List<string>
            {
                f.Num_Control.ToString(), f.FechaRealizacion.ToString(FormatoFecha), f.Area, f.Responsable ?? "Sin asignar", f.Estado.ToString(),
                f.Codigo, f.Material, f.Cantidad_Utilizada.ToString(), f.UnidadMedida
            }).ToList();
            reporte.Totales.Add($"Líneas de consumo: {filas.Count}");
            foreach (var grupo in filas.GroupBy(f => new { f.MaterialId, f.Codigo, f.Material, f.UnidadMedida }).OrderBy(g => g.Key.Material))
                reporte.Totales.Add($"{grupo.Key.Material} ({grupo.Key.Codigo}): {grupo.Sum(f => f.Cantidad_Utilizada)} {grupo.Key.UnidadMedida}");
            return ResultadoServicio<ReporteDto>.Ok(reporte);
        }

        // ---------- PDF ----------

        public Task<ResultadoServicio<ArchivoPdfDto>> PdfAsync(ResultadoServicio<ReporteDto> reporte)
        {
            if (!reporte.Exito)
                return Task.FromResult(ResultadoServicio<ArchivoPdfDto>.DesdeError(reporte));

            var r = reporte.Valor!;
            var nombre = $"reporte-{Normalizar(r.Titulo)}-{r.Desde:yyyyMMdd}-{r.Hasta:yyyyMMdd}.pdf";
            return Task.FromResult(ResultadoServicio<ArchivoPdfDto>.Ok(new ArchivoPdfDto { NombreArchivo = nombre, Contenido = _generador.Generar(r) }));
        }

        // ---------- Auxiliares ----------

        // Solo el administrador y el Encargado, con la cuenta vigente en la base. Devuelve el nombre de quien genera el reporte
        private async Task<(ResultadoServicio? Error, string Nombre)> ComenzarAsync()
        {
            var (error, usuarioId) = await AccesoPorRol.ComprobarAsync(_context, _usuario, Rol.GeneranReportes, "Solo el administrador y el Encargado generan reportes.");
            if (error is not null) return (error, string.Empty);
            var nombre = await _context.Usuarios.Where(u => u.Id == usuarioId).Select(u => u.Nombre + " " + u.Apellido).FirstAsync();
            return (null, nombre);
        }

        private (ResultadoServicio? Error, DateTime Desde, DateTime Hasta) Rango(FiltroReporte filtro)
        {
            var hoy = Ahora().Date;
            var hasta = filtro.Hasta?.Date ?? hoy;
            var desde = filtro.Desde?.Date ?? hasta.AddDays(-DiasPorOmision);
            if (hasta > DateTime.MaxValue.Date.AddDays(-2))
                return (ResultadoServicio.Invalido("La fecha final no es válida."), default, default);
            if (desde > hasta)
                return (ResultadoServicio.Invalido("La fecha inicial no puede ser posterior a la final."), default, default);
            if ((hasta - desde).TotalDays > MaximoDias)
                return (ResultadoServicio.Invalido($"El rango no puede pasar de {MaximoDias} días."), default, default);
            return (null, desde, hasta);
        }

        private static (ResultadoServicio? Error, TEnum? Valor) Estado<TEnum>(string? texto) where TEnum : struct, Enum
        {
            if (string.IsNullOrWhiteSpace(texto)) return (null, null);
            if (!Enum.TryParse<TEnum>(texto.Trim(), ignoreCase: true, out var valor) || !Enum.IsDefined(valor))
                return (ResultadoServicio.Invalido("El estado no es válido."), null);
            return (null, valor);
        }

        private ReporteDto Nuevo(string titulo, DateTime desde, DateTime hasta, string generadoPor, FiltroReporte filtro, List<string> filtros) => new()
        {
            Titulo = titulo,
            Desde = desde,
            Hasta = hasta,
            Filtros = filtros,
            Generado = Ahora(),
            GeneradoPor = generadoPor
        };

        // Los filtros con nombre legible (el técnico y el área por su nombre, no por su Id)
        private async Task<List<string>> Descripcion(FiltroReporte filtro, string? estado)
        {
            var filtros = new List<string>();
            if (estado is not null) filtros.Add($"Estado: {estado}");
            if (filtro.TecnicoId is { } t)
                filtros.Add("Técnico: " + (await _context.Usuarios.Where(u => u.Id == t).Select(u => u.Nombre + " " + u.Apellido).FirstOrDefaultAsync() ?? t.ToString()));
            if (filtro.AreaId is { } a)
                filtros.Add("Área: " + (await _context.Areas.Where(x => x.Id == a).Select(x => x.Nombre).FirstOrDefaultAsync() ?? a.ToString()));
            if (filtro.EdificioId is { } ed)
                filtros.Add("Edificio: " + (await _context.Edificios.Where(x => x.Id == ed).Select(x => x.Nombre).FirstOrDefaultAsync() ?? ed.ToString()));
            if (filtro.LugarId is { } lu)
                filtros.Add("Lugar: " + (await _context.Lugares.Where(x => x.Id == lu).Select(x => x.Nombre).FirstOrDefaultAsync() ?? lu.ToString()));
            return filtros;
        }

        // Con edificio y lugar a la vez, el lugar tiene que ser de ese edificio (si no, el reporte saldría vacío sin explicar por qué).
        // Un lugar o un edificio que no existen no son error: el reporte sale vacío y el encabezado los nombra por su número, como el área
        private async Task<ResultadoServicio?> UbicacionInvalidaAsync(FiltroReporte filtro)
        {
            if (filtro.EdificioId is not { } edificio || filtro.LugarId is not { } lugar) return null;
            var edificioDelLugar = await _context.Lugares.AsNoTracking().Where(l => l.Id == lugar).Select(l => (int?)l.EdificioId).FirstOrDefaultAsync();
            return edificioDelLugar is { } e && e != edificio ? ResultadoServicio.Invalido("El lugar no es de ese edificio.") : null;
        }

        private static string MensajeDemasiadas(int total) =>
            $"El reporte tiene {total} filas y el máximo es {MaximoFilas}. Acota el rango de fechas o agrega un filtro.";

        private static string Dinero(decimal monto) => monto.ToString("C2", CultureInfo.GetCultureInfo("es-MX"));

        // Para el nombre del archivo: sin acentos ni espacios
        private static string Normalizar(string texto)
        {
            var sinAcentos = new string(texto.Normalize(System.Text.NormalizationForm.FormD)
                .Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark).ToArray());
            return string.Concat(sinAcentos.ToLowerInvariant().Select(c => char.IsLetterOrDigit(c) ? c : '-')).Replace("reporte-de-", "");
        }
    }
}
