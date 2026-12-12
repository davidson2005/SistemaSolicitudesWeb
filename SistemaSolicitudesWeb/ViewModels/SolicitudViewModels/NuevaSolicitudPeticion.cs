namespace SistemaSolicitudesWeb.ViewModels.SolicitudViewModels
{
    // Cuerpo que manda NuevaSolicitud.js (la API valida los datos)
    public class NuevaSolicitudPeticion
    {
        // El área del solicitante sale de su usuario; solo SUPER_ADMIN la manda, al registrar en nombre de otra persona
        public int? AreaId { get; set; }
        public int EdificioId { get; set; }
        // Lugar de la lista del edificio; null con "Otro", y entonces va el texto de LugarFalla
        public int? LugarId { get; set; }
        public string? LugarFalla { get; set; }
        public string? Descripcion { get; set; }
        public string? Ejecucion { get; set; }
    }
}
