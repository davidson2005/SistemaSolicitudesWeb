namespace SistemaSolicitudesCore.Entidades.Catalogos
{
    // Aula, laboratorio, taller... dentro de un edificio: lo que se elige como lugar de la falla en "Nueva solicitud".
    // Uno que ya usa alguna solicitud no se borra: se desactiva y deja de ofrecerse
    public class Lugar
    {
        public int Id { get; set; }

        public string Nombre { get; set; } = string.Empty; // Ej. "Laboratorio de Redes", "Aula B-101"

        public int EdificioId { get; set; }
        public Edificio? Edificio { get; set; }

        public bool Activo { get; set; } = true;
    }
}
