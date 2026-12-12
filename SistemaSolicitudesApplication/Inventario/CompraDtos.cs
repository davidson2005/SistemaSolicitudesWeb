namespace SistemaSolicitudesApplication.Inventario
{
    // ---------- Compras recibidas en el almacén ----------

    // Lo que manda quien recibe la compra. El sistema no hace el proceso de compra (Recursos Materiales y Financieros):
    // registra lo que llegó, para que suba el inventario
    public class RegistrarCompraDto
    {
        public DateTime FechaRecepcion { get; set; }              // solo cuenta la fecha
        public string Proveedor { get; set; } = string.Empty;
        public string NumeroFactura { get; set; } = string.Empty;  // factura o remisión
        public string? NumeroOrdenCompra { get; set; }
        public int? NumControl { get; set; }                       // la orden de trabajo para la que se compró, si se sabe
        public string? Observaciones { get; set; }
        public List<PartidaCompraDto>? Partidas { get; set; } = new();
    }

    // Una de las dos: MaterialId o CodHerramientas
    public class PartidaCompraDto
    {
        public int? MaterialId { get; set; }
        public int? CodHerramientas { get; set; }
        public int Cantidad { get; set; }
        public decimal? CostoUnitario { get; set; }
    }

    public class FiltroCompras
    {
        public DateTime? Desde { get; set; }                       // fecha de recepción, incluida
        public DateTime? Hasta { get; set; }                       // fecha de recepción, incluida
        public string? Texto { get; set; }                         // busca en proveedor, factura y orden de compra
        public int Pagina { get; set; } = 1;
        public int TamanoPagina { get; set; } = 10;
    }

    public class CompraResumenDto
    {
        public int Id { get; set; }
        public DateTime FechaRecepcion { get; set; }
        public string Proveedor { get; set; } = string.Empty;
        public string NumeroFactura { get; set; } = string.Empty;
        public string? NumeroOrdenCompra { get; set; }
        public int? NumControl { get; set; }
        public int Partidas { get; set; }
        public decimal? Total { get; set; }
    }

    public class CompraDetalleDto
    {
        public int Id { get; set; }
        public DateTime FechaRecepcion { get; set; }
        public string Proveedor { get; set; } = string.Empty;
        public string NumeroFactura { get; set; } = string.Empty;
        public string? NumeroOrdenCompra { get; set; }
        public int? NumControl { get; set; }
        public string? Observaciones { get; set; }
        public string RegistradaPor { get; set; } = string.Empty;
        public DateTime FechaRegistro { get; set; }
        public List<PartidaDetalleDto> Partidas { get; set; } = new();
        public decimal? Total { get; set; }                        // suma de las partidas con costo; null si ninguna lo trae
    }

    public class PartidaDetalleDto
    {
        public string Tipo { get; set; } = string.Empty;           // "Material" o "Herramienta"
        public int ArticuloId { get; set; }
        public string Codigo { get; set; } = string.Empty;         // clave del material; número de la herramienta
        public string Nombre { get; set; } = string.Empty;
        public string? UnidadOMarca { get; set; }                  // unidad de medida del material o marca de la herramienta
        public int Cantidad { get; set; }
        public decimal? CostoUnitario { get; set; }
        public decimal? Importe { get; set; }
    }
}
