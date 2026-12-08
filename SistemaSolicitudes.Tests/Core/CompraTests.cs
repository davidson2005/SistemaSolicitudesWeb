using SistemaSolicitudesCore.Entidades.Inventario;

namespace SistemaSolicitudes.Tests.Core
{
    // Compra recibida en el almacén: reglas de dominio (los mensajes amables y los topes de largo los da CompraService)
    public class CompraTests
    {
        private static readonly DateTime Recepcion = new(2026, 12, 7);
        private static readonly DateTime Registro = new(2026, 12, 8, 10, 0, 0);

        private static PartidaCompra DeMaterial(int id = 1, int cantidad = 10, decimal? costo = null) => new(id, null, cantidad, costo);
        private static PartidaCompra DeHerramienta(int cod = 1, int cantidad = 2, decimal? costo = null) => new(null, cod, cantidad, costo);

        private static Compra Nueva(IReadOnlyList<PartidaCompra>? partidas = null, string proveedor = "  Ferretería López ", string factura = " A-123 ") =>
            Compra.Crear(Recepcion, proveedor, factura, " OC-9 ", 5, "  ", usuarioId: 7, Registro, partidas ?? [DeMaterial(), DeHerramienta(costo: 120.5m)]);

        [Fact]
        public void CrearGuardaElEncabezadoSinEspaciosYLasPartidas()
        {
            var compra = Nueva();

            Assert.Equal((Recepcion, "Ferretería López", "A-123", "OC-9", (int?)5, (string?)null, 7, Registro),
                (compra.FechaRecepcion, compra.Proveedor, compra.NumeroFactura, compra.NumeroOrdenCompra, compra.Num_Control, compra.Observaciones,
                 compra.UsuarioId, compra.FechaRegistro));
            Assert.Equal(2, compra.Partidas.Count);
            var herramienta = compra.Partidas.Single(p => p.Cod_Herramientas == 1);
            Assert.Equal((null, 2, 120.5m), (herramienta.MaterialId, herramienta.Cantidad, herramienta.CostoUnitario));
        }

        [Fact]
        public void LaFechaDeRecepcionSeGuardaSinHora()
        {
            var compra = Compra.Crear(Recepcion.AddHours(15), "P", "F", null, null, null, 1, Registro, [DeMaterial()]);

            Assert.Equal(Recepcion, compra.FechaRecepcion);
        }

        [Theory]
        [InlineData(0)]
        [InlineData(51)]
        public void CrearSinPartidasOConMasDe50Falla(int cuantas)
        {
            var partidas = Enumerable.Range(1, cuantas).Select(i => DeMaterial(i)).ToList();

            Assert.ThrowsAny<ArgumentException>(() => Nueva(partidas));
        }

        [Fact]
        public void UnaPartidaConLosDosArticulosOSinNingunoFalla()
        {
            Assert.ThrowsAny<ArgumentException>(() => Nueva([new PartidaCompra(1, 1, 1, null)]));
            Assert.ThrowsAny<ArgumentException>(() => Nueva([new PartidaCompra(null, null, 1, null)]));
        }

        [Fact]
        public void UnaPartidaConCantidadCeroOCostoCeroFalla()
        {
            Assert.ThrowsAny<ArgumentException>(() => Nueva([DeMaterial(cantidad: 0)]));
            Assert.ThrowsAny<ArgumentException>(() => Nueva([DeMaterial(costo: 0m)]));
            Assert.ThrowsAny<ArgumentException>(() => Nueva([DeMaterial(costo: -1m)]));
        }

        [Fact]
        public void UnArticuloRepetidoFalla()
        {
            Assert.ThrowsAny<ArgumentException>(() => Nueva([DeMaterial(1), DeMaterial(1, cantidad: 3)]));
            // El mismo número en material y en herramienta son artículos distintos
            Assert.Equal(2, Nueva([DeMaterial(1), DeHerramienta(1)]).Partidas.Count);
        }

        [Theory]
        [InlineData("", "F")]
        [InlineData("   ", "F")]
        [InlineData("P", "")]
        [InlineData("P", "  ")]
        public void CrearSinProveedorOSinFacturaFalla(string proveedor, string factura)
        {
            Assert.ThrowsAny<ArgumentException>(() => Nueva(proveedor: proveedor, factura: factura));
        }

        [Fact]
        public void LigarMovimientoLoAgregaALaCompra()
        {
            var compra = Nueva();
            var movimiento = MovimientoInventario.ParaMaterial(1, TipoMovimiento.Entrada, 10, Registro, 7);

            compra.LigarMovimiento(movimiento);

            Assert.Same(movimiento, Assert.Single(compra.Movimientos));
        }
    }
}
