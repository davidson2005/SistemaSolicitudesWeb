using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using SistemaSolicitudesApplication.Common;
using SistemaSolicitudesApplication.Reportes;
using SistemaSolicitudesCore.Entidades.Usuarios;

namespace SolicitudesApiWeb.Controllers
{
    // Reportes por rango de fechas (RF-019). Sin "formato" responden JSON; con formato=pdf, el archivo
    [Route("api/[controller]")]
    [ApiController]
    [Authorize(Roles = Rol.GeneranReportes)]
    [EnableRateLimiting("pdf")]
    public class ReportesController : ControllerBase
    {
        private readonly IReporteService _reportes;

        public ReportesController(IReporteService reportes)
        {
            _reportes = reportes;
        }

        // GET api/Reportes/Ordenes?desde=2026-11-01&hasta=2026-11-30&estado=Cerrada&tecnicoId=3&areaId=2&formato=pdf
        [HttpGet("Ordenes")]
        public async Task<IActionResult> Ordenes([FromQuery] FiltroReporte filtro, [FromQuery] string? formato)
        {
            return await Responder(await _reportes.OrdenesAsync(filtro), formato);
        }

        [HttpGet("Prestamos")]
        public async Task<IActionResult> Prestamos([FromQuery] FiltroReporte filtro, [FromQuery] string? formato)
        {
            return await Responder(await _reportes.PrestamosAsync(filtro), formato);
        }

        [HttpGet("Materiales")]
        public async Task<IActionResult> Materiales([FromQuery] FiltroReporte filtro, [FromQuery] string? formato)
        {
            return await Responder(await _reportes.ConsumoDeMaterialesAsync(filtro), formato);
        }

        private async Task<IActionResult> Responder(ResultadoServicio<ReporteDto> reporte, string? formato)
        {
            if (!string.Equals(formato, "pdf", StringComparison.OrdinalIgnoreCase))
            {
                if (!string.IsNullOrWhiteSpace(formato) && !string.Equals(formato, "json", StringComparison.OrdinalIgnoreCase))
                    return BadRequest(new { mensaje = "El formato debe ser json o pdf." });
                return reporte.ComoRespuesta();
            }

            var pdf = await _reportes.PdfAsync(reporte);
            if (!pdf.Exito) return pdf.ComoRespuesta();

            // Es una descarga con el tipo fijo; nada de lo que trae se interpreta como HTML
            Response.Headers["X-Content-Type-Options"] = "nosniff";
            Response.Headers["Cache-Control"] = "private, no-store";
            Response.Headers["Content-Security-Policy"] = "default-src 'none'; sandbox";
            return File(pdf.Valor!.Contenido, "application/pdf", pdf.Valor.NombreArchivo);
        }
    }
}
