namespace SistemaSolicitudesApplication.Ordenes
{
    // Una fila de la tabla de la vista Órdenes
    public class OrdenListaDto
    {
        public int NumControl { get; set; }
        public string TipoGestion { get; set; } = string.Empty;       // Preventivo, Correctivo, Solicitud o Programada
        public string TipoServicio { get; set; } = string.Empty;
        public string? Tecnico { get; set; }                         // null si la orden es externa o aún no tiene técnico
        public string? ProveedorExterno { get; set; }                // solo en las órdenes externas
        public DateTime FechaRealizacion { get; set; }
        public string? TrabajoRealizado { get; set; }
        public string? Programa { get; set; }                        // Anual, Trimestral... (null si no es programada)
        public string Estado { get; set; } = string.Empty;           // nombre de EstadoOrden
        public string Prioridad { get; set; } = string.Empty;        // Normal o Urgente
        public DateTime? FechaVerificacion { get; set; }
        public int CantidadMateriales { get; set; }                  // cuántos materiales usó (para mostrar o no el botón)
    }

    // Una línea del detalle de material de una orden
    public class OrdenMaterialDto
    {
        public string Nombre { get; set; } = string.Empty;
        public int Cantidad { get; set; }
        public string UnidadMedida { get; set; } = string.Empty;
    }
}
