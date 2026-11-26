using SistemaSolicitudesCore.Entidades.Inventario;
using SistemaSolicitudesCore.Entidades.Ordenes;

namespace SistemaSolicitudes.Tests.Core
{
    public class HerramientaTests
    {
        private static Herramienta Taladros(int cantidad) => new()
        {
            Nombre_Herramientas = "Taladro",
            Cantidad = cantidad,
            Fecha_Adquisicion = new DateTime(2025, 1, 15)
        };

        [Theory]
        [InlineData(5, 0, 5)]
        [InlineData(5, 2, 3)]
        [InlineData(5, 5, 0)]
        [InlineData(5, 7, 0)] // nunca negativo
        public void CantidadDisponibleRestaLasPiezasPrestadas(int total, int prestadas, int esperado)
        {
            Assert.Equal(esperado, Taladros(total).CantidadDisponible(prestadas));
        }

        [Theory]
        [InlineData(3, true)]
        [InlineData(4, false)]
        [InlineData(0, false)]
        [InlineData(-1, false)]
        public void PuedePrestarSoloHastaLasPiezasDisponibles(int pedidas, bool esperado)
        {
            // 5 piezas con 2 prestadas: quedan 3
            Assert.Equal(esperado, Taladros(5).PuedePrestar(pedidas, piezasPrestadas: 2));
        }

        [Fact]
        public void SigueSinDevolverSoloAceptaLosPrestamosAbiertos()
        {
            var sigueSinDevolver = OrdenHerramienta.SigueSinDevolver.Compile();
            OrdenHerramienta Prestamo(EstadoPrestamo estado) => new() { Estado = estado, FechaPrestamo = DateTime.MinValue };

            Assert.True(sigueSinDevolver(Prestamo(EstadoPrestamo.Prestada)));
            Assert.False(sigueSinDevolver(Prestamo(EstadoPrestamo.Devuelta)));
            Assert.False(sigueSinDevolver(Prestamo(EstadoPrestamo.Perdida)));
            Assert.False(sigueSinDevolver(Prestamo(EstadoPrestamo.Cobrada)));
        }
    }
}
