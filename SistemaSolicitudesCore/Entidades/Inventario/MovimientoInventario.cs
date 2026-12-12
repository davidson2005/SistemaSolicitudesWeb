using SistemaSolicitudesCore.Entidades.Usuarios;

namespace SistemaSolicitudesCore.Entidades.Inventario
{
    // Bitácora de entradas y salidas del almacén. Cada movimiento es de un material o de una herramienta, nunca de ambos.
    // Es un registro de auditoría: solo se crea, nunca se edita (igual que la bitácora)
    public class MovimientoInventario
    {
        // EF Core la usa al leer de la base; el código crea movimientos con ParaMaterial y ParaHerramienta
        private MovimientoInventario() { }

        public static MovimientoInventario ParaMaterial(int materialId, TipoMovimiento tipo, int cantidad, DateTime fecha, int usuarioId)
        {
            if (!Enum.IsDefined(tipo)) throw new ArgumentException("El tipo de movimiento no es válido.", nameof(tipo));
            if (cantidad <= 0) throw new ArgumentOutOfRangeException(nameof(cantidad), "La cantidad debe ser mayor a cero.");

            return new MovimientoInventario { MaterialId = materialId, Tipo = tipo, Cantidad = cantidad, Fecha = fecha, UsuarioId = usuarioId };
        }

        public static MovimientoInventario ParaHerramienta(int codHerramientas, TipoMovimiento tipo, int cantidad, DateTime fecha, int usuarioId)
        {
            if (!Enum.IsDefined(tipo)) throw new ArgumentException("El tipo de movimiento no es válido.", nameof(tipo));
            if (cantidad <= 0) throw new ArgumentOutOfRangeException(nameof(cantidad), "La cantidad debe ser mayor a cero.");

            return new MovimientoInventario { Cod_Herramientas = codHerramientas, Tipo = tipo, Cantidad = cantidad, Fecha = fecha, UsuarioId = usuarioId };
        }

        public int Id { get; private set; }

        public int? MaterialId { get; private set; }
        public Material? Material { get; private set; }

        public int? Cod_Herramientas { get; private set; }
        public Herramienta? Herramienta { get; private set; }

        // La compra recibida de la que viene esta entrada; null en las demás (entradas sueltas, altas, consumos, bajas)
        public int? CompraId { get; private set; }
        public Compra? Compra { get; private set; }

        public TipoMovimiento Tipo { get; private set; }

        public int Cantidad { get; private set; }

        // La fija quien registra el movimiento (con TimeProvider, no DateTime.Now)
        public DateTime Fecha { get; private set; }

        // Usuario que registró el movimiento
        public int UsuarioId { get; private set; }
        public Usuario Usuario { get; private set; } = null!;
    }

    public enum TipoMovimiento
    {
        Entrada = 1,
        Salida = 2
    }
}
