namespace SolicitudesApiWeb.Models
{
    // Cuerpo multipart/form-data de POST api/Ordenes/{numControl}/Dictamen: los datos del dictamen y las fotos juntos,
    // para que se guarden todos o ninguno. Los límites y el tipo real de cada foto los valida DictamenService
    public class EmitirDictamenForm
    {
        public string? Descripcion { get; set; }
        public bool RequiereCompra { get; set; }
        // Texto y no decimal?: un formulario se convierte con la cultura del servidor, y con una de coma decimal
        // "1500.50" se leería como 150050. El controlador lo convierte con cultura invariante
        public string? CostoEstimado { get; set; }
        public string? Refacciones { get; set; }
        public int DiasEstimados { get; set; }
        public List<IFormFile> Fotos { get; set; } = new();
    }
}
