using SistemaSolicitudesCore.Entidades.Inventario;
using SistemaSolicitudesCore.Entidades.Ordenes;

namespace SistemaSolicitudes.Tests.Core
{
    // El material, sus líneas en una orden y los movimientos del almacén: el saldo solo baja con Descontar, la línea de una orden
    // solo crece y el movimiento solo se crea. Ninguna de las tres se puede escribir propiedad por propiedad desde un servicio
    public class InventarioTests
    {
        private static readonly DateTime Ahora = new(2026, 11, 26, 10, 0, 0);

        private static Material Cable(int disponible = 10, int minimo = 3) => Material.Crear("MAT-001", "Cable", "Metro", disponible, minimo);

        // ---------- Material ----------

        [Fact]
        public void CrearRecortaLosTextosYGuardaElSaldoYElMinimo()
        {
            var m = Material.Crear("  MAT-001 ", " Cable UTP ", " Metro ", 150, 50, categoriaId: 2);

            Assert.Equal("MAT-001", m.Codigo);
            Assert.Equal("Cable UTP", m.Nombre);
            Assert.Equal("Metro", m.UnidadMedida);
            Assert.Equal(150, m.CantidadDisponible);
            Assert.Equal(50, m.CantidadMinima);
            Assert.Equal(2, m.CategoriaId);
        }

        [Theory]
        [InlineData(null, "Cable", "Metro")]
        [InlineData("", "Cable", "Metro")]
        [InlineData("MAT-001", "  ", "Metro")]
        [InlineData("MAT-001", "Cable", null)]
        public void CrearSinCodigoNombreOUnidadLanza(string? codigo, string? nombre, string? unidad)
        {
            Assert.Throws<ArgumentException>(() => Material.Crear(codigo!, nombre!, unidad!, 1, 1));
        }

        [Fact]
        public void CrearConSaldoOMinimoNegativoLanza()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => Material.Crear("M", "Cable", "Metro", -1, 0));
            Assert.Throws<ArgumentOutOfRangeException>(() => Material.Crear("M", "Cable", "Metro", 0, -1));
            Material.Crear("M", "Cable", "Metro", 0, 0);
        }

        [Fact]
        public void DescontarBajaElSaldoYPermiteVaciarlo()
        {
            var m = Cable(10);

            m.Descontar(4, Ahora, 10);
            Assert.Equal(6, m.CantidadDisponible);
            m.Descontar(6, Ahora, 10);
            Assert.Equal(0, m.CantidadDisponible);
        }

        [Fact]
        public void DescontarDejaSuMovimientoDeSalidaConQuienYCuando()
        {
            var m = Cable(10);

            var devuelto = m.Descontar(4, Ahora, 10);

            var mov = Assert.Single(m.Movimientos);
            Assert.Same(devuelto, mov);
            Assert.Equal(TipoMovimiento.Salida, mov.Tipo);
            Assert.Equal(4, mov.Cantidad);
            Assert.Equal(Ahora, mov.Fecha);
            Assert.Equal(10, mov.UsuarioId);
        }

        [Theory]
        [InlineData(0)]
        [InlineData(-3)]
        public void DescontarUnaCantidadNoPositivaLanzaYNoCambiaElSaldo(int cantidad)
        {
            var m = Cable(10);

            Assert.Throws<ArgumentException>(() => m.Descontar(cantidad, Ahora, 10));
            Assert.Equal(10, m.CantidadDisponible);
            Assert.Empty(m.Movimientos);
        }

        [Fact]
        public void DescontarMasDeLoQueHayLanzaYElSaldoNuncaQuedaNegativo()
        {
            var m = Cable(10);

            var error = Assert.Throws<InvalidOperationException>(() => m.Descontar(11, Ahora, 10));

            Assert.Contains("No hay suficiente Cable", error.Message);
            Assert.Equal(10, m.CantidadDisponible);
            Assert.Empty(m.Movimientos);
        }

        [Theory]
        [InlineData(10, 10, true)]
        [InlineData(10, 11, false)]
        [InlineData(10, 0, false)]
        [InlineData(10, -1, false)]
        [InlineData(0, 1, false)]
        public void PuedeSurtirSoloSiLaCantidadEsPositivaYAlcanza(int disponible, int pedido, bool esperado)
        {
            Assert.Equal(esperado, Cable(disponible).PuedeSurtir(pedido));
        }

        [Theory]
        [InlineData(0, 3, EstadoInventario.Agotado)]
        [InlineData(3, 3, EstadoInventario.PorAgotarse)]
        [InlineData(1, 3, EstadoInventario.PorAgotarse)]
        [InlineData(4, 3, EstadoInventario.Disponible)]
        public void ElEstadoDelInventarioSeCalculaDelSaldoYElMinimo(int disponible, int minimo, EstadoInventario esperado)
        {
            Assert.Equal(esperado, Cable(disponible, minimo).EstadoInventario);
        }

        // ---------- OrdenMaterial ----------

        [Fact]
        public void LaLineaDeUnaOrdenNaceConSuCantidad()
        {
            var l = OrdenMaterial.Crear(5, 7, 3);

            Assert.Equal(5, l.Num_Control);
            Assert.Equal(7, l.MaterialId);
            Assert.Equal(3, l.Cantidad_Utilizada);
        }

        [Theory]
        [InlineData(0)]
        [InlineData(-1)]
        public void LaLineaSinCantidadPositivaNoSeCreaNiSeSuma(int cantidad)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => OrdenMaterial.Crear(5, 7, cantidad));
            var l = OrdenMaterial.Crear(5, 7, 3);
            Assert.Throws<ArgumentOutOfRangeException>(() => l.Sumar(cantidad));
            Assert.Equal(3, l.Cantidad_Utilizada);
        }

        [Fact]
        public void SumarAcumulaLoUsado()
        {
            var l = OrdenMaterial.Crear(5, 7, 3);

            l.Sumar(4);

            Assert.Equal(7, l.Cantidad_Utilizada);
        }

        [Fact]
        public void SumarQueDesbordaLanzaEnVezDeDarLaVuelta()
        {
            var l = OrdenMaterial.Crear(5, 7, int.MaxValue);

            Assert.Throws<OverflowException>(() => l.Sumar(1));
            Assert.Equal(int.MaxValue, l.Cantidad_Utilizada);
        }

        // ---------- MovimientoInventario ----------

        [Theory]
        [InlineData(TipoMovimiento.Salida)]
        [InlineData(TipoMovimiento.Entrada)]
        public void UnMovimientoDeMaterialGuardaTodoYNoLlevaHerramienta(TipoMovimiento tipo)
        {
            var mov = MovimientoInventario.ParaMaterial(7, tipo, 3, Ahora, 10);

            Assert.Equal(7, mov.MaterialId);
            Assert.Null(mov.Cod_Herramientas);
            Assert.Equal(tipo, mov.Tipo);
            Assert.Equal(3, mov.Cantidad);
            Assert.Equal(Ahora, mov.Fecha);
            Assert.Equal(10, mov.UsuarioId);
        }

        [Theory]
        [InlineData(0)]
        [InlineData(-2)]
        public void UnMovimientoSinCantidadPositivaNoSeCrea(int cantidad)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => MovimientoInventario.ParaMaterial(7, TipoMovimiento.Salida, cantidad, Ahora, 10));
        }

        [Fact]
        public void UnTipoDeMovimientoInventadoNoSeCrea()
        {
            Assert.Throws<ArgumentException>(() => MovimientoInventario.ParaMaterial(7, (TipoMovimiento)99, 1, Ahora, 10));
        }

        // ---------- Encapsulamiento ----------

        [Fact]
        public void NingunaDeLasTresExponeSettersPublicos()
        {
            foreach (var tipo in new[] { typeof(Material), typeof(OrdenMaterial), typeof(MovimientoInventario) })
                foreach (var propiedad in tipo.GetProperties().Where(p => p.GetSetMethod(nonPublic: false) is not null))
                    // Solo las propiedades de navegación (que EF llena al leer) y las colecciones quedan abiertas
                    Assert.False(propiedad.PropertyType.IsValueType || propiedad.PropertyType == typeof(string) || Nullable.GetUnderlyingType(propiedad.PropertyType) is not null,
                        $"{tipo.Name}.{propiedad.Name} tiene setter público");
        }
    }
}
