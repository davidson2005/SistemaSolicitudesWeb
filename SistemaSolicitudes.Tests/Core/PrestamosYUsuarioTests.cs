using SistemaSolicitudesCore.Entidades.Inventario;
using SistemaSolicitudesCore.Entidades.Ordenes;
using SistemaSolicitudesCore.Entidades.Usuarios;

namespace SistemaSolicitudes.Tests.Core
{
    // Herramienta (el total de piezas solo cambia con sus métodos), OrdenHerramienta (el préstamo solo avanza por sus transiciones),
    // la entrada de material y Usuario (rol, estado y contraseña solo cambian con sus métodos)
    public class PrestamosYUsuarioTests
    {
        private static readonly DateTime Ahora = new(2026, 11, 27, 9, 0, 0);

        private static Herramienta Taladro(int cantidad = 5, string? serie = null) =>
            Herramienta.Crear("Taladro", "DeWalt", serie, cantidad, 850m, Ahora.AddYears(-1), condicionId: 1, estadoId: 1, areaId: null, categoriaId: null, Ahora, usuarioId: 7);

        // ---------- Herramienta ----------

        [Fact]
        public void CrearHerramientaDejaSuEntradaInicialYRecortaLosTextos()
        {
            var h = Herramienta.Crear("  Taladro ", " DeWalt ", null, 5, 850m, Ahora, 1, 1, 3, 2, Ahora, 7);

            Assert.Equal(("Taladro", "DeWalt", 5, 850m, 3, 2), (h.Nombre_Herramientas, h.Marca, h.Cantidad, h.ValorReposicion, h.AreaId, h.CategoriaId));
            var mov = Assert.Single(h.Movimientos);
            Assert.Equal((TipoMovimiento.Entrada, 5, 7, Ahora), (mov.Tipo, mov.Cantidad, mov.UsuarioId, mov.Fecha));
        }

        [Theory]
        [InlineData("", 1, 0)]
        [InlineData("   ", 1, 0)]
        [InlineData("Taladro", -1, 0)]
        [InlineData("Taladro", 1, -1)]
        public void CrearHerramientaInvalidaLanza(string nombre, int cantidad, int valor)
        {
            Assert.ThrowsAny<ArgumentException>(() => Herramienta.Crear(nombre, "M", null, cantidad, valor, Ahora, 1, 1, null, null, Ahora, 1));
        }

        // Primero el catálogo, después la compra trae las piezas (sin movimiento: no entró nada)
        [Fact]
        public void CrearSinSerieConCeroPiezasNoDejaMovimiento()
        {
            var h = Herramienta.Crear("Taladro", "M", null, 0, 850m, Ahora, 1, 1, null, null, Ahora, 1);

            Assert.Equal(0, h.Cantidad);
            Assert.Empty(h.Movimientos);
        }

        // Una herramienta con número de serie es una pieza única: se da de alta con ella
        [Fact]
        public void CrearConSerieSigueExigiendoUnaPieza()
        {
            Assert.ThrowsAny<ArgumentException>(() => Herramienta.Crear("Taladro", "M", "SN-1", 0, 850m, Ahora, 1, 1, null, null, Ahora, 1));
        }

        [Fact]
        public void ElNumeroDeSerieSoloVaConUnaPieza()
        {
            Assert.Throws<ArgumentException>(() => Taladro(cantidad: 2, serie: "SN-1"));
            Assert.Equal("SN-1", Taladro(cantidad: 1, serie: " SN-1 ").Numero_Serie);
            Assert.Throws<ArgumentException>(() => Taladro(cantidad: 3).ActualizarDatos("T", "M", "SN-2", 1m, 1, 1, null, null));
        }

        [Fact]
        public void AgregarYQuitarPiezasCambianElTotalYDejanSuMovimiento()
        {
            var h = Taladro(5);

            h.AgregarPiezas(3, Ahora, 9);
            Assert.Equal(8, h.Cantidad);
            var baja = h.QuitarPiezas(2, piezasPrestadas: 1, Ahora, 9);
            Assert.Equal(6, h.Cantidad);
            Assert.Equal((TipoMovimiento.Salida, 2, 9), (baja.Tipo, baja.Cantidad, baja.UsuarioId));
            Assert.Equal(3, h.Movimientos.Count);
        }

        [Fact]
        public void NoSeDanDeBajaLasPiezasPrestadas()
        {
            var h = Taladro(5);

            Assert.Throws<InvalidOperationException>(() => h.QuitarPiezas(5, piezasPrestadas: 1, Ahora, 9));
            Assert.Equal(5, h.Cantidad);
            Assert.Throws<ArgumentOutOfRangeException>(() => h.QuitarPiezas(0, 0, Ahora, 9));
            Assert.Throws<ArgumentOutOfRangeException>(() => h.AgregarPiezas(0, Ahora, 9));
        }

        [Fact]
        public void UnaHerramientaConSerieNoRecibeMasPiezas()
        {
            Assert.Throws<InvalidOperationException>(() => Taladro(1, "SN-1").AgregarPiezas(1, Ahora, 9));
        }

        [Fact]
        public void DarPorPerdidasBajaElTotalAunqueEstenPrestadasPeroNoMasDeLoQueHay()
        {
            var h = Taladro(2);

            h.DarPorPerdidas(2, Ahora, 9);
            Assert.Equal(0, h.Cantidad);
            Assert.Throws<InvalidOperationException>(() => h.DarPorPerdidas(1, Ahora, 9));
        }

        [Fact]
        public void PuedePrestarRespetaLasPiezasLibres()
        {
            var h = Taladro(5);

            Assert.True(h.PuedePrestar(4, piezasPrestadas: 1));
            Assert.False(h.PuedePrestar(5, piezasPrestadas: 1));
            Assert.False(h.PuedePrestar(0, 0));
            Assert.Equal(0, h.CantidadDisponible(9));
        }

        // ---------- Material: entradas ----------

        [Fact]
        public void RecibirSubeElSaldoYDejaSuMovimientoDeEntrada()
        {
            var m = Material.Crear("MAT-1", "Cable", "Metro", 4, 2);

            var mov = m.Recibir(6, Ahora, 3);

            Assert.Equal(10, m.CantidadDisponible);
            Assert.Equal((TipoMovimiento.Entrada, 6, 3, Ahora), (mov.Tipo, mov.Cantidad, mov.UsuarioId, mov.Fecha));
            Assert.Throws<ArgumentException>(() => m.Recibir(0, Ahora, 3));
            Assert.Throws<ArgumentException>(() => m.Recibir(-1, Ahora, 3));
        }

        [Fact]
        public void ActualizarDatosDelMaterialNoTocaElSaldoNiElCodigo()
        {
            var m = Material.Crear("MAT-1", "Cable", "Metro", 4, 2);

            m.ActualizarDatos(" Cable UTP ", " Pieza ", 9, 3);

            Assert.Equal(("MAT-1", "Cable UTP", "Pieza", 4, 9, 3), (m.Codigo, m.Nombre, m.UnidadMedida, m.CantidadDisponible, m.CantidadMinima, m.CategoriaId));
            Assert.Throws<ArgumentOutOfRangeException>(() => m.ActualizarDatos("C", "M", -1, null));
        }

        // ---------- OrdenHerramienta ----------

        [Fact]
        public void SolicitarYPrestarArrancanEnSuEstado()
        {
            Assert.Equal(EstadoPrestamo.Solicitada, OrdenHerramienta.Solicitar(1, 2, 3, 4, Ahora).Estado);
            var directo = OrdenHerramienta.Prestar(1, 2, 3, 4, Ahora);
            Assert.Equal((EstadoPrestamo.Prestada, 3, 4, Ahora), (directo.Estado, directo.Cantidad_Utilizada, directo.TecnicoId, directo.FechaPrestamo));
        }

        [Theory]
        [InlineData(0, 1, 1, 1)]
        [InlineData(1, 0, 1, 1)]
        [InlineData(1, 1, 0, 1)]
        [InlineData(1, 1, 1, 0)]
        public void UnPrestamoSinOrdenHerramientaCantidadOTecnicoLanza(int orden, int herramienta, int cantidad, int tecnico)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => OrdenHerramienta.Solicitar(orden, herramienta, cantidad, tecnico, Ahora));
        }

        [Fact]
        public void EntregarPasaASuPrestadaYFijaLaFechaDeSalida()
        {
            var p = OrdenHerramienta.Solicitar(1, 2, 3, 4, Ahora);

            p.Entregar(Ahora.AddHours(2));

            Assert.Equal((EstadoPrestamo.Prestada, Ahora.AddHours(2)), (p.Estado, p.FechaPrestamo));
            Assert.Throws<InvalidOperationException>(() => p.Entregar(Ahora));
        }

        [Fact]
        public void RechazarUnaPeticionPideMotivoYSoloValeDesdeSolicitada()
        {
            var p = OrdenHerramienta.Solicitar(1, 2, 3, 4, Ahora);

            Assert.Throws<ArgumentException>(() => p.RechazarPeticion("  "));
            Assert.Throws<ArgumentException>(() => p.RechazarPeticion(new string('a', 201)));
            p.RechazarPeticion(" No hay ");
            Assert.Equal((EstadoPrestamo.Rechazada, "No hay"), (p.Estado, p.Observaciones));
            Assert.Throws<InvalidOperationException>(() => p.Entregar(Ahora));
        }

        [Fact]
        public void DevolverSoloDesdePrestadaYFijaLaFecha()
        {
            var p = OrdenHerramienta.Prestar(1, 2, 3, 4, Ahora);

            p.Devolver(Ahora.AddDays(1), " Sin novedades ");

            Assert.Equal((EstadoPrestamo.Devuelta, Ahora.AddDays(1), "Sin novedades"), (p.Estado, p.FechaDevolucion, p.Observaciones));
            Assert.Throws<InvalidOperationException>(() => p.Devolver(Ahora, null));
            Assert.Throws<InvalidOperationException>(() => OrdenHerramienta.Solicitar(1, 2, 3, 4, Ahora).Devolver(Ahora, null));
        }

        [Fact]
        public void PerderPideObservacionYDejaPendienteElCobro()
        {
            var p = OrdenHerramienta.Prestar(1, 2, 3, 4, Ahora);

            Assert.Throws<ArgumentException>(() => p.ReportarPerdida("", 100m));
            Assert.Throws<ArgumentOutOfRangeException>(() => p.ReportarPerdida("Se cayó", -1m));
            Assert.Equal(EstadoPrestamo.Prestada, p.Estado);
            p.ReportarPerdida("Se cayó", 100m);
            Assert.Equal((EstadoPrestamo.Perdida, 100m), (p.Estado, p.ValorReposicionAlPerder));
            Assert.Null(p.FechaDevolucion);
            Assert.Throws<InvalidOperationException>(() => p.Devolver(Ahora, null));
        }

        [Fact]
        public void CobrarCalculaValorPorPiezasYSoloValeDesdePerdida()
        {
            var p = OrdenHerramienta.Prestar(1, 2, 3, 4, Ahora);
            Assert.Throws<InvalidOperationException>(() => p.Cobrar(Ahora, null));

            p.ReportarPerdida("Se cayó", 850.50m);
            p.Cobrar(Ahora.AddDays(3), null);

            Assert.Equal((EstadoPrestamo.Cobrada, 2551.50m, Ahora.AddDays(3), "Se cayó"), (p.Estado, p.MontoCobrado, p.FechaCobro, p.Observaciones));
            Assert.Throws<InvalidOperationException>(() => p.Cobrar(Ahora, null));
        }

        [Fact]
        public void ElCobroUsaElValorDeLaPerdidaYNoPasaDelTopeDeLaColumna()
        {
            var p = OrdenHerramienta.Prestar(1, 2, 2, 4, Ahora);

            Assert.Throws<ArgumentOutOfRangeException>(() => p.ReportarPerdida("x", 99_999_999.99m));
            Assert.Equal(EstadoPrestamo.Prestada, p.Estado);
            p.ReportarPerdida("x", 49_999_999.99m);
            p.Cobrar(Ahora, null);
            Assert.Equal(99_999_999.98m, p.MontoCobrado);
        }

        [Fact]
        public void UnaPerdidaSinValorGuardadoSeCobraConElValorQueSePasa()
        {
            var p = OrdenHerramienta.Prestar(1, 2, 2, 4, Ahora);
            p.ReportarPerdida("x", 10m);
            typeof(OrdenHerramienta).GetProperty(nameof(OrdenHerramienta.ValorReposicionAlPerder))!.GetSetMethod(true)!.Invoke(p, [null]);

            p.Cobrar(Ahora, null, valorSiFalta: 300m);

            Assert.Equal((300m, 600m), (p.ValorReposicionAlPerder, p.MontoCobrado));
        }

        [Fact]
        public void SoloLaPrestadaSigueSinDevolver()
        {
            var sigue = OrdenHerramienta.SigueSinDevolver.Compile();

            Assert.True(sigue(OrdenHerramienta.Prestar(1, 2, 3, 4, Ahora)));
            Assert.False(sigue(OrdenHerramienta.Solicitar(1, 2, 3, 4, Ahora)));
            var perdida = OrdenHerramienta.Prestar(1, 2, 3, 4, Ahora);
            perdida.ReportarPerdida("x", 1m);
            Assert.False(sigue(perdida));
        }

        // ---------- Usuario ----------

        private static Usuario Persona() => Usuario.Crear(" Ana ", " Pérez ", " ana@t.mx ", "hash", rolId: 2, areaId: 1, Ahora);

        [Fact]
        public void CrearUsuarioRecortaYObligaACambiarLaContrasena()
        {
            var u = Persona();

            Assert.Equal(("Ana", "Pérez", "ana@t.mx", "hash", 2, 1), (u.Nombre, u.Apellido, u.Correo, u.Contrasena, u.RolId, u.AreaId));
            Assert.True(u.activo);
            Assert.True(u.DebeCambiarContrasena);
            Assert.Equal(Ahora, u.FechaCreacion);
        }

        [Theory]
        [InlineData("", "A", "a@t.mx", "h", 1)]
        [InlineData("A", " ", "a@t.mx", "h", 1)]
        [InlineData("A", "A", "", "h", 1)]
        [InlineData("A", "A", "a@t.mx", "", 1)]
        public void CrearUsuarioIncompletoLanza(string nombre, string apellido, string correo, string hash, int rol)
        {
            Assert.ThrowsAny<ArgumentException>(() => Usuario.Crear(nombre, apellido, correo, hash, rol, null, Ahora));
            Assert.Throws<ArgumentOutOfRangeException>(() => Usuario.Crear("A", "A", "a@t.mx", "h", 0, null, Ahora));
        }

        [Fact]
        public void ActualizarDatosCambiaRolYAreaYValidaLosTextos()
        {
            var u = Persona();

            u.ActualizarDatos("Luis", "Díaz", "luis@t.mx", 5, null);

            Assert.Equal(("Luis", "Díaz", "luis@t.mx", 5, null), (u.Nombre, u.Apellido, u.Correo, u.RolId, u.AreaId));
            Assert.Throws<ArgumentException>(() => u.ActualizarDatos("", "D", "l@t.mx", 5, null));
            Assert.Throws<ArgumentOutOfRangeException>(() => u.ActualizarDatos("L", "D", "l@t.mx", 0, null));
        }

        [Fact]
        public void DesactivarYReactivarSoloSiCambianElEstado()
        {
            var u = Persona();

            u.Desactivar();
            Assert.False(u.activo);
            Assert.Throws<InvalidOperationException>(() => u.Desactivar());
            u.Reactivar();
            Assert.True(u.activo);
            Assert.Throws<InvalidOperationException>(() => u.Reactivar());
        }

        [Fact]
        public void LaContrasenaTemporalYLaDefinitivaYElRehashSeDistinguen()
        {
            var u = Persona();

            Assert.Null(u.ContrasenaCambiadaEn);
            u.CambiarContrasena("nueva", Ahora);
            Assert.Equal(("nueva", false, Ahora), (u.Contrasena, u.DebeCambiarContrasena, u.ContrasenaCambiadaEn));
            u.RestablecerContrasena("temporal", Ahora.AddHours(1));
            Assert.Equal(("temporal", true, Ahora.AddHours(1)), (u.Contrasena, u.DebeCambiarContrasena, u.ContrasenaCambiadaEn));
            u.ActualizarHash("otro-formato");
            Assert.Equal(("otro-formato", true, Ahora.AddHours(1)), (u.Contrasena, u.DebeCambiarContrasena, u.ContrasenaCambiadaEn));
            Assert.Throws<ArgumentException>(() => u.CambiarContrasena(" ", Ahora));
            Assert.Throws<ArgumentException>(() => u.RestablecerContrasena("", Ahora));
            Assert.Throws<ArgumentException>(() => u.ActualizarHash(""));
        }
    }
}
