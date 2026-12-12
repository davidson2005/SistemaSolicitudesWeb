using SistemaSolicitudesApplication.Reportes;

namespace SistemaSolicitudesApplication.Common.Interfaces
{
    // Dibuja un reporte ya armado como tabla. Lo implementa Infrastructure; Application solo arma las filas
    public interface IGeneradorPdfReporte
    {
        byte[] Generar(ReporteDto reporte);
    }
}
