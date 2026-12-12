using SistemaSolicitudesApplication.Ordenes;

namespace SistemaSolicitudesApplication.Common.Interfaces
{
    // Dibuja el PDF de auditoría de una orden. Lo implementa Infrastructure; Application solo arma el expediente
    public interface IGeneradorPdfOrden
    {
        byte[] Generar(ExpedienteOrdenDto expediente);
    }
}
