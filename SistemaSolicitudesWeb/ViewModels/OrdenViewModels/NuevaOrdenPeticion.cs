namespace SistemaSolicitudesWeb.ViewModels.OrdenViewModels
{
    // Cuerpo que manda NuevaOrden.js (la API valida los datos)
    public class NuevaOrdenPeticion
    {
        public string? FolioSolicitud { get; set; }
        public int TipoServicioId { get; set; }
        public string? TrabajoARealizar { get; set; }
        public string? TipoGestion { get; set; }
        public string? Programa { get; set; }
        public string? Prioridad { get; set; }
        public string? Ejecucion { get; set; }
        public int? TecnicoId { get; set; }
        public string? ProveedorExterno { get; set; }
        public string? ContactoProveedor { get; set; }
    }
}
