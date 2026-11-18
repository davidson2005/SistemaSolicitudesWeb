using SistemaSolicitudesCore.Entidades.Usuarios;

namespace SistemaSolicitudesCore.Entidades.Inventario
{
    // Bitácora de entradas y salidas del almacén. Cada movimiento es de un material o de una herramienta, nunca de ambos
    public class MovimientoInventario
    {
        public int Id { get; set; }

        public int? MaterialId { get; set; }
        public Material? Material { get; set; }

        public int? Cod_Herramientas { get; set; }
        public Herramienta? Herramienta { get; set; }

        public TipoMovimiento Tipo { get; set; }

        public int Cantidad { get; set; }

        // La fija quien registra el movimiento (con TimeProvider, no DateTime.Now)
        public required DateTime Fecha { get; set; }

        // Usuario que registró el movimiento
        public int UsuarioId { get; set; }
        public Usuario Usuario { get; set; } = null!;
    }

    public enum TipoMovimiento
    {
        Entrada = 1,
        Salida = 2
    }
}
