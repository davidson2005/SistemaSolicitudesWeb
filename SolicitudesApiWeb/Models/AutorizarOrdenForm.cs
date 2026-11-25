namespace SolicitudesApiWeb.Models
{
    // Cuerpo multipart/form-data de POST api/Ordenes/{numControl}/Autorizacion/Autorizar: los datos del gasto y la cotización
    // juntos, para que se guarden todos o ninguno. Los límites y el tipo real de la cotización los valida AutorizacionService
    public class AutorizarOrdenForm
    {
        public string? Partida { get; set; }
        // Texto y no decimal?, por la misma razón que CostoEstimado en EmitirDictamenForm: el controlador lo convierte
        // con cultura invariante (punto decimal)
        public string? MontoAutorizado { get; set; }
        public string? MotivoCambioMonto { get; set; }
        public IFormFile? Cotizacion { get; set; }
    }
}
