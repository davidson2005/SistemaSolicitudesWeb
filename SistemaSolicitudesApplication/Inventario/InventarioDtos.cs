using System.ComponentModel.DataAnnotations;

namespace SistemaSolicitudesApplication.Inventario
{
    // ---------- Herramientas (RF-005) ----------

    public class HerramientaDto
    {
        public int Id { get; set; }
        public string Nombre { get; set; } = string.Empty;
        public string Marca { get; set; } = string.Empty;
        public string? NumeroSerie { get; set; }
        public int Cantidad { get; set; }                     // piezas en total
        public int Prestadas { get; set; }                    // piezas que tiene algún técnico
        public int Disponibles { get; set; }                  // Cantidad - Prestadas
        public int Pedidas { get; set; }                      // peticiones sin entregar: no apartan piezas, solo avisan
        public decimal ValorReposicion { get; set; }
        public DateTime FechaAdquisicion { get; set; }
        public int CondicionId { get; set; }
        public string Condicion { get; set; } = string.Empty;
        public int EstadoId { get; set; }
        public string Estado { get; set; } = string.Empty;
        public int? AreaId { get; set; }
        public string? Area { get; set; }                     // null = almacén general
        public int? CategoriaId { get; set; }
        public string? Categoria { get; set; }
    }

    // Los largos máximos y los rangos los valida HerramientaService después de quitar espacios
    public class CrearHerramientaDto
    {
        [Required(ErrorMessage = "Escribe el nombre de la herramienta.")]
        public string Nombre { get; set; } = string.Empty;
        public string? Marca { get; set; }
        public string? NumeroSerie { get; set; }              // solo si hay una sola pieza
        public int Cantidad { get; set; }
        public decimal ValorReposicion { get; set; }
        public DateTime FechaAdquisicion { get; set; }
        public int CondicionId { get; set; }
        public int EstadoId { get; set; }
        public int? AreaId { get; set; }
        public int? CategoriaId { get; set; }
    }

    // Igual que al crear, sin el total de piezas: ese cambia con AjustarPiezasDto para que quede su movimiento
    public class ActualizarHerramientaDto
    {
        [Required(ErrorMessage = "Escribe el nombre de la herramienta.")]
        public string Nombre { get; set; } = string.Empty;
        public string? Marca { get; set; }
        public string? NumeroSerie { get; set; }
        public decimal ValorReposicion { get; set; }
        public int CondicionId { get; set; }
        public int EstadoId { get; set; }
        public int? AreaId { get; set; }
        public int? CategoriaId { get; set; }
    }

    // Altas y bajas de piezas con motivo obligatorio (RF-024)
    public class AjustarPiezasDto
    {
        // "Entrada" (altas) o "Salida" (bajas)
        public string Tipo { get; set; } = string.Empty;
        public int Cantidad { get; set; }
        public string? Motivo { get; set; }
    }

    // ---------- Materiales (RF-006, RF-024) ----------

    public class MaterialDto
    {
        public int Id { get; set; }
        public string Codigo { get; set; } = string.Empty;
        public string Nombre { get; set; } = string.Empty;
        public string UnidadMedida { get; set; } = string.Empty;
        public int CantidadDisponible { get; set; }
        public int CantidadMinima { get; set; }
        public string Estado { get; set; } = string.Empty;    // Agotado, PorAgotarse o Disponible
        public int? CategoriaId { get; set; }
        public string? Categoria { get; set; }
    }

    public class CrearMaterialDto
    {
        [Required(ErrorMessage = "Escribe el código del material.")]
        public string Codigo { get; set; } = string.Empty;
        [Required(ErrorMessage = "Escribe el nombre del material.")]
        public string Nombre { get; set; } = string.Empty;
        [Required(ErrorMessage = "Escribe la unidad de medida.")]
        public string UnidadMedida { get; set; } = string.Empty;
        public int CantidadInicial { get; set; }              // se registra como una entrada
        public int CantidadMinima { get; set; }
        public int? CategoriaId { get; set; }
    }

    // El código y la existencia no se editan: la existencia cambia con una entrada o con el consumo de una orden
    public class ActualizarMaterialDto
    {
        [Required(ErrorMessage = "Escribe el nombre del material.")]
        public string Nombre { get; set; } = string.Empty;
        [Required(ErrorMessage = "Escribe la unidad de medida.")]
        public string UnidadMedida { get; set; } = string.Empty;
        public int CantidadMinima { get; set; }
        public int? CategoriaId { get; set; }
    }

    public class EntradaMaterialDto
    {
        public int Cantidad { get; set; }
        public string? Observaciones { get; set; }
    }

    // ---------- Préstamos de herramientas (RF-012, RF-013) ----------

    public class PrestamoDto
    {
        public int Id { get; set; }
        public int NumControl { get; set; }
        public int CodHerramientas { get; set; }
        public string Herramienta { get; set; } = string.Empty;
        public int Cantidad { get; set; }
        public int TecnicoId { get; set; }
        public string Tecnico { get; set; } = string.Empty;
        public DateTime FechaPrestamo { get; set; }
        public DateTime? FechaDevolucion { get; set; }
        public string Estado { get; set; } = string.Empty;    // Solicitada, Prestada, Devuelta, Perdida, Cobrada o Rechazada
        public string? Observaciones { get; set; }
        public decimal? MontoCobrado { get; set; }
        public DateTime? FechaCobro { get; set; }
    }

    public class FiltroPrestamos
    {
        public string? Estado { get; set; }
        public int? TecnicoId { get; set; }
        public int? NumControl { get; set; }
        public int Pagina { get; set; } = 1;
        public int TamanoPagina { get; set; } = 20;
    }

    // El técnico pide la herramienta; el Encargado la registra como prestada de una vez
    public class PedirHerramientaDto
    {
        public int NumControl { get; set; }
        public int CodHerramientas { get; set; }
        public int Cantidad { get; set; }
    }

    public class DevolverPrestamoDto
    {
        public string? Observaciones { get; set; }
        // Si regresó en otra condición (por ejemplo dañada), la herramienta pasa a esa condición
        public int? CondicionId { get; set; }
    }

    // Motivo u observación de rechazar, perder o cobrar
    public class ObservacionPrestamoDto
    {
        public string? Observaciones { get; set; }
    }
}
