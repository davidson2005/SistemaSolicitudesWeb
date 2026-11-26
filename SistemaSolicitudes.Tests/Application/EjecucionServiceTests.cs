using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using SistemaSolicitudesApplication.Common;
using SistemaSolicitudesApplication.Common.Interfaces;
using SistemaSolicitudesApplication.Ordenes;
using SistemaSolicitudesCore.Entidades.Auditoria;
using SistemaSolicitudesCore.Entidades.Inventario;
using SistemaSolicitudesCore.Entidades.Ordenes;
using SistemaSolicitudesCore.Entidades.Usuarios;
using SistemaSolicitudesInfrastructure.Data;

namespace SistemaSolicitudes.Tests.Application
{
    public class EjecucionServiceTests
    {
        private const int TecnicoId = 5;
        private const int OtroTecnicoId = 6;
        private const int NumControl = 1;
        private static readonly DateTime Ahora = new(2026, 11, 25, 10, 30, 0);

        private sealed class UsuarioFalso(int? id, string? rol) : IUsuarioActual
        {
            public int? Id { get; } = id;
            public string? Rol { get; } = rol;
        }

        // Reloj fijo en UTC para que la fecha de la bitácora sea exacta
        private sealed class RelojFijo : TimeProvider
        {
            public override DateTimeOffset GetUtcNow() => new(Ahora, TimeSpan.Zero);
            public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
        }

        private static AplicacionDbContext NuevoContexto() =>
            new(new DbContextOptionsBuilder<AplicacionDbContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString())
                .Options);

        // Una orden interna del TecnicoId en el estado pedido, y un servicio que actúa como el usuario dado
        private static (EjecucionService Servicio, AplicacionDbContext Contexto) Preparar(
            EstadoOrden estado, int? usuarioId = TecnicoId, string? rol = Rol.Tecnico, int? tecnicoAsignado = TecnicoId,
            TipoEjecucion ejecucion = TipoEjecucion.Interno)
        {
            var contexto = NuevoContexto();
            contexto.OrdenesDeTrabajo.Add(new OrdenDePrueba
            {
                Num_control = NumControl,
                Folio_Solicitud = "SOL-26-001",
                TipoServicioId = 1,
                TecnicoIdAsignado = tecnicoAsignado,
                Ejecucion = ejecucion,
                FechaRealizacion = Ahora,
                TrabajoARealizar = "Reparar la puerta",
                Estado = estado
            });
            contexto.SaveChanges();
            var servicio = new EjecucionService(contexto, new RelojFijo(), new UsuarioFalso(usuarioId, rol),
                NullLogger<EjecucionService>.Instance);
            return (servicio, contexto);
        }

        private static OrdenDeTrabajo Orden(AplicacionDbContext contexto) =>
            contexto.OrdenesDeTrabajo.AsNoTracking().Single(o => o.Num_control == NumControl);

        // ---------- Pausar ----------

        [Fact]
        public async Task PausarPasaEnProcesoAEnPausaYRegistraElMotivo()
        {
            var (servicio, contexto) = Preparar(EstadoOrden.EnProceso);

            var resultado = await servicio.PausarAsync(NumControl, "  Falta la bisagra  ");

            Assert.True(resultado.Exito);
            Assert.Equal(EstadoOrden.EnPausa, Orden(contexto).Estado);
            var registro = Assert.Single(contexto.Bitacora);
            Assert.Equal(AccionBitacora.ReparacionPausada, registro.Accion);
            Assert.Equal("Falta la bisagra", registro.Detalle);
            Assert.Equal(TecnicoId, registro.UsuarioId);
            Assert.Equal(Ahora, registro.Fecha);
            Assert.Equal(EntidadBitacora.Orden, registro.Entidad);
            Assert.Equal("1", registro.Clave);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("     ")]
        public async Task PausarSinMotivoEsInvalidoYNoTocaLaOrden(string? motivo)
        {
            var (servicio, contexto) = Preparar(EstadoOrden.EnProceso);

            var resultado = await servicio.PausarAsync(NumControl, motivo);

            Assert.Equal(TipoError.Invalido, resultado.Error);
            Assert.Equal(EstadoOrden.EnProceso, Orden(contexto).Estado);
            Assert.Empty(contexto.Bitacora);
        }

        [Fact]
        public async Task PausarAceptaMotivoDe500PeroNoDe501()
        {
            var (servicio, contexto) = Preparar(EstadoOrden.EnProceso);

            var largo = await servicio.PausarAsync(NumControl, new string('a', 501));
            Assert.Equal(TipoError.Invalido, largo.Error);
            Assert.Equal(EstadoOrden.EnProceso, Orden(contexto).Estado);

            // Los espacios de los extremos no cuentan: se mide ya recortado
            var justo = await servicio.PausarAsync(NumControl, " " + new string('a', 500) + " ");
            Assert.True(justo.Exito);
        }

        [Theory]
        [InlineData(EstadoOrden.PorAsignar)]
        [InlineData(EstadoOrden.Asignada)]
        [InlineData(EstadoOrden.EnDiagnostico)]
        [InlineData(EstadoOrden.EnPausa)]
        [InlineData(EstadoOrden.FinalizadaTecnico)]
        public async Task PausarFueraDeEnProcesoEsConflicto(EstadoOrden estado)
        {
            var (servicio, contexto) = Preparar(estado);

            var resultado = await servicio.PausarAsync(NumControl, "Motivo");

            Assert.Equal(TipoError.Conflicto, resultado.Error);
            Assert.Equal(estado, Orden(contexto).Estado);
            Assert.Empty(contexto.Bitacora);
        }

        // ---------- Reanudar ----------

        [Fact]
        public async Task ReanudarPasaEnPausaAEnProcesoYRegistra()
        {
            var (servicio, contexto) = Preparar(EstadoOrden.EnPausa);

            var resultado = await servicio.ReanudarAsync(NumControl);

            Assert.True(resultado.Exito);
            Assert.Equal(EstadoOrden.EnProceso, Orden(contexto).Estado);
            var registro = Assert.Single(contexto.Bitacora);
            Assert.Equal(AccionBitacora.ReparacionReanudada, registro.Accion);
            Assert.Null(registro.Detalle);
            Assert.Equal(TecnicoId, registro.UsuarioId);
        }

        [Theory]
        [InlineData(EstadoOrden.EnProceso)]
        [InlineData(EstadoOrden.EnDiagnostico)]
        [InlineData(EstadoOrden.FinalizadaTecnico)]
        public async Task ReanudarFueraDeEnPausaEsConflicto(EstadoOrden estado)
        {
            var (servicio, contexto) = Preparar(estado);

            var resultado = await servicio.ReanudarAsync(NumControl);

            Assert.Equal(TipoError.Conflicto, resultado.Error);
            Assert.Equal(estado, Orden(contexto).Estado);
            Assert.Empty(contexto.Bitacora);
        }

        // ---------- Finalizar ----------

        [Fact]
        public async Task FinalizarGuardaElInformeYPasaAFinalizadaTecnico()
        {
            var (servicio, contexto) = Preparar(EstadoOrden.EnProceso);

            var resultado = await servicio.FinalizarAsync(NumControl, "  Se cambió la bisagra y se ajustó la puerta  ");

            Assert.True(resultado.Exito);
            var orden = Orden(contexto);
            Assert.Equal(EstadoOrden.FinalizadaTecnico, orden.Estado);
            Assert.Equal("Se cambió la bisagra y se ajustó la puerta", orden.TrabajoRealizado);
            var registro = Assert.Single(contexto.Bitacora);
            Assert.Equal(AccionBitacora.TrabajoFinalizado, registro.Accion);
            // El informe puede medir 1000 y Detalle solo 500: no se copia a la bitácora
            Assert.Null(registro.Detalle);
        }

        [Fact]
        public async Task FinalizarAceptaInformeDe1000PeroNoDe1001()
        {
            var (servicio, contexto) = Preparar(EstadoOrden.EnProceso);

            var largo = await servicio.FinalizarAsync(NumControl, new string('a', 1001));
            Assert.Equal(TipoError.Invalido, largo.Error);
            Assert.Equal(EstadoOrden.EnProceso, Orden(contexto).Estado);
            Assert.Null(Orden(contexto).TrabajoRealizado);

            var justo = await servicio.FinalizarAsync(NumControl, new string('a', 1000));
            Assert.True(justo.Exito);
            Assert.Equal(1000, Orden(contexto).TrabajoRealizado!.Length);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        public async Task FinalizarSinInformeEsInvalidoYNoTocaLaOrden(string? informe)
        {
            var (servicio, contexto) = Preparar(EstadoOrden.EnProceso);

            var resultado = await servicio.FinalizarAsync(NumControl, informe);

            Assert.Equal(TipoError.Invalido, resultado.Error);
            Assert.Equal(EstadoOrden.EnProceso, Orden(contexto).Estado);
            Assert.Empty(contexto.Bitacora);
        }

        [Fact]
        public async Task FinalizarEnPausaEsConflictoYPideReanudarPrimero()
        {
            var (servicio, contexto) = Preparar(EstadoOrden.EnPausa);

            var resultado = await servicio.FinalizarAsync(NumControl, "Terminado");

            Assert.Equal(TipoError.Conflicto, resultado.Error);
            Assert.Contains("reanúdala primero", resultado.Mensaje);
            Assert.Equal(EstadoOrden.EnPausa, Orden(contexto).Estado);
            Assert.Null(Orden(contexto).TrabajoRealizado);
            Assert.Empty(contexto.Bitacora);
        }

        [Theory]
        [InlineData(EstadoOrden.Asignada)]
        [InlineData(EstadoOrden.EnDiagnostico)]
        public async Task FinalizarSinHaberEntradoAEnProcesoEsConflicto(EstadoOrden estado)
        {
            var (servicio, contexto) = Preparar(estado);

            var resultado = await servicio.FinalizarAsync(NumControl, "Terminado");

            Assert.Equal(TipoError.Conflicto, resultado.Error);
            Assert.Equal(estado, Orden(contexto).Estado);
        }

        // ---------- Quién puede ----------

        [Fact]
        public async Task OtroTecnicoNoEncuentraLaOrdenYNoLaCambia()
        {
            var (servicio, contexto) = Preparar(EstadoOrden.EnProceso, usuarioId: OtroTecnicoId);

            var pausa = await servicio.PausarAsync(NumControl, "Motivo");
            var final = await servicio.FinalizarAsync(NumControl, "Terminado");

            // Mismo resultado que una orden que no existe: no se revela que la orden es de otro técnico
            Assert.Equal(TipoError.NoEncontrado, pausa.Error);
            Assert.Equal(TipoError.NoEncontrado, final.Error);
            Assert.Equal(EstadoOrden.EnProceso, Orden(contexto).Estado);
            Assert.Empty(contexto.Bitacora);
        }

        [Fact]
        public async Task UnaOrdenSinTecnicoNoSeEncuentra()
        {
            var (servicio, contexto) = Preparar(EstadoOrden.EnProceso, tecnicoAsignado: null);

            var resultado = await servicio.PausarAsync(NumControl, "Motivo");

            Assert.Equal(TipoError.NoEncontrado, resultado.Error);
            Assert.Equal(EstadoOrden.EnProceso, Orden(contexto).Estado);
        }

        [Theory]
        [InlineData(Rol.JefeEjecutor)]
        [InlineData(Rol.SuperAdmin)]
        [InlineData(Rol.Solicitante)]
        public async Task SoloElTecnicoPuedeEjecutarLasAcciones(string rol)
        {
            var (servicio, contexto) = Preparar(EstadoOrden.EnProceso, rol: rol);

            Assert.Equal(TipoError.Prohibido, (await servicio.PausarAsync(NumControl, "Motivo")).Error);
            Assert.Equal(TipoError.Prohibido, (await servicio.ReanudarAsync(NumControl)).Error);
            Assert.Equal(TipoError.Prohibido, (await servicio.FinalizarAsync(NumControl, "Terminado")).Error);
            Assert.Equal(EstadoOrden.EnProceso, Orden(contexto).Estado);
            Assert.Empty(contexto.Bitacora);
        }

        [Fact]
        public async Task SinIdEnLaSesionPideIniciarSesionDeNuevo()
        {
            var (servicio, contexto) = Preparar(EstadoOrden.EnProceso, usuarioId: null);

            var resultado = await servicio.PausarAsync(NumControl, "Motivo");

            Assert.Equal(TipoError.NoAutorizado, resultado.Error);
            Assert.Equal(EstadoOrden.EnProceso, Orden(contexto).Estado);
        }

        [Fact]
        public async Task UnaOrdenInexistenteEsNoEncontrada()
        {
            var (servicio, _) = Preparar(EstadoOrden.EnProceso);

            var resultado = await servicio.ReanudarAsync(999);

            Assert.Equal(TipoError.NoEncontrado, resultado.Error);
        }

        // ---------- Órdenes externas: las ejecuta el jefe ejecutor ----------

        [Theory]
        [InlineData(Rol.JefeEjecutor)]
        [InlineData(Rol.SuperAdmin)]
        public async Task UnaOrdenExternaLaEjecutaElJefeEjecutor(string rol)
        {
            var (servicio, contexto) = Preparar(EstadoOrden.EnProceso, usuarioId: 20, rol: rol, tecnicoAsignado: null,
                ejecucion: TipoEjecucion.Externo);

            Assert.True((await servicio.PausarAsync(NumControl, "El proveedor espera el repuesto")).Exito);
            Assert.True((await servicio.ReanudarAsync(NumControl)).Exito);
            Assert.True((await servicio.FinalizarAsync(NumControl, "El proveedor entregó y se revisó")).Exito);

            Assert.Equal(EstadoOrden.FinalizadaTecnico, Orden(contexto).Estado);
            Assert.All(contexto.Bitacora, r => Assert.Equal(20, r.UsuarioId));
            Assert.Equal(3, contexto.Bitacora.Count());
        }

        [Fact]
        public async Task UnTecnicoNoEjecutaUnaOrdenExterna()
        {
            var (servicio, contexto) = Preparar(EstadoOrden.EnProceso, ejecucion: TipoEjecucion.Externo);

            Assert.Equal(TipoError.Prohibido, (await servicio.PausarAsync(NumControl, "Motivo")).Error);
            Assert.Equal(TipoError.Prohibido, (await servicio.FinalizarAsync(NumControl, "Terminado")).Error);
            Assert.Equal(EstadoOrden.EnProceso, Orden(contexto).Estado);
            Assert.Empty(contexto.Bitacora);
        }

        [Fact]
        public async Task UnaOrdenExternaNoDescuentaMaterialDelAlmacen()
        {
            var (servicio, contexto) = Preparar(EstadoOrden.EnProceso, usuarioId: 20, rol: Rol.JefeEjecutor, tecnicoAsignado: null,
                ejecucion: TipoEjecucion.Externo);
            AgregarMaterial(contexto, 10, 5);

            var resultado = await servicio.FinalizarAsync(NumControl, "Terminado", [new MaterialUsadoDto { MaterialId = 10, Cantidad = 1 }]);

            Assert.Equal(TipoError.Invalido, resultado.Error);
            Assert.Equal(EstadoOrden.EnProceso, Orden(contexto).Estado);
            Assert.Equal(5, Stock(contexto, 10));
        }

        [Fact]
        public async Task UnJefeNoEjecutaUnaOrdenInternaAunqueLaVea()
        {
            var (servicio, contexto) = Preparar(EstadoOrden.EnProceso, usuarioId: 20, rol: Rol.JefeEjecutor);

            Assert.Equal(TipoError.Prohibido, (await servicio.PausarAsync(NumControl, "Motivo")).Error);
            Assert.Equal(EstadoOrden.EnProceso, Orden(contexto).Estado);
        }

        // ---------- Material gastado: se descuenta del almacén al finalizar ----------

        private static void AgregarMaterial(AplicacionDbContext contexto, int id, int disponible)
        {
            contexto.Materiales.Add(new MaterialDePrueba
            {
                Id = id, Codigo = $"MAT-{id}", Nombre = "Bisagra", UnidadMedida = "Pieza", CantidadDisponible = disponible
            });
            contexto.SaveChanges();
        }

        private static int Stock(AplicacionDbContext contexto, int id) =>
            contexto.Materiales.AsNoTracking().Single(m => m.Id == id).CantidadDisponible;

        [Fact]
        public async Task FinalizarDescuentaElMaterialYRegistraLaSalida()
        {
            var (servicio, contexto) = Preparar(EstadoOrden.EnProceso);
            AgregarMaterial(contexto, 10, 5);

            var resultado = await servicio.FinalizarAsync(NumControl, "Se cambió la bisagra",
                [new MaterialUsadoDto { MaterialId = 10, Cantidad = 2 }]);

            Assert.True(resultado.Exito, resultado.Mensaje);
            Assert.Equal(3, Stock(contexto, 10));
            var linea = Assert.Single(contexto.OrdenMateriales);
            Assert.Equal((NumControl, 10, 2), (linea.Num_Control, linea.MaterialId, linea.Cantidad_Utilizada));
            var salida = Assert.Single(contexto.MovimientosInventario);
            Assert.Equal(TipoMovimiento.Salida, salida.Tipo);
            Assert.Equal((10, 2, TecnicoId, Ahora), (salida.MaterialId, salida.Cantidad, salida.UsuarioId, salida.Fecha));
            Assert.Equal("1 material(es) descontado(s) del almacén.", Assert.Single(contexto.Bitacora).Detalle);
        }

        [Fact]
        public async Task SinStockSuficienteNoSeFinalizaNiSeDescuentaNada()
        {
            var (servicio, contexto) = Preparar(EstadoOrden.EnProceso);
            AgregarMaterial(contexto, 10, 5);
            AgregarMaterial(contexto, 11, 1);

            // La primera línea alcanza; la segunda no: ninguna se aplica
            var resultado = await servicio.FinalizarAsync(NumControl, "Terminado",
                [new MaterialUsadoDto { MaterialId = 10, Cantidad = 2 }, new MaterialUsadoDto { MaterialId = 11, Cantidad = 2 }]);

            Assert.Equal(TipoError.Conflicto, resultado.Error);
            Assert.Contains("No hay suficiente", resultado.Mensaje);
            Assert.Equal(5, Stock(contexto, 10));
            Assert.Equal(1, Stock(contexto, 11));
            Assert.Equal(EstadoOrden.EnProceso, Orden(contexto).Estado);
            Assert.Null(Orden(contexto).TrabajoRealizado);
            Assert.Empty(contexto.MovimientosInventario);
            Assert.Empty(contexto.OrdenMateriales);
            Assert.Empty(contexto.Bitacora);
        }

        [Fact]
        public async Task UnMaterialQueNoExisteEsInvalido()
        {
            var (servicio, contexto) = Preparar(EstadoOrden.EnProceso);

            var resultado = await servicio.FinalizarAsync(NumControl, "Terminado", [new MaterialUsadoDto { MaterialId = 99, Cantidad = 1 }]);

            Assert.Equal(TipoError.Invalido, resultado.Error);
            Assert.Equal(EstadoOrden.EnProceso, Orden(contexto).Estado);
        }

        [Theory]
        [InlineData(0)]
        [InlineData(-3)]
        public async Task UnaCantidadNoPositivaEsInvalida(int cantidad)
        {
            var (servicio, contexto) = Preparar(EstadoOrden.EnProceso);
            AgregarMaterial(contexto, 10, 5);

            var resultado = await servicio.FinalizarAsync(NumControl, "Terminado", [new MaterialUsadoDto { MaterialId = 10, Cantidad = cantidad }]);

            Assert.Equal(TipoError.Invalido, resultado.Error);
            Assert.Equal(5, Stock(contexto, 10));
            Assert.Equal(EstadoOrden.EnProceso, Orden(contexto).Estado);
        }

        [Fact]
        public async Task NoSePuedeRepetirElMismoMaterialNiPasarDe30Lineas()
        {
            var (servicio, contexto) = Preparar(EstadoOrden.EnProceso);
            AgregarMaterial(contexto, 10, 50);

            var repetido = await servicio.FinalizarAsync(NumControl, "Terminado",
                [new MaterialUsadoDto { MaterialId = 10, Cantidad = 1 }, new MaterialUsadoDto { MaterialId = 10, Cantidad = 1 }]);
            var muchos = await servicio.FinalizarAsync(NumControl, "Terminado",
                Enumerable.Range(1, 31).Select(i => new MaterialUsadoDto { MaterialId = i, Cantidad = 1 }).ToList());

            Assert.Equal(TipoError.Invalido, repetido.Error);
            Assert.Equal(TipoError.Invalido, muchos.Error);
            Assert.Equal(50, Stock(contexto, 10));
            Assert.Equal(EstadoOrden.EnProceso, Orden(contexto).Estado);
        }

        [Fact]
        public async Task SiLaOrdenYaTeniaLaLineaDelMaterialSeSumaEnVezDeChocar()
        {
            var (servicio, contexto) = Preparar(EstadoOrden.EnProceso);
            AgregarMaterial(contexto, 10, 5);
            contexto.OrdenMateriales.Add(new OrdenMaterialDePrueba { Num_Control = NumControl, MaterialId = 10, Cantidad_Utilizada = 1 });
            contexto.SaveChanges();

            var resultado = await servicio.FinalizarAsync(NumControl, "Terminado", [new MaterialUsadoDto { MaterialId = 10, Cantidad = 2 }]);

            Assert.True(resultado.Exito, resultado.Mensaje);
            Assert.Equal(3, Assert.Single(contexto.OrdenMateriales).Cantidad_Utilizada);
            Assert.Equal(3, Stock(contexto, 10));
        }

        [Fact]
        public async Task FinalizarSinMaterialesNoTocaElAlmacen()
        {
            var (servicio, contexto) = Preparar(EstadoOrden.EnProceso);
            AgregarMaterial(contexto, 10, 5);

            Assert.True((await servicio.FinalizarAsync(NumControl, "Terminado", null)).Exito);

            Assert.Equal(5, Stock(contexto, 10));
            Assert.Empty(contexto.MovimientosInventario);
            Assert.Null(Assert.Single(contexto.Bitacora).Detalle);
        }

        // ---------- Recorrido completo ----------

        [Fact]
        public async Task PausarReanudarYFinalizarDejanTresRegistrosEnOrden()
        {
            var (servicio, contexto) = Preparar(EstadoOrden.EnProceso);

            Assert.True((await servicio.PausarAsync(NumControl, "Falta material")).Exito);
            Assert.True((await servicio.ReanudarAsync(NumControl)).Exito);
            Assert.True((await servicio.FinalizarAsync(NumControl, "Terminado")).Exito);

            Assert.Equal(EstadoOrden.FinalizadaTecnico, Orden(contexto).Estado);
            Assert.Equal(
                [AccionBitacora.ReparacionPausada, AccionBitacora.ReparacionReanudada, AccionBitacora.TrabajoFinalizado],
                contexto.Bitacora.OrderBy(r => r.Id).Select(r => r.Accion).ToArray());
        }
    }
}
