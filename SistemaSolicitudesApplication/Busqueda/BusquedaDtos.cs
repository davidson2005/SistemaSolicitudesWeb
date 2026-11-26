namespace SistemaSolicitudesApplication.Busqueda
{
    public class ResultadoBusquedaDto
    {
        public string Tipo { get; set; } = string.Empty;      // "solicitud", "tecnico", "herramienta" o "material"
        public string Clave { get; set; } = string.Empty;     // Folio, Id del usuario, código de herramienta o Id del material
        public string Titulo { get; set; } = string.Empty;
        public string Detalle { get; set; } = string.Empty;
    }
}
