namespace SistemaSolicitudesApplication.Ordenes
{
    // Lo que manda el técnico al emitir el dictamen (las fotos van aparte, en la misma petición)
    public class EmitirDictamenDto
    {
        public string Descripcion { get; set; } = string.Empty;
        public bool RequiereCompra { get; set; }              // camino B: refacción o proveedor externo
        public decimal? CostoEstimado { get; set; }           // obligatorio si requiere compra
        public string? Refacciones { get; set; }
        public int DiasEstimados { get; set; }                // el solicitante lo consulta en su panel
    }

    public class DictamenDto
    {
        public int Id { get; set; }
        public int NumControl { get; set; }
        public string Tecnico { get; set; } = string.Empty;
        public DateTime Fecha { get; set; }
        public string Descripcion { get; set; } = string.Empty;
        public bool RequiereCompra { get; set; }
        public decimal? CostoEstimado { get; set; }
        public string? Refacciones { get; set; }
        public int? DiasEstimados { get; set; }
        public List<EvidenciaDto> Fotos { get; set; } = new();
    }

    public class EvidenciaDto
    {
        public int Id { get; set; }
        public string TipoContenido { get; set; } = string.Empty;
        public int Tamano { get; set; }
        public string HashSha256 { get; set; } = string.Empty;   // para demostrar en una auditoría que el archivo no cambió
        public DateTime Fecha { get; set; }
    }

    // Una foto lista para entregarse: el que lo recibe cierra el flujo
    public class EvidenciaArchivoDto
    {
        public Stream Contenido { get; set; } = Stream.Null;
        public string TipoContenido { get; set; } = string.Empty;
    }
}
