namespace SistemaSolicitudesWeb.ViewModels.SolicitudViewModels
{
    // Cuerpo que manda NuevaSolicitud.js (la API valida los datos)
    public class NuevaSolicitudPeticion
    {
        public int AreaId { get; set; }
        public string? Descripcion { get; set; }
        public string? Ejecucion { get; set; }
    }
}
