using SistemaSolicitudesCore.Entidades.Ordenes;
using SistemaSolicitudesCore.Entidades.Usuarios;

namespace SistemaSolicitudesCore.Entidades.Inventario
{
    // Una partida de la compra tal como llega: material o herramienta del catálogo, cantidad y costo unitario opcional
    public sealed record PartidaCompra(int? MaterialId, int? CodHerramientas, int Cantidad, decimal? CostoUnitario);

    // Compra recibida en el almacén de Mantenimiento: lo que llegó, de qué proveedor y con qué factura o remisión.
    // El proceso de compra (requisición, orden de compra, pago) lo hacen Recursos Materiales y Financieros, fuera del sistema.
    // Cada partida sube la existencia o las piezas con su movimiento de entrada ligado a la compra (CompraService).
    // Es evidencia de inventario: solo se crea, nunca se edita ni se borra (igual que los movimientos)
    public class Compra
    {
        public const int MaximoPartidas = 50;

        // EF Core la usa al leer de la base; el código crea compras con Crear
        private Compra() { }

        public static Compra Crear(DateTime fechaRecepcion, string proveedor, string numeroFactura, string? numeroOrdenCompra, int? numControl,
            string? observaciones, int usuarioId, DateTime fechaRegistro, IReadOnlyList<PartidaCompra> partidas)
        {
            if (string.IsNullOrWhiteSpace(proveedor)) throw new ArgumentException("El proveedor es requerido.", nameof(proveedor));
            if (string.IsNullOrWhiteSpace(numeroFactura)) throw new ArgumentException("La factura o remisión es requerida.", nameof(numeroFactura));
            if (partidas is null || partidas.Count is 0 or > MaximoPartidas)
                throw new ArgumentException($"Una compra lleva de 1 a {MaximoPartidas} partidas.", nameof(partidas));

            var compra = new Compra
            {
                FechaRecepcion = fechaRecepcion.Date,
                Proveedor = proveedor.Trim(),
                NumeroFactura = numeroFactura.Trim(),
                NumeroOrdenCompra = Opcional(numeroOrdenCompra),
                Num_Control = numControl,
                Observaciones = Opcional(observaciones),
                UsuarioId = usuarioId,
                FechaRegistro = fechaRegistro
            };

            foreach (var p in partidas)
            {
                if ((p.MaterialId is null) == (p.CodHerramientas is null))
                    throw new ArgumentException("Cada partida es de un material o de una herramienta, no de los dos.", nameof(partidas));
                if (p.Cantidad <= 0) throw new ArgumentException("La cantidad de cada partida debe ser mayor a cero.", nameof(partidas));
                if (p.CostoUnitario is <= 0) throw new ArgumentException("El costo unitario, si se indica, debe ser mayor a cero.", nameof(partidas));
                // Un mismo artículo va en una sola partida (se suma la cantidad)
                if (compra.Partidas.Any(x => x.MaterialId == p.MaterialId && x.Cod_Herramientas == p.CodHerramientas))
                    throw new ArgumentException("Un artículo no se repite en la misma compra.", nameof(partidas));

                compra.Partidas.Add(new CompraPartida(p.MaterialId, p.CodHerramientas, p.Cantidad, p.CostoUnitario));
            }
            return compra;
        }

        private static string? Opcional(string? texto) => string.IsNullOrWhiteSpace(texto) ? null : texto.Trim();

        // El movimiento de entrada de una partida (Material.Recibir o Herramienta.AgregarPiezas): EF llena su CompraId al guardar
        public void LigarMovimiento(MovimientoInventario movimiento) => Movimientos.Add(movimiento);

        public int Id { get; private set; }

        public DateTime FechaRecepcion { get; private set; }          // solo fecha

        public string Proveedor { get; private set; } = string.Empty;

        public string NumeroFactura { get; private set; } = string.Empty; // factura o remisión

        public string? NumeroOrdenCompra { get; private set; }

        // La orden de trabajo para la que se compró, si se sabe
        public int? Num_Control { get; private set; }
        public OrdenDeTrabajo? Orden { get; private set; }

        public string? Observaciones { get; private set; }

        // Quién la registró y cuándo
        public int UsuarioId { get; private set; }
        public Usuario Usuario { get; private set; } = null!;
        public DateTime FechaRegistro { get; private set; }

        public ICollection<CompraPartida> Partidas { get; private set; } = new List<CompraPartida>();

        public ICollection<MovimientoInventario> Movimientos { get; private set; } = new List<MovimientoInventario>();
    }

    public class CompraPartida
    {
        private CompraPartida() { }

        internal CompraPartida(int? materialId, int? codHerramientas, int cantidad, decimal? costoUnitario)
        {
            MaterialId = materialId;
            Cod_Herramientas = codHerramientas;
            Cantidad = cantidad;
            CostoUnitario = costoUnitario;
        }

        public int Id { get; private set; }

        public int CompraId { get; private set; }
        public Compra Compra { get; private set; } = null!;

        // Exactamente uno de los dos (CHECK en la base)
        public int? MaterialId { get; private set; }
        public Material? Material { get; private set; }
        public int? Cod_Herramientas { get; private set; }
        public Herramienta? Herramienta { get; private set; }

        public int Cantidad { get; private set; }

        public decimal? CostoUnitario { get; private set; }
    }
}
