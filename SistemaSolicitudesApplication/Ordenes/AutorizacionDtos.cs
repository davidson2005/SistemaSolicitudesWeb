namespace SistemaSolicitudesApplication.Ordenes
{
    // Lo que manda Finanzas al autorizar el gasto (la cotización va aparte, en la misma petición)
    public class AutorizarOrdenDto
    {
        public string? Partida { get; set; }                  // 5 dígitos, por ejemplo 35101
        public decimal? MontoAutorizado { get; set; }
        public string? MotivoCambioMonto { get; set; }        // obligatorio si el monto difiere del costo estimado del dictamen
    }

    // Cuerpo de rechazar, reabrir y cancelar
    public class MotivoDto
    {
        public string? Motivo { get; set; }
    }

    public class AutorizacionDto
    {
        public int NumControl { get; set; }
        public string Autorizacion { get; set; } = string.Empty;
        public string? Partida { get; set; }
        public decimal? MontoAutorizado { get; set; }
        // El del dictamen: la pantalla de Finanzas precarga con él el monto autorizado
        public decimal? CostoEstimado { get; set; }
        public EvidenciaDto? Cotizacion { get; set; }
        public List<DecisionAutorizacionDto> Decisiones { get; set; } = new();
    }

    public class DecisionAutorizacionDto
    {
        public string Paso { get; set; } = string.Empty;
        public string Resolucion { get; set; } = string.Empty;
        public string Usuario { get; set; } = string.Empty;
        public DateTime Fecha { get; set; }
        public string? Motivo { get; set; }
        public string? Partida { get; set; }
        public decimal? MontoAutorizado { get; set; }
    }
}
