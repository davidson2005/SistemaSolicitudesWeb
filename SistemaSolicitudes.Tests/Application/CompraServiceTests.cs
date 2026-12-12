using Microsoft.EntityFrameworkCore;
using SistemaSolicitudesApplication.Common;
using SistemaSolicitudesApplication.Common.Interfaces;
using SistemaSolicitudesApplication.Inventario;
using SistemaSolicitudesCore.Entidades.Auditoria;
using SistemaSolicitudesCore.Entidades.Inventario;
using SistemaSolicitudesCore.Entidades.Ordenes;
using SistemaSolicitudesCore.Entidades.Usuarios;
using SistemaSolicitudesInfrastructure.Data;

namespace SistemaSolicitudes.Tests.Application
{
    // Compras recibidas en el almacén: suben existencias y piezas con sus movimientos ligados a la compra
    public class CompraServiceTests
    {
        private const int Admin = 1, Encargado = 2, Perez = 3;
        private const int Orden = 10, OrdenCancelada = 11;
        private static readonly DateTime Hoy = RelojDePrueba.Ahora.Date;

        // Materiales: 1 Cable (existencia 5), 2 Foco (0). Herramientas: Taladro (5 piezas), Martillo (0 piezas),
        // Multímetro con número de serie, Escalera dada de baja
        private static AplicacionDbContext Base(AplicacionDbContext? contexto = null)
        {
            contexto ??= BaseDePrueba.Nueva();
            contexto.Roles.AddRange(new Rol { Id = 1, RolNombre = Rol.SuperAdmin }, new Rol { Id = 2, RolNombre = Rol.JefeEjecutor },
                new Rol { Id = 3, RolNombre = Rol.Tecnico });
            contexto.Usuarios.AddRange(Usuario(Admin, 1), Usuario(Encargado, 2), Usuario(Perez, 3));
            contexto.CondicionesHerramienta.Add(new CondicionHerramienta { Id = 1, Nombre = "Buena" });
            contexto.EstadosHerramienta.AddRange(new EstadoHerramienta { Id = 1, Nombre = Herramienta.EstadoActiva },
                new EstadoHerramienta { Id = 3, Nombre = "Dada de baja" });
            contexto.OrdenesDeTrabajo.AddRange(
                new OrdenDePrueba { Num_control = Orden, TecnicoIdAsignado = Perez, Estado = EstadoOrden.EnProceso },
                new OrdenDePrueba { Num_control = OrdenCancelada, Estado = EstadoOrden.Cancelada });
            contexto.Materiales.AddRange(
                Material.Crear("MAT-1", "Cable", "Metro", 5, 2),
                Material.Crear("MAT-2", "Foco", "Pieza", 0, 2));
            contexto.Herramientas.AddRange(
                NuevaHerramienta("Taladro", null, 5, 1),
                NuevaHerramienta("Martillo", null, 0, 1),
                NuevaHerramienta("Multímetro", "SN-1", 1, 1),
                NuevaHerramienta("Escalera", null, 2, 3));
            contexto.SaveChanges();
            return contexto;
        }

        private static Herramienta NuevaHerramienta(string nombre, string? serie, int piezas, int estadoId) =>
            Herramienta.Crear(nombre, "Marca", serie, piezas, 100m, Hoy.AddYears(-1), 1, estadoId, null, null, RelojDePrueba.Ahora, Admin);

        private static Usuario Usuario(int id, int rolId) => new()
        {
            Id = id, Nombre = "U" + id, Apellido = "A" + id, Correo = $"u{id}@t.mx", Contrasena = "x", RolId = rolId, FechaCreacion = RelojDePrueba.Ahora
        };

        private static CompraService Servicio(AplicacionDbContext c, int id = Encargado, string rol = Rol.JefeEjecutor) =>
            new(c, new RelojDePrueba(), new UsuarioDePrueba(id, rol));

        private static int MaterialId(AplicacionDbContext c, string nombre) => c.Materiales.Single(m => m.Nombre == nombre).Id;
        private static int HerramientaId(AplicacionDbContext c, string nombre) => c.Herramientas.Single(h => h.Nombre_Herramientas == nombre).Cod_Herramientas;

        private static RegistrarCompraDto Datos(AplicacionDbContext c, params PartidaCompraDto[] partidas) => new()
        {
            FechaRecepcion = Hoy,
            Proveedor = "Ferretería López",
            NumeroFactura = "A-1",
            NumeroOrdenCompra = "OC-9",
            NumControl = Orden,
            Partidas = partidas.Length > 0 ? partidas.ToList() : [new PartidaCompraDto { MaterialId = MaterialId(c, "Cable"), Cantidad = 10, CostoUnitario = 12.5m }]
        };

        private static PartidaCompraDto DeMaterial(int id, int cantidad = 1, decimal? costo = null) => new() { MaterialId = id, Cantidad = cantidad, CostoUnitario = costo };
        private static PartidaCompraDto DeHerramienta(int id, int cantidad = 1, decimal? costo = null) => new() { CodHerramientas = id, Cantidad = cantidad, CostoUnitario = costo };

        // ---------- Registrar ----------

        [Fact]
        public async Task RegistrarSumaExistenciasYPiezasYDejaMovimientosLigadosYBitacora()
        {
            var c = Base();
            var cable = MaterialId(c, "Cable");
            var martillo = HerramientaId(c, "Martillo");

            var r = await Servicio(c).RegistrarAsync(Datos(c, DeMaterial(cable, 10, 12.5m), DeHerramienta(martillo, 3)));

            Assert.True(r.Exito, r.Mensaje);
            Assert.Equal(15, c.Materiales.AsNoTracking().Single(m => m.Id == cable).CantidadDisponible);
            Assert.Equal(3, c.Herramientas.AsNoTracking().Single(h => h.Cod_Herramientas == martillo).Cantidad);
            var compra = c.Compras.AsNoTracking().Single();
            var movimientos = c.MovimientosInventario.AsNoTracking().Where(m => m.CompraId == compra.Id).ToList();
            Assert.Equal(2, movimientos.Count);
            Assert.All(movimientos, m => Assert.Equal((TipoMovimiento.Entrada, Encargado), (m.Tipo, m.UsuarioId)));
            Assert.Contains(movimientos, m => m.MaterialId == cable && m.Cantidad == 10);
            Assert.Contains(movimientos, m => m.Cod_Herramientas == martillo && m.Cantidad == 3);
            var registro = Assert.Single(c.Bitacora.AsNoTracking());
            Assert.Equal((EntidadBitacora.Compra, compra.Id.ToString(), AccionBitacora.CompraRegistrada, Encargado),
                (registro.Entidad, registro.Clave, registro.Accion, registro.UsuarioId));
            Assert.Equal("Ferretería López, factura A-1, 2 partida(s)", registro.Detalle);
            var detalle = r.Valor!;
            Assert.Equal((compra.Id, "Ferretería López", "A-1", "OC-9", (int?)Orden, 125m), (detalle.Id, detalle.Proveedor, detalle.NumeroFactura,
                detalle.NumeroOrdenCompra, detalle.NumControl, detalle.Total));
            Assert.Equal("U2 A2", detalle.RegistradaPor);
            var partidaCable = detalle.Partidas.Single(p => p.Tipo == "Material");
            Assert.Equal(("MAT-1", "Cable", "Metro", 10, 12.5m, 125m), (partidaCable.Codigo, partidaCable.Nombre, partidaCable.UnidadOMarca,
                partidaCable.Cantidad, partidaCable.CostoUnitario, partidaCable.Importe));
            var partidaMartillo = detalle.Partidas.Single(p => p.Tipo == "Herramienta");
            Assert.Equal(("Martillo", "Marca", (decimal?)null, (decimal?)null), (partidaMartillo.Nombre, partidaMartillo.UnidadOMarca,
                partidaMartillo.CostoUnitario, partidaMartillo.Importe));
        }

        [Fact]
        public async Task ElAdministradorTambienRegistraYElTecnicoNo()
        {
            var c = Base();

            Assert.True((await Servicio(c, Admin, Rol.SuperAdmin).RegistrarAsync(Datos(c))).Exito);
            Assert.Equal(TipoError.Prohibido, (await Servicio(c, Perez, Rol.Tecnico).RegistrarAsync(Datos(c))).Error);
        }

        [Fact]
        public async Task ValidaElEncabezado()
        {
            var c = Base();
            var servicio = Servicio(c);

            async Task<string?> Con(Action<RegistrarCompraDto> cambio)
            {
                var d = Datos(c);
                cambio(d);
                var r = await servicio.RegistrarAsync(d);
                Assert.Equal(TipoError.Invalido, r.Error);
                return r.Mensaje;
            }

            Assert.Equal("La fecha de recepción no puede ser futura.", await Con(d => d.FechaRecepcion = Hoy.AddDays(1)));
            Assert.Equal("La fecha de recepción no puede ser de hace más de un año.", await Con(d => d.FechaRecepcion = Hoy.AddDays(-366)));
            Assert.Equal("Indica la fecha de recepción.", await Con(d => d.FechaRecepcion = default));
            Assert.Equal("Escribe el proveedor.", await Con(d => d.Proveedor = "  "));
            Assert.Equal("El proveedor no puede pasar de 100 caracteres.", await Con(d => d.Proveedor = new string('a', 101)));
            Assert.Equal("Escribe el número de factura o remisión.", await Con(d => d.NumeroFactura = ""));
            Assert.Equal("La factura no puede pasar de 30 caracteres.", await Con(d => d.NumeroFactura = new string('a', 31)));
            Assert.Equal("La orden de compra no puede pasar de 30 caracteres.", await Con(d => d.NumeroOrdenCompra = new string('a', 31)));
            Assert.Equal("Las observaciones no pueden pasar de 300 caracteres.", await Con(d => d.Observaciones = new string('a', 301)));
            Assert.Equal("La orden de trabajo 99 no existe.", await Con(d => d.NumControl = 99));
            Assert.Equal($"La orden de trabajo {OrdenCancelada} está cancelada.", await Con(d => d.NumControl = OrdenCancelada));
            Assert.Empty(c.Compras);
            // La fecha de hace exactamente un año todavía se acepta
            Assert.True((await servicio.RegistrarAsync(Datos(c).Con(d => d.FechaRecepcion = Hoy.AddDays(-365)))).Exito);
        }

        [Fact]
        public async Task ValidaLasPartidas()
        {
            var c = Base();
            var servicio = Servicio(c);
            var cable = MaterialId(c, "Cable");
            var taladro = HerramientaId(c, "Taladro");

            async Task<string?> Con(params PartidaCompraDto[] partidas)
            {
                var d = Datos(c);
                d.Partidas = partidas.ToList();
                var r = await servicio.RegistrarAsync(d);
                Assert.Equal(TipoError.Invalido, r.Error);
                return r.Mensaje;
            }

            Assert.Equal("Agrega al menos una partida.", await Con());
            Assert.Equal("Una compra lleva como máximo 50 partidas.", await Con(Enumerable.Range(1, 51).Select(i => DeMaterial(i)).ToArray()));
            Assert.Equal("El material MAT-1 Cable se repite: júntalo en una sola partida.", await Con(DeMaterial(cable), DeMaterial(cable, 2)));
            Assert.Equal("Cada partida es de un material o de una herramienta.", await Con(new PartidaCompraDto { Cantidad = 1 }));
            Assert.Equal("Cada partida es de un material o de una herramienta.", await Con(new PartidaCompraDto { MaterialId = cable, CodHerramientas = taladro, Cantidad = 1 }));
            Assert.Equal("El material 99 no existe.", await Con(DeMaterial(99)));
            Assert.Equal("La herramienta 99 no existe.", await Con(DeHerramienta(99)));
            Assert.Equal("La cantidad de cada partida debe estar entre 1 y 1000000.", await Con(DeMaterial(cable, 0)));
            Assert.Equal("La cantidad de cada partida debe estar entre 1 y 1000000.", await Con(DeMaterial(cable, 1_000_001)));
            Assert.Equal("La herramienta Taladro pasaría de 100000 piezas.", await Con(DeHerramienta(taladro, 99_996)));
            Assert.Equal("El costo unitario debe ser mayor a cero.", await Con(DeMaterial(cable, 1, 0m)));
            Assert.Equal("El costo unitario debe ser mayor a cero.", await Con(DeMaterial(cable, 1, -5m)));
            Assert.Equal("El costo unitario no puede tener más de dos decimales ni pasar de 9999999999.99.", await Con(DeMaterial(cable, 1, 1.005m)));
            Assert.Empty(c.Compras);
        }

        [Fact]
        public async Task UnaHerramientaConNumeroDeSerieODadaDeBajaSeRechaza()
        {
            var c = Base();
            var servicio = Servicio(c);

            var conSerie = await servicio.RegistrarAsync(Datos(c, DeHerramienta(HerramientaId(c, "Multímetro"))));
            var deBaja = await servicio.RegistrarAsync(Datos(c, DeHerramienta(HerramientaId(c, "Escalera"))));

            Assert.Equal((TipoError.Invalido, "La herramienta Multímetro tiene número de serie: es una pieza única y se da de alta sola, no por compra."),
                (conSerie.Error, conSerie.Mensaje));
            Assert.Equal((TipoError.Invalido, "La herramienta Escalera está dada de baja: no recibe piezas."), (deBaja.Error, deBaja.Mensaje));
        }

        [Fact]
        public async Task UnaPartidaInvalidaNoAplicaNinguna()
        {
            var c = Base();
            var cable = MaterialId(c, "Cable");
            var movimientosAntes = c.MovimientosInventario.Count();

            var r = await Servicio(c).RegistrarAsync(Datos(c, DeMaterial(cable, 10), DeHerramienta(HerramientaId(c, "Escalera"), 1)));

            Assert.Equal(TipoError.Invalido, r.Error);
            Assert.Equal(5, c.Materiales.AsNoTracking().Single(m => m.Id == cable).CantidadDisponible);
            Assert.Equal(movimientosAntes, c.MovimientosInventario.Count());
            Assert.Empty(c.Compras);
            Assert.Empty(c.Bitacora);
        }

        [Fact]
        public async Task LaMismaFacturaDelMismoProveedorEsConflicto()
        {
            var c = Base();
            var servicio = Servicio(c);
            var primera = (await servicio.RegistrarAsync(Datos(c))).Valor!;

            var d = Datos(c);
            d.Proveedor = " FERRETERÍA LÓPEZ ";
            d.NumeroFactura = " a-1 ";
            var repetida = await servicio.RegistrarAsync(d);

            Assert.Equal((TipoError.Conflicto, $"Esa factura de ese proveedor ya está registrada (compra {primera.Id})."), (repetida.Error, repetida.Mensaje));
            Assert.Single(c.Compras);
            // Otra factura del mismo proveedor sí entra
            Assert.True((await servicio.RegistrarAsync(Datos(c).Con(x => x.NumeroFactura = "A-2"))).Exito);
        }

        [Fact]
        public async Task ElChoqueDelIndiceUnicoTambienEsConflicto()
        {
            var c = (ContextoQueFalla)Base(new ContextoQueFalla(BaseDePrueba.Opciones()));
            c.Falla = new LlaveDuplicadaException("IX_Compras_Proveedor_NumeroFactura", new Exception());

            var r = await Servicio(c).RegistrarAsync(Datos(c));

            Assert.Equal((TipoError.Conflicto, "Esa factura de ese proveedor ya está registrada."), (r.Error, r.Mensaje));
        }

        [Fact]
        public async Task UnConflictoDeConcurrenciaNoGuardaNada()
        {
            var c = (ContextoQueFalla)Base(new ContextoQueFalla(BaseDePrueba.Opciones()));
            c.Falla = new DbUpdateConcurrencyException("Version");

            var r = await Servicio(c).RegistrarAsync(Datos(c));

            Assert.Equal((TipoError.Conflicto, "Otra persona cambió el inventario al mismo tiempo. Vuelve a registrar la compra."), (r.Error, r.Mensaje));
            Assert.Empty(c.Compras.AsNoTracking());
            Assert.Equal(5, c.Materiales.AsNoTracking().Single(m => m.Nombre == "Cable").CantidadDisponible);
        }
        // Si SQL Server elige la compra como víctima de un interbloqueo (por ejemplo, contra un ajuste de piezas), no es un 500
        [Fact]
        public async Task UnInterbloqueoEsConflicto()
        {
            var c = (ContextoQueFalla)Base(new ContextoQueFalla(BaseDePrueba.Opciones()));
            c.Falla = new InterbloqueoException("1205", new Exception());

            var r = await Servicio(c).RegistrarAsync(Datos(c));

            Assert.Equal((TipoError.Conflicto, "Otra operación está usando el inventario. Vuelve a registrar la compra."), (r.Error, r.Mensaje));
        }

        // El mismo tope de existencia que la entrada suelta: si no, después ninguna entrada de ese material se podría registrar
        [Fact]
        public async Task UnMaterialQuePasariaDelTopeDeExistenciaSeRechaza()
        {
            var c = Base();
            var cable = MaterialId(c, "Cable");   // existencia 5

            var r = await Servicio(c).RegistrarAsync(Datos(c, DeMaterial(cable, 999_996)));

            Assert.Equal((TipoError.Invalido, "El material MAT-1 Cable pasaría de 1000000 de existencia."), (r.Error, r.Mensaje));
            Assert.True((await Servicio(c).RegistrarAsync(Datos(c, DeMaterial(cable, 999_995)))).Exito);
        }

        [Fact]
        public async Task UnaPartidaNulaEsInvalidaNoUnError()
        {
            var c = Base();
            var d = Datos(c);
            d.Partidas = [null!];

            var r = await Servicio(c).RegistrarAsync(d);

            Assert.Equal((TipoError.Invalido, "Cada partida es de un material o de una herramienta."), (r.Error, r.Mensaje));
        }

        // ---------- Consultar ----------

        // Tres compras: A-1 de Ferretería López hace 10 días, B-7 de Eléctrica del Sur hace 3 (OC-55) y A-2 de López hoy
        private static async Task<AplicacionDbContext> ConTresCompras()
        {
            var c = Base();
            var servicio = Servicio(c);
            await servicio.RegistrarAsync(Datos(c).Con(d => { d.FechaRecepcion = Hoy.AddDays(-10); d.NumeroOrdenCompra = null; }));
            await servicio.RegistrarAsync(Datos(c).Con(d => { d.FechaRecepcion = Hoy.AddDays(-3); d.Proveedor = "Eléctrica del Sur"; d.NumeroFactura = "B-7"; d.NumeroOrdenCompra = "OC-55"; }));
            await servicio.RegistrarAsync(Datos(c).Con(d => { d.NumeroFactura = "A-2"; d.NumeroOrdenCompra = null; }));
            return c;
        }

        private static async Task<string[]> Facturas(CompraService servicio, FiltroCompras filtro) =>
            (await servicio.ListarAsync(filtro)).Valor!.Datos.Select(x => x.NumeroFactura).ToArray();

        [Fact]
        public async Task ListarFiltraPorFechasYTextoYOrdenaDeLaMasReciente()
        {
            var c = await ConTresCompras();
            var servicio = Servicio(c);

            Assert.Equal(new[] { "A-2", "B-7", "A-1" }, await Facturas(servicio, new FiltroCompras()));
            Assert.Equal(new[] { "A-2", "B-7" }, await Facturas(servicio, new FiltroCompras { Desde = Hoy.AddDays(-5) }));
            Assert.Equal(new[] { "B-7", "A-1" }, await Facturas(servicio, new FiltroCompras { Hasta = Hoy.AddDays(-1) }));
            Assert.Equal(new[] { "A-2", "A-1" }, await Facturas(servicio, new FiltroCompras { Texto = " lópez " }));
            Assert.Equal(new[] { "B-7" }, await Facturas(servicio, new FiltroCompras { Texto = "b-7" }));
            Assert.Equal(new[] { "B-7" }, await Facturas(servicio, new FiltroCompras { Texto = "OC-55" }));

            var fila = (await servicio.ListarAsync(new FiltroCompras { Texto = "B-7" })).Valor!.Datos.Single();
            Assert.Equal(("Eléctrica del Sur", "OC-55", (int?)Orden, 1, 125m), (fila.Proveedor, fila.NumeroOrdenCompra, fila.NumControl, fila.Partidas, fila.Total));
        }

        [Fact]
        public async Task ListarPagina()
        {
            var c = await ConTresCompras();
            var servicio = Servicio(c);

            var pagina = (await servicio.ListarAsync(new FiltroCompras { Pagina = 2, TamanoPagina = 2 })).Valor!;
            Assert.Equal((2, 2, 3), (pagina.Pagina, pagina.TamanoPagina, pagina.Total));
            Assert.Equal(new[] { "A-1" }, pagina.Datos.Select(x => x.NumeroFactura).ToArray());
            // Fuera de rango: el tamaño vuelve al predeterminado y la página se queda en la última
            var fuera = (await servicio.ListarAsync(new FiltroCompras { Pagina = 9, TamanoPagina = 500 })).Valor!;
            Assert.Equal((1, 10), (fuera.Pagina, fuera.TamanoPagina));
        }

        [Fact]
        public async Task ListarConDesdeDespuesDeHastaEsInvalido()
        {
            var c = Base();

            Assert.Equal(TipoError.Invalido, (await Servicio(c).ListarAsync(new FiltroCompras { Desde = Hoy, Hasta = Hoy.AddDays(-1) })).Error);
        }

        [Fact]
        public async Task ObtenerTraeLasPartidasConSuArticuloEImporte()
        {
            var c = Base();
            var registrada = (await Servicio(c).RegistrarAsync(Datos(c, DeMaterial(MaterialId(c, "Foco"), 4, 30m), DeHerramienta(HerramientaId(c, "Taladro"), 2, 900m)))).Valor!;

            var detalle = (await Servicio(c, Admin, Rol.SuperAdmin).ObtenerAsync(registrada.Id)).Valor!;

            Assert.Equal(1920m, detalle.Total);
            Assert.Equal(new[] { ("Material", "Foco", 120m), ("Herramienta", "Taladro", 1800m) },
                detalle.Partidas.Select(p => (p.Tipo, p.Nombre, p.Importe!.Value)).ToArray());
        }

        [Fact]
        public async Task ObtenerUnaQueNoExisteEsNoEncontrado()
        {
            Assert.Equal(TipoError.NoEncontrado, (await Servicio(Base()).ObtenerAsync(99)).Error);
        }

        [Fact]
        public async Task ElTecnicoNoConsultaCompras()
        {
            var c = await ConTresCompras();
            var servicio = Servicio(c, Perez, Rol.Tecnico);

            Assert.Equal(TipoError.Prohibido, (await servicio.ListarAsync(new FiltroCompras())).Error);
            Assert.Equal(TipoError.Prohibido, (await servicio.ObtenerAsync(c.Compras.First().Id)).Error);
        }
    }

    internal static class RegistrarCompraDtoExtensiones
    {
        public static RegistrarCompraDto Con(this RegistrarCompraDto d, Action<RegistrarCompraDto> cambio)
        {
            cambio(d);
            return d;
        }
    }
}
