namespace SistemaSolicitudesApplication.Ordenes
{
    // Todo lo que lleva el PDF de auditoría de una orden. Es un modelo plano, con textos ya listos para imprimir:
    // quien dibuja el PDF (Infrastructure) no consulta la base de datos ni conoce las reglas del negocio
    public class ExpedienteOrdenDto
    {
        // La orden
        public int NumControl { get; set; }
        public string Folio { get; set; } = string.Empty;
        public string Estado { get; set; } = string.Empty;
        public string Autorizacion { get; set; } = string.Empty;
        public string Prioridad { get; set; } = string.Empty;
        public string TipoGestion { get; set; } = string.Empty;
        public string Ejecucion { get; set; } = string.Empty;
        public string TipoServicio { get; set; } = string.Empty;
        public string? ProveedorExterno { get; set; }
        public string? ContactoProveedor { get; set; }
        public string? Tecnico { get; set; }
        public DateTime FechaRealizacion { get; set; }
        public string TrabajoARealizar { get; set; } = string.Empty;
        public string? TrabajoRealizado { get; set; }

        // La solicitud que la originó
        public string Solicitante { get; set; } = string.Empty;
        public string Area { get; set; } = string.Empty;
        public string? Edificio { get; set; }
        public string? LugarFalla { get; set; }
        public DateTime FechaElaboracion { get; set; }
        public string DescripcionSolicitud { get; set; } = string.Empty;

        // Dictamen con el tipo, el tamaño y el SHA-256 de cada foto; las fotos no se incrustan
        public DictamenDto? Dictamen { get; set; }

        // El gasto: cotización, partida y monto vigentes, y cada decisión tomada (de la tabla inmutable)
        public EvidenciaDto? Cotizacion { get; set; }
        public string? Partida { get; set; }
        public decimal? MontoAutorizado { get; set; }
        public List<DecisionAutorizacionDto> Decisiones { get; set; } = new();

        public List<OrdenMaterialDto> Materiales { get; set; } = new();

        // El cierre: null mientras la orden no esté cerrada
        public string? CerradaPor { get; set; }
        public DateTime? FechaCierre { get; set; }

        // Bitácora de la solicitud y de la orden juntas, en orden cronológico
        public List<RegistroHistorialDto> Historial { get; set; } = new();

        // Cuántos registros más antiguos no caben en el PDF (lleva solo los más recientes)
        public int HistorialOmitido { get; set; }

        // Quién y cuándo generó el PDF
        public string GeneradoPor { get; set; } = string.Empty;
        public DateTime Generado { get; set; }
    }

    public class RegistroHistorialDto
    {
        public DateTime Fecha { get; set; }
        public string Ambito { get; set; } = string.Empty;   // Solicitud u Orden
        public string Accion { get; set; } = string.Empty;
        public string Usuario { get; set; } = string.Empty;
        public string? Detalle { get; set; }
    }

    public class ArchivoPdfDto
    {
        public string NombreArchivo { get; set; } = string.Empty;
        public byte[] Contenido { get; set; } = Array.Empty<byte>();
    }
}
