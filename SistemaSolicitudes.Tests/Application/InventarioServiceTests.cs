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
    // Herramientas, materiales y préstamos (RF-005, RF-006, RF-012, RF-013, RF-024)
    public class InventarioServiceTests
    {
        private const int Admin = 1, Encargado = 2, Perez = 3, Torres = 4, Ana = 5;
        private const int Orden = 10, OrdenCerrada = 11, OrdenExterna = 12;

        private static (AplicacionDbContext Contexto, Herramienta Taladro) Escenario()
        {
            var contexto = BaseDePrueba.Nueva();
            contexto.Roles.AddRange(new Rol { Id = 1, RolNombre = Rol.SuperAdmin }, new Rol { Id = 2, RolNombre = Rol.JefeEjecutor },
                new Rol { Id = 3, RolNombre = Rol.Tecnico }, new Rol { Id = 4, RolNombre = Rol.Solicitante });
            contexto.Usuarios.AddRange(
                Usuario(Admin, 1), Usuario(Encargado, 2), Usuario(Perez, 3), Usuario(Torres, 3), Usuario(Ana, 4));
            contexto.CondicionesHerramienta.AddRange(new CondicionHerramienta { Id = 1, Nombre = "Buena" }, new CondicionHerramienta { Id = 2, Nombre = "Dañada" });
            contexto.EstadosHerramienta.AddRange(new EstadoHerramienta { Id = 1, Nombre = Herramienta.EstadoActiva },
                new EstadoHerramienta { Id = 2, Nombre = "En reparación" }, new EstadoHerramienta { Id = 3, Nombre = "Dada de baja" });
            contexto.Categorias.Add(new SistemaSolicitudesCore.Entidades.Catalogos.Categoria { Id = 1, Nombre = "Eléctricas" });
            contexto.OrdenesDeTrabajo.AddRange(
                new OrdenDePrueba { Num_control = Orden, TecnicoIdAsignado = Perez, Estado = EstadoOrden.EnProceso },
                new OrdenDePrueba { Num_control = OrdenCerrada, TecnicoIdAsignado = Perez, Estado = EstadoOrden.Cerrada },
                new OrdenDePrueba { Num_control = OrdenExterna, Ejecucion = TipoEjecucion.Externo, Estado = EstadoOrden.EnProceso, ProveedorExterno = "Proveedor" });
            var taladro = Herramienta.Crear("Taladro", "DeWalt", null, 5, 850m, RelojDePrueba.Ahora.AddYears(-1), 1, 1, null, null, RelojDePrueba.Ahora, Admin);
            contexto.Herramientas.Add(taladro);
            contexto.SaveChanges();
            return (contexto, taladro);
        }

        private static Usuario Usuario(int id, int rolId) => new()
        {
            Id = id, Nombre = "U" + id, Apellido = "A" + id, Correo = $"u{id}@t.mx", Contrasena = "x", RolId = rolId, FechaCreacion = RelojDePrueba.Ahora
        };

        private static IUsuarioActual Como(int? id, string? rol) => new UsuarioDePrueba(id, rol);
        private static IUsuarioActual ComoAdmin() => Como(Admin, Rol.SuperAdmin);
        private static IUsuarioActual ComoEncargado() => Como(Encargado, Rol.JefeEjecutor);
        private static IUsuarioActual ComoPerez() => Como(Perez, Rol.Tecnico);

        private static HerramientaService Herramientas(AplicacionDbContext c, IUsuarioActual u) => new(c, new RelojDePrueba(), u);
        private static MaterialService Materiales(AplicacionDbContext c, IUsuarioActual u) => new(c, new RelojDePrueba(), u);
        private static PrestamoService Prestamos(AplicacionDbContext c, IUsuarioActual u) => new(c, new RelojDePrueba(), u);

        private static CrearHerramientaDto NuevaHerramienta() => new()
        {
            Nombre = "Llave", Marca = "Truper", Cantidad = 3, ValorReposicion = 150m, FechaAdquisicion = RelojDePrueba.Ahora.Date, CondicionId = 1, EstadoId = 1
        };

        // ---------- Acceso ----------

        [Fact]
        public async Task SoloAdministradorEncargadoYTecnicoConsultanElInventario()
        {
            var (contexto, _) = Escenario();

            Assert.True((await Herramientas(contexto, ComoPerez()).ListarAsync(null, null, null)).Exito);
            Assert.True((await Materiales(contexto, ComoEncargado()).ListarAsync(null, null)).Exito);
            Assert.Equal(TipoError.Prohibido, (await Herramientas(contexto, Como(Ana, Rol.Solicitante)).ListarAsync(null, null, null)).Error);
            Assert.Equal(TipoError.Prohibido, (await Prestamos(contexto, Como(Ana, Rol.Solicitante)).ListarAsync(new FiltroPrestamos())).Error);
            Assert.Equal(TipoError.NoAutorizado, (await Herramientas(contexto, Como(null, null)).ListarAsync(null, null, null)).Error);
        }

        [Fact]
        public async Task SoloElAdministradorCambiaHerramientasYMateriales()
        {
            var (contexto, taladro) = Escenario();

            Assert.Equal(TipoError.Prohibido, (await Herramientas(contexto, ComoEncargado()).CrearAsync(NuevaHerramienta())).Error);
            Assert.Equal(TipoError.Prohibido, (await Herramientas(contexto, ComoPerez()).AjustarPiezasAsync(taladro.Cod_Herramientas, new AjustarPiezasDto { Tipo = "Salida", Cantidad = 1, Motivo = "x" })).Error);
            Assert.Equal(TipoError.Prohibido, (await Materiales(contexto, ComoEncargado()).RegistrarEntradaAsync(1, new EntradaMaterialDto { Cantidad = 1 })).Error);
            Assert.Equal(5, (await contexto.Herramientas.AsNoTracking().SingleAsync()).Cantidad);
        }

        [Fact]
        public async Task UnaCuentaDesactivadaConTokenViejoNoOpera()
        {
            var (contexto, _) = Escenario();
            (await contexto.Usuarios.FindAsync(Admin))!.Desactivar();
            await contexto.SaveChangesAsync();

            Assert.Equal(TipoError.NoAutorizado, (await Herramientas(contexto, ComoAdmin()).CrearAsync(NuevaHerramienta())).Error);
        }

        // ---------- Herramientas ----------

        [Fact]
        public async Task ListaCalculaPrestadasYDisponiblesYFiltra()
        {
            var (contexto, taladro) = Escenario();
            contexto.OrdenHerramientas.Add(OrdenHerramienta.Prestar(Orden, taladro.Cod_Herramientas, 2, Perez, RelojDePrueba.Ahora));
            var solicitada = OrdenHerramienta.Solicitar(Orden, taladro.Cod_Herramientas, 3, Perez, RelojDePrueba.Ahora);
            contexto.OrdenHerramientas.Add(solicitada);
            await contexto.SaveChangesAsync();

            var fila = Assert.Single((await Herramientas(contexto, ComoEncargado()).ListarAsync(null, null, null)).Valor!);

            Assert.Equal((5, 2, 3, "Buena", "Activa"), (fila.Cantidad, fila.Prestadas, fila.Disponibles, fila.Condicion, fila.Estado));
            Assert.Equal(3, fila.Pedidas);
            Assert.Empty((await Herramientas(contexto, ComoEncargado()).ListarAsync("martillo", null, null)).Valor!);
            Assert.Empty((await Herramientas(contexto, ComoEncargado()).ListarAsync(null, null, estadoId: 2)).Valor!);
            Assert.Single((await Herramientas(contexto, ComoEncargado()).ListarAsync("DeWalt", null, 1)).Valor!);
        }

        // Las pedidas avisan al técnico que otra petición puede llevarse las piezas; no apartan nada (solo la entrega descuenta)
        [Fact]
        public async Task PedidasCuentaSoloLasPeticionesSinEntregar()
        {
            var (contexto, taladro) = Escenario();
            var rechazada = OrdenHerramienta.Solicitar(Orden, taladro.Cod_Herramientas, 4, Perez, RelojDePrueba.Ahora);
            rechazada.RechazarPeticion("No hay en el almacén");
            var entregada = OrdenHerramienta.Solicitar(Orden, taladro.Cod_Herramientas, 3, Perez, RelojDePrueba.Ahora);
            entregada.Entregar(RelojDePrueba.Ahora);
            contexto.OrdenHerramientas.AddRange(
                OrdenHerramienta.Solicitar(Orden, taladro.Cod_Herramientas, 1, Perez, RelojDePrueba.Ahora),
                OrdenHerramienta.Solicitar(Orden, taladro.Cod_Herramientas, 1, Perez, RelojDePrueba.Ahora),
                rechazada, entregada);
            await contexto.SaveChangesAsync();

            var fila = (await Herramientas(contexto, ComoPerez()).ObtenerAsync(taladro.Cod_Herramientas)).Valor!;

            Assert.Equal((2, 3, 2), (fila.Pedidas, fila.Prestadas, fila.Disponibles));
        }

        [Fact]
        public async Task CrearHerramientaGuardaElMovimientoDeEntradaYLaBitacora()
        {
            var (contexto, _) = Escenario();

            var resultado = await Herramientas(contexto, ComoAdmin()).CrearAsync(NuevaHerramienta());

            Assert.True(resultado.Exito);
            var movimiento = await contexto.MovimientosInventario.SingleAsync(m => m.Cod_Herramientas == resultado.Valor!.Id && m.Cantidad == 3);
            Assert.Equal((TipoMovimiento.Entrada, Admin), (movimiento.Tipo, movimiento.UsuarioId));
            Assert.Contains(await contexto.Bitacora.ToListAsync(), b => b.Entidad == EntidadBitacora.Herramienta && b.Accion == AccionBitacora.HerramientaCreada);
        }

        [Fact]
        public async Task CrearHerramientaValidaLosDatos()
        {
            var (contexto, _) = Escenario();
            var servicio = Herramientas(contexto, ComoAdmin());
            var antes = await contexto.Herramientas.CountAsync();

            async Task<TipoError> Con(Action<CrearHerramientaDto> cambio)
            {
                var d = NuevaHerramienta();
                cambio(d);
                return (await servicio.CrearAsync(d)).Error;
            }

            Assert.Equal(TipoError.Invalido, await Con(d => d.Nombre = " "));
            Assert.Equal(TipoError.Invalido, await Con(d => d.Nombre = new string('a', 21)));
            Assert.Equal(TipoError.Invalido, await Con(d => d.Marca = new string('a', 21)));
            Assert.Equal(TipoError.Invalido, await Con(d => d.NumeroSerie = "SN"));
            Assert.Equal(TipoError.Invalido, await Con(d => d.Cantidad = -1));
            Assert.Equal(TipoError.Invalido, await Con(d => { d.Cantidad = 0; d.NumeroSerie = "SN-0"; }));
            Assert.Equal(TipoError.Invalido, await Con(d => d.ValorReposicion = -1));
            Assert.Equal(TipoError.Invalido, await Con(d => d.ValorReposicion = 100_000_000m));
            Assert.Equal(TipoError.Invalido, await Con(d => d.CondicionId = 99));
            Assert.Equal(TipoError.Invalido, await Con(d => d.EstadoId = 99));
            Assert.Equal(TipoError.Invalido, await Con(d => d.AreaId = 99));
            Assert.Equal(TipoError.Invalido, await Con(d => d.CategoriaId = 99));
            Assert.Equal(TipoError.Invalido, await Con(d => d.FechaAdquisicion = RelojDePrueba.Ahora.AddDays(2)));
            Assert.Equal(TipoError.Invalido, await Con(d => d.FechaAdquisicion = default));
            Assert.Equal(antes, await contexto.Herramientas.CountAsync());
            Assert.Equal(TipoError.Ninguno, await Con(d => { d.Cantidad = 1; d.NumeroSerie = "SN-1"; }));
        }

        // Primero el catálogo, después la compra trae las piezas
        [Fact]
        public async Task UnaHerramientaSinSerieSePuedeDarDeAltaSinPiezas()
        {
            var (contexto, _) = Escenario();
            var servicio = Herramientas(contexto, ComoAdmin());
            var movimientosAntes = await contexto.MovimientosInventario.CountAsync();
            var d = NuevaHerramienta();
            d.Cantidad = 0;

            var r = await servicio.CrearAsync(d);

            Assert.True(r.Exito);
            Assert.Equal(0, r.Valor!.Cantidad);
            Assert.Equal(movimientosAntes, await contexto.MovimientosInventario.CountAsync());
            Assert.Contains(await contexto.Bitacora.ToListAsync(), b => b.Accion == AccionBitacora.HerramientaCreada && b.Detalle!.EndsWith(" x 0"));
        }

        [Fact]
        public async Task ActualizarCambiaLosDatosPeroNoElTotalDePiezas()
        {
            var (contexto, taladro) = Escenario();
            var datos = new ActualizarHerramientaDto { Nombre = "Taladro 2", Marca = "Bosch", ValorReposicion = 900m, CondicionId = 2, EstadoId = 2, CategoriaId = 1 };

            var resultado = await Herramientas(contexto, ComoAdmin()).ActualizarAsync(taladro.Cod_Herramientas, datos);

            Assert.Equal(("Taladro 2", 5, "Dañada", "En reparación", "Eléctricas"),
                (resultado.Valor!.Nombre, resultado.Valor.Cantidad, resultado.Valor.Condicion, resultado.Valor.Estado, resultado.Valor.Categoria));
            Assert.Equal(TipoError.NoEncontrado, (await Herramientas(contexto, ComoAdmin()).ActualizarAsync(99, datos)).Error);
            datos.NumeroSerie = "SN-1";
            Assert.Equal(TipoError.Invalido, (await Herramientas(contexto, ComoAdmin()).ActualizarAsync(taladro.Cod_Herramientas, datos)).Error);
        }

        [Fact]
        public async Task AjustarPiezasPideMotivoYTipoYDejaSuMovimiento()
        {
            var (contexto, taladro) = Escenario();
            var servicio = Herramientas(contexto, ComoAdmin());
            var id = taladro.Cod_Herramientas;

            Assert.Equal(TipoError.Invalido, (await servicio.AjustarPiezasAsync(id, new AjustarPiezasDto { Tipo = "Salida", Cantidad = 1 })).Error);
            Assert.Equal(TipoError.Invalido, (await servicio.AjustarPiezasAsync(id, new AjustarPiezasDto { Tipo = "Otro", Cantidad = 1, Motivo = "x" })).Error);
            Assert.Equal(TipoError.Invalido, (await servicio.AjustarPiezasAsync(id, new AjustarPiezasDto { Tipo = "Salida", Cantidad = 0, Motivo = "x" })).Error);
            Assert.Equal(TipoError.Invalido, (await servicio.AjustarPiezasAsync(id, new AjustarPiezasDto { Tipo = "Salida", Cantidad = 1, Motivo = new string('a', 201) })).Error);
            Assert.Equal(TipoError.NoEncontrado, (await servicio.AjustarPiezasAsync(99, new AjustarPiezasDto { Tipo = "Salida", Cantidad = 1, Motivo = "x" })).Error);

            var baja = await servicio.AjustarPiezasAsync(id, new AjustarPiezasDto { Tipo = "salida", Cantidad = 2, Motivo = "Se rompieron" });
            var alta = await servicio.AjustarPiezasAsync(id, new AjustarPiezasDto { Tipo = "Entrada", Cantidad = 4, Motivo = "Compra" });

            Assert.Equal(3, baja.Valor!.Cantidad);
            Assert.Equal(7, alta.Valor!.Cantidad);
            var movimientos = await contexto.MovimientosInventario.Where(m => m.Cod_Herramientas == id).OrderBy(m => m.Id).ToListAsync();
            Assert.Equal([(TipoMovimiento.Entrada, 5), (TipoMovimiento.Salida, 2), (TipoMovimiento.Entrada, 4)], movimientos.Select(m => (m.Tipo, m.Cantidad)));
            Assert.Contains(await contexto.Bitacora.ToListAsync(), b => b.Accion == AccionBitacora.PiezasDadasDeBaja && b.Detalle!.Contains("Se rompieron"));
        }

        [Fact]
        public async Task NoSeDanDeBajaLasPiezasPrestadasNiSeAgreganASerieUnica()
        {
            var (contexto, taladro) = Escenario();
            contexto.OrdenHerramientas.Add(OrdenHerramienta.Prestar(Orden, taladro.Cod_Herramientas, 4, Perez, RelojDePrueba.Ahora));
            var unica = Herramienta.Crear("Osciloscopio", "Rigol", "SN-9", 1, 5000m, RelojDePrueba.Ahora.AddDays(-1), 1, 1, null, null, RelojDePrueba.Ahora, Admin);
            contexto.Herramientas.Add(unica);
            await contexto.SaveChangesAsync();
            var servicio = Herramientas(contexto, ComoAdmin());

            Assert.Equal(TipoError.Conflicto, (await servicio.AjustarPiezasAsync(taladro.Cod_Herramientas, new AjustarPiezasDto { Tipo = "Salida", Cantidad = 2, Motivo = "x" })).Error);
            Assert.True((await servicio.AjustarPiezasAsync(taladro.Cod_Herramientas, new AjustarPiezasDto { Tipo = "Salida", Cantidad = 1, Motivo = "x" })).Exito);
            Assert.Equal(TipoError.Conflicto, (await servicio.AjustarPiezasAsync(unica.Cod_Herramientas, new AjustarPiezasDto { Tipo = "Entrada", Cantidad = 1, Motivo = "x" })).Error);
        }

        [Fact]
        public async Task AjustarPiezasConUnTotalCambiadoPorOtraPeticionEsConflicto()
        {
            var (contexto, taladro) = Escenario();
            var falla = new ContextoQueFalla(BaseDePrueba.Opciones());
            falla.Roles.Add(new Rol { Id = 1, RolNombre = Rol.SuperAdmin });
            falla.Usuarios.Add(Usuario(Admin, 1));
            falla.CondicionesHerramienta.Add(new CondicionHerramienta { Id = 1, Nombre = "Buena" });
            falla.EstadosHerramienta.Add(new EstadoHerramienta { Id = 1, Nombre = Herramienta.EstadoActiva });
            var h = Herramienta.Crear("T", "M", null, 5, 1m, RelojDePrueba.Ahora, 1, 1, null, null, RelojDePrueba.Ahora, Admin);
            falla.Herramientas.Add(h);
            falla.SaveChanges();
            falla.Falla = new DbUpdateConcurrencyException();

            var resultado = await Herramientas(falla, ComoAdmin()).AjustarPiezasAsync(h.Cod_Herramientas, new AjustarPiezasDto { Tipo = "Entrada", Cantidad = 1, Motivo = "x" });

            Assert.Equal(TipoError.Conflicto, resultado.Error);
        }

        // ---------- Materiales ----------

        [Fact]
        public async Task CrearMaterialRegistraLaExistenciaInicialComoEntrada()
        {
            var (contexto, _) = Escenario();

            var resultado = await Materiales(contexto, ComoAdmin()).CrearAsync(
                new CrearMaterialDto { Codigo = " MAT-9 ", Nombre = "Tornillo", UnidadMedida = "Pieza", CantidadInicial = 10, CantidadMinima = 5, CategoriaId = 1 });

            Assert.Equal(("MAT-9", 10, "Disponible", "Eléctricas"), (resultado.Valor!.Codigo, resultado.Valor.CantidadDisponible, resultado.Valor.Estado, resultado.Valor.Categoria));
            var movimiento = await contexto.MovimientosInventario.SingleAsync(m => m.MaterialId == resultado.Valor.Id);
            Assert.Equal((TipoMovimiento.Entrada, 10), (movimiento.Tipo, movimiento.Cantidad));
        }

        [Fact]
        public async Task CrearMaterialSinExistenciaNoDejaMovimiento()
        {
            var (contexto, _) = Escenario();

            var resultado = await Materiales(contexto, ComoAdmin()).CrearAsync(new CrearMaterialDto { Codigo = "M-1", Nombre = "Cinta", UnidadMedida = "Rollo" });

            Assert.Equal("Agotado", resultado.Valor!.Estado);
            Assert.Empty(contexto.MovimientosInventario.Where(m => m.MaterialId != null));
        }

        [Fact]
        public async Task CrearMaterialValidaYRechazaCodigoRepetidoSinImportarMayusculas()
        {
            var (contexto, _) = Escenario();
            var servicio = Materiales(contexto, ComoAdmin());
            await servicio.CrearAsync(new CrearMaterialDto { Codigo = "M-1", Nombre = "Cinta", UnidadMedida = "Rollo" });

            async Task<TipoError> Con(Action<CrearMaterialDto> cambio)
            {
                var d = new CrearMaterialDto { Codigo = "M-2", Nombre = "Otro", UnidadMedida = "Pieza" };
                cambio(d);
                return (await servicio.CrearAsync(d)).Error;
            }

            Assert.Equal(TipoError.Conflicto, await Con(d => d.Codigo = "m-1"));
            Assert.Equal(TipoError.Invalido, await Con(d => d.Codigo = new string('a', 21)));
            Assert.Equal(TipoError.Invalido, await Con(d => d.Nombre = new string('a', 51)));
            Assert.Equal(TipoError.Invalido, await Con(d => d.UnidadMedida = " "));
            Assert.Equal(TipoError.Invalido, await Con(d => d.CantidadInicial = -1));
            Assert.Equal(TipoError.Invalido, await Con(d => d.CantidadMinima = -1));
            Assert.Equal(TipoError.Invalido, await Con(d => d.CategoriaId = 99));
            Assert.Equal(1, await contexto.Materiales.CountAsync());
        }

        [Fact]
        public async Task CrearMaterialConElCodigoRepetidoPorCarreraEsConflicto()
        {
            var falla = new ContextoQueFalla(BaseDePrueba.Opciones());
            falla.Roles.Add(new Rol { Id = 1, RolNombre = Rol.SuperAdmin });
            falla.Usuarios.Add(Usuario(Admin, 1));
            falla.SaveChanges();
            falla.Falla = new LlaveDuplicadaException("dup", new Exception());

            var resultado = await Materiales(falla, ComoAdmin()).CrearAsync(new CrearMaterialDto { Codigo = "M-1", Nombre = "Cinta", UnidadMedida = "Rollo" });

            Assert.Equal(TipoError.Conflicto, resultado.Error);
        }

        [Fact]
        public async Task LaEntradaDeMaterialSubeLaExistenciaYDejaMovimientoYBitacora()
        {
            var (contexto, _) = Escenario();
            var material = (await Materiales(contexto, ComoAdmin()).CrearAsync(new CrearMaterialDto { Codigo = "M-1", Nombre = "Cinta", UnidadMedida = "Rollo", CantidadInicial = 2, CantidadMinima = 3 })).Valor!;
            Assert.Equal("PorAgotarse", material.Estado);

            var resultado = await Materiales(contexto, ComoAdmin()).RegistrarEntradaAsync(material.Id, new EntradaMaterialDto { Cantidad = 8, Observaciones = " Compra mensual " });

            Assert.Equal((10, "Disponible"), (resultado.Valor!.CantidadDisponible, resultado.Valor.Estado));
            Assert.Equal([2, 8], (await contexto.MovimientosInventario.Where(m => m.MaterialId == material.Id).OrderBy(m => m.Id).ToListAsync()).Select(m => m.Cantidad));
            Assert.Contains(await contexto.Bitacora.ToListAsync(), b => b.Accion == AccionBitacora.EntradaDeMaterial && b.Detalle == "8 Rollo. Compra mensual");
        }

        [Fact]
        public async Task LaEntradaDeMaterialValidaCantidadYExistencia()
        {
            var (contexto, _) = Escenario();
            var servicio = Materiales(contexto, ComoAdmin());
            var material = (await servicio.CrearAsync(new CrearMaterialDto { Codigo = "M-1", Nombre = "Cinta", UnidadMedida = "Rollo" })).Valor!;

            Assert.Equal(TipoError.Invalido, (await servicio.RegistrarEntradaAsync(material.Id, new EntradaMaterialDto { Cantidad = 0 })).Error);
            Assert.Equal(TipoError.Invalido, (await servicio.RegistrarEntradaAsync(material.Id, new EntradaMaterialDto { Cantidad = 1, Observaciones = new string('a', 301) })).Error);
            Assert.Equal(TipoError.Invalido, (await servicio.RegistrarEntradaAsync(material.Id, new EntradaMaterialDto { Cantidad = 1_000_001 })).Error);
            Assert.Equal(TipoError.NoEncontrado, (await servicio.RegistrarEntradaAsync(99, new EntradaMaterialDto { Cantidad = 1 })).Error);
            Assert.Equal(0, (await contexto.Materiales.AsNoTracking().SingleAsync()).CantidadDisponible);
        }

        [Fact]
        public async Task ListarMaterialesFiltraPorEstadoYTexto()
        {
            var (contexto, _) = Escenario();
            var servicio = Materiales(contexto, ComoAdmin());
            await servicio.CrearAsync(new CrearMaterialDto { Codigo = "A", Nombre = "Cable", UnidadMedida = "m", CantidadInicial = 0, CantidadMinima = 2 });
            await servicio.CrearAsync(new CrearMaterialDto { Codigo = "B", Nombre = "Cinta", UnidadMedida = "m", CantidadInicial = 2, CantidadMinima = 2 });
            await servicio.CrearAsync(new CrearMaterialDto { Codigo = "C", Nombre = "Clavo", UnidadMedida = "kg", CantidadInicial = 9, CantidadMinima = 2 });

            Assert.Equal(["A"], (await servicio.ListarAsync(null, "agotado")).Valor!.Select(m => m.Codigo));
            Assert.Equal(["B"], (await servicio.ListarAsync(null, "PorAgotarse")).Valor!.Select(m => m.Codigo));
            Assert.Equal(["C"], (await servicio.ListarAsync(null, "Disponible")).Valor!.Select(m => m.Codigo));
            Assert.Equal(["B", "C"], (await servicio.ListarAsync("C", null)).Valor!.Where(m => m.Codigo != "A").Select(m => m.Codigo));
            Assert.Equal(TipoError.Invalido, (await servicio.ListarAsync(null, "Raro")).Error);
            Assert.Equal(TipoError.Invalido, (await servicio.ListarAsync(null, "99")).Error);
        }

        [Fact]
        public async Task ActualizarMaterialNoTocaCodigoNiExistencia()
        {
            var (contexto, _) = Escenario();
            var servicio = Materiales(contexto, ComoAdmin());
            var material = (await servicio.CrearAsync(new CrearMaterialDto { Codigo = "M-1", Nombre = "Cinta", UnidadMedida = "Rollo", CantidadInicial = 4 })).Valor!;

            var resultado = await servicio.ActualizarAsync(material.Id, new ActualizarMaterialDto { Nombre = "Cinta aislante", UnidadMedida = "Pieza", CantidadMinima = 6, CategoriaId = 1 });

            Assert.Equal(("M-1", "Cinta aislante", 4, 6, "PorAgotarse"), (resultado.Valor!.Codigo, resultado.Valor.Nombre, resultado.Valor.CantidadDisponible, resultado.Valor.CantidadMinima, resultado.Valor.Estado));
            Assert.Equal(TipoError.NoEncontrado, (await servicio.ActualizarAsync(99, new ActualizarMaterialDto { Nombre = "x", UnidadMedida = "y" })).Error);
            Assert.Equal(TipoError.Invalido, (await servicio.ActualizarAsync(material.Id, new ActualizarMaterialDto { Nombre = "x", UnidadMedida = "y", CategoriaId = 99 })).Error);
        }

        // ---------- Préstamos: pedir y entregar ----------

        private static PedirHerramientaDto Pedir(int cantidad = 2, int orden = Orden, int herramienta = 1) =>
            new() { NumControl = orden, CodHerramientas = herramienta, Cantidad = cantidad };

        [Fact]
        public async Task ElTecnicoPideYQuedaSolicitadaSinDescontarPiezas()
        {
            var (contexto, taladro) = Escenario();

            var resultado = await Prestamos(contexto, ComoPerez()).PedirAsync(Pedir(2, herramienta: taladro.Cod_Herramientas));

            Assert.Equal(("Solicitada", Perez, 2, "Taladro"), (resultado.Valor!.Estado, resultado.Valor.TecnicoId, resultado.Valor.Cantidad, resultado.Valor.Herramienta));
            Assert.Equal(5, (await Herramientas(contexto, ComoAdmin()).ObtenerAsync(taladro.Cod_Herramientas)).Valor!.Disponibles);
            Assert.Contains(await contexto.Bitacora.ToListAsync(), b => b.Entidad == EntidadBitacora.Orden && b.Clave == "10" && b.Accion == AccionBitacora.HerramientaSolicitada);
        }

        [Fact]
        public async Task ElEncargadoLaRegistraComoEntregadaDeUnaVezAlTecnicoDeLaOrden()
        {
            var (contexto, taladro) = Escenario();

            var resultado = await Prestamos(contexto, ComoEncargado()).PedirAsync(Pedir(2, herramienta: taladro.Cod_Herramientas));

            Assert.Equal(("Prestada", Perez), (resultado.Valor!.Estado, resultado.Valor.TecnicoId));
            Assert.Equal(3, (await Herramientas(contexto, ComoAdmin()).ObtenerAsync(taladro.Cod_Herramientas)).Valor!.Disponibles);
            Assert.Contains(await contexto.Bitacora.ToListAsync(), b => b.Accion == AccionBitacora.HerramientaPrestada);
        }

        [Fact]
        public async Task LaEntregaDirectaNoPasaDeLasPiezasDisponibles()
        {
            var (contexto, taladro) = Escenario();
            var servicio = Prestamos(contexto, ComoEncargado());
            await servicio.PedirAsync(Pedir(4, herramienta: taladro.Cod_Herramientas));

            Assert.Equal(TipoError.Conflicto, (await servicio.PedirAsync(Pedir(2, herramienta: taladro.Cod_Herramientas))).Error);
            Assert.True((await servicio.PedirAsync(Pedir(1, herramienta: taladro.Cod_Herramientas))).Exito);
        }

        [Fact]
        public async Task PedirValidaOrdenTecnicoHerramientaYCantidad()
        {
            var (contexto, taladro) = Escenario();
            var id = taladro.Cod_Herramientas;

            Assert.Equal(TipoError.NoEncontrado, (await Prestamos(contexto, Como(Torres, Rol.Tecnico)).PedirAsync(Pedir(1, Orden, id))).Error);   // no es su orden
            Assert.Equal(TipoError.NoEncontrado, (await Prestamos(contexto, ComoPerez()).PedirAsync(Pedir(1, 99, id))).Error);
            Assert.Equal(TipoError.Conflicto, (await Prestamos(contexto, ComoEncargado()).PedirAsync(Pedir(1, OrdenExterna, id))).Error);       // externa
            Assert.Equal(TipoError.Conflicto, (await Prestamos(contexto, ComoEncargado()).PedirAsync(Pedir(1, OrdenCerrada, id))).Error);       // cerrada
            Assert.Equal(TipoError.NoEncontrado, (await Prestamos(contexto, ComoPerez()).PedirAsync(Pedir(1, Orden, 99))).Error);
            Assert.Equal(TipoError.Conflicto, (await Prestamos(contexto, ComoPerez()).PedirAsync(Pedir(6, Orden, id))).Error);                  // hay 5
            Assert.Equal(TipoError.Invalido, (await Prestamos(contexto, ComoPerez()).PedirAsync(Pedir(0, Orden, id))).Error);
            Assert.Equal(TipoError.Invalido, (await Prestamos(contexto, ComoPerez()).PedirAsync(Pedir(1001, Orden, id))).Error);
            Assert.Equal(TipoError.Prohibido, (await Prestamos(contexto, Como(Ana, Rol.Solicitante)).PedirAsync(Pedir(1, Orden, id))).Error);
            Assert.Empty(contexto.OrdenHerramientas);
        }

        [Fact]
        public async Task NoSePideUnaHerramientaQueNoEstaActiva()
        {
            var (contexto, taladro) = Escenario();
            await Herramientas(contexto, ComoAdmin()).ActualizarAsync(taladro.Cod_Herramientas,
                new ActualizarHerramientaDto { Nombre = "Taladro", Marca = "DeWalt", ValorReposicion = 850m, CondicionId = 1, EstadoId = 2 });

            Assert.Equal(TipoError.Conflicto, (await Prestamos(contexto, ComoPerez()).PedirAsync(Pedir(1, herramienta: taladro.Cod_Herramientas))).Error);
            Assert.Equal(TipoError.Conflicto, (await Prestamos(contexto, ComoEncargado()).PedirAsync(Pedir(1, herramienta: taladro.Cod_Herramientas))).Error);
            Assert.Empty(contexto.OrdenHerramientas);
        }

        [Fact]
        public async Task NoSeRepiteUnaPeticionPendienteDeLaMismaHerramientaEnLaOrden()
        {
            var (contexto, taladro) = Escenario();
            var servicio = Prestamos(contexto, ComoPerez());

            Assert.True((await servicio.PedirAsync(Pedir(1, herramienta: taladro.Cod_Herramientas))).Exito);
            Assert.Equal(TipoError.Conflicto, (await servicio.PedirAsync(Pedir(1, herramienta: taladro.Cod_Herramientas))).Error);
            Assert.Equal(1, await contexto.OrdenHerramientas.CountAsync());
        }

        [Theory]
        [InlineData(EstadoOrden.Asignada, true)]
        [InlineData(EstadoOrden.EnDiagnostico, true)]
        [InlineData(EstadoOrden.EnProceso, true)]
        [InlineData(EstadoOrden.EnPausa, true)]
        [InlineData(EstadoOrden.PorAsignar, false)]
        [InlineData(EstadoOrden.FinalizadaTecnico, false)]
        [InlineData(EstadoOrden.Cerrada, false)]
        [InlineData(EstadoOrden.Cancelada, false)]
        public async Task SoloSePidenHerramientasEnLasEtapasDeTrabajo(EstadoOrden estado, bool permitido)
        {
            var (contexto, taladro) = Escenario();
            OrdenDePrueba.Fijar(await contexto.OrdenesDeTrabajo.SingleAsync(o => o.Num_control == Orden), nameof(OrdenDeTrabajo.Estado), estado);
            await contexto.SaveChangesAsync();

            var resultado = await Prestamos(contexto, ComoPerez()).PedirAsync(Pedir(1, Orden, taladro.Cod_Herramientas));

            Assert.Equal(permitido, resultado.Exito);
            if (!permitido) Assert.Equal(TipoError.Conflicto, resultado.Error);
        }

        [Fact]
        public async Task EntregarPasaAPrestadaYValidaDisponibilidadYEstado()
        {
            var (contexto, taladro) = Escenario();
            var pedida = (await Prestamos(contexto, ComoPerez()).PedirAsync(Pedir(3, herramienta: taladro.Cod_Herramientas))).Valor!;
            var otra = (await Prestamos(contexto, ComoPerez()).PedirAsync(Pedir(1, Orden, taladro.Cod_Herramientas))).Error;
            Assert.Equal(TipoError.Conflicto, otra);

            Assert.Equal(TipoError.Prohibido, (await Prestamos(contexto, ComoPerez()).EntregarAsync(pedida.Id)).Error);
            var entregada = await Prestamos(contexto, ComoEncargado()).EntregarAsync(pedida.Id);

            Assert.Equal(("Prestada", RelojDePrueba.Ahora), (entregada.Valor!.Estado, entregada.Valor.FechaPrestamo));
            Assert.Equal(TipoError.Conflicto, (await Prestamos(contexto, ComoEncargado()).EntregarAsync(pedida.Id)).Error);
            Assert.Equal(TipoError.NoEncontrado, (await Prestamos(contexto, ComoEncargado()).EntregarAsync(99)).Error);
        }

        [Fact]
        public async Task NoSeEntregaMasDeLoQueHayDisponibleNiConLaOrdenCerrada()
        {
            var (contexto, taladro) = Escenario();
            var id = taladro.Cod_Herramientas;
            var grande = (await Prestamos(contexto, ComoPerez()).PedirAsync(Pedir(4, herramienta: id))).Valor!;
            contexto.OrdenHerramientas.Add(OrdenHerramienta.Prestar(OrdenExterna, id, 3, Perez, RelojDePrueba.Ahora));   // alguien más ya tiene 3
            await contexto.SaveChangesAsync();

            Assert.Equal(TipoError.Conflicto, (await Prestamos(contexto, ComoEncargado()).EntregarAsync(grande.Id)).Error);

            var otra = (await Prestamos(contexto, ComoPerez()).PedirAsync(Pedir(1, herramienta: id))).Error;
            Assert.Equal(TipoError.Conflicto, otra);   // la petición grande sigue pendiente

            var tardia = OrdenHerramienta.Solicitar(OrdenCerrada, id, 1, Perez, RelojDePrueba.Ahora);
            contexto.OrdenHerramientas.Add(tardia);
            await contexto.SaveChangesAsync();
            Assert.Equal(TipoError.Conflicto, (await Prestamos(contexto, ComoEncargado()).EntregarAsync(tardia.Id)).Error);
        }

        [Fact]
        public async Task RechazarPideMotivoYYaNoSeEntrega()
        {
            var (contexto, taladro) = Escenario();
            var pedida = (await Prestamos(contexto, ComoPerez()).PedirAsync(Pedir(1, herramienta: taladro.Cod_Herramientas))).Valor!;

            Assert.Equal(TipoError.Invalido, (await Prestamos(contexto, ComoEncargado()).RechazarAsync(pedida.Id, " ")).Error);
            Assert.Equal(TipoError.Invalido, (await Prestamos(contexto, ComoEncargado()).RechazarAsync(pedida.Id, new string('a', 201))).Error);
            var rechazada = await Prestamos(contexto, ComoEncargado()).RechazarAsync(pedida.Id, "No hay");

            Assert.Equal(("Rechazada", "No hay"), (rechazada.Valor!.Estado, rechazada.Valor.Observaciones));
            Assert.Equal(TipoError.Conflicto, (await Prestamos(contexto, ComoEncargado()).EntregarAsync(pedida.Id)).Error);
            Assert.Equal(TipoError.Conflicto, (await Prestamos(contexto, ComoEncargado()).RechazarAsync(pedida.Id, "otra vez")).Error);
        }

        // ---------- Devolver, perder y cobrar ----------

        private static async Task<PrestamoDto> Prestada(AplicacionDbContext contexto, Herramienta h, int cantidad = 2) =>
            (await Prestamos(contexto, ComoEncargado()).PedirAsync(Pedir(cantidad, herramienta: h.Cod_Herramientas))).Valor!;

        [Fact]
        public async Task DevolverLiberaLasPiezasYPuedeCambiarLaCondicion()
        {
            var (contexto, taladro) = Escenario();
            var prestamo = await Prestada(contexto, taladro);

            var resultado = await Prestamos(contexto, ComoEncargado()).DevolverAsync(prestamo.Id, new DevolverPrestamoDto { Observaciones = "Punta rota", CondicionId = 2 });

            Assert.Equal(("Devuelta", RelojDePrueba.Ahora, "Punta rota"), (resultado.Valor!.Estado, resultado.Valor.FechaDevolucion, resultado.Valor.Observaciones));
            var h = (await Herramientas(contexto, ComoAdmin()).ObtenerAsync(taladro.Cod_Herramientas)).Valor!;
            Assert.Equal((5, 0, "Dañada"), (h.Disponibles, h.Prestadas, h.Condicion));
            Assert.Equal(TipoError.Conflicto, (await Prestamos(contexto, ComoEncargado()).DevolverAsync(prestamo.Id, new DevolverPrestamoDto())).Error);
        }

        [Fact]
        public async Task DevolverValidaLaCondicionYLasObservaciones()
        {
            var (contexto, taladro) = Escenario();
            var prestamo = await Prestada(contexto, taladro);

            Assert.Equal(TipoError.Invalido, (await Prestamos(contexto, ComoEncargado()).DevolverAsync(prestamo.Id, new DevolverPrestamoDto { CondicionId = 99 })).Error);
            Assert.Equal(TipoError.Invalido, (await Prestamos(contexto, ComoEncargado()).DevolverAsync(prestamo.Id, new DevolverPrestamoDto { Observaciones = new string('a', 201) })).Error);
            Assert.Equal(TipoError.Prohibido, (await Prestamos(contexto, ComoPerez()).DevolverAsync(prestamo.Id, new DevolverPrestamoDto())).Error);
            Assert.Equal("Prestada", (await Prestamos(contexto, ComoEncargado()).ListarAsync(new FiltroPrestamos())).Valor!.Datos.Single().Estado);
        }

        [Fact]
        public async Task PerderDescuentaLasPiezasDelTotalConSuSalidaYQuedaPendienteDeCobro()
        {
            var (contexto, taladro) = Escenario();
            var prestamo = await Prestada(contexto, taladro, 2);

            Assert.Equal(TipoError.Invalido, (await Prestamos(contexto, ComoEncargado()).ReportarPerdidaAsync(prestamo.Id, " ")).Error);
            var resultado = await Prestamos(contexto, ComoEncargado()).ReportarPerdidaAsync(prestamo.Id, "Se cayó de la azotea");

            Assert.Equal("Perdida", resultado.Valor!.Estado);
            var h = (await Herramientas(contexto, ComoAdmin()).ObtenerAsync(taladro.Cod_Herramientas)).Valor!;
            Assert.Equal((3, 0, 3), (h.Cantidad, h.Prestadas, h.Disponibles));
            var salida = await contexto.MovimientosInventario.SingleAsync(m => m.Cod_Herramientas == taladro.Cod_Herramientas && m.Tipo == TipoMovimiento.Salida);
            Assert.Equal((2, Encargado), (salida.Cantidad, salida.UsuarioId));
            Assert.Equal(TipoError.Conflicto, (await Prestamos(contexto, ComoEncargado()).DevolverAsync(prestamo.Id, new DevolverPrestamoDto())).Error);
            Assert.Equal(TipoError.Conflicto, (await Prestamos(contexto, ComoEncargado()).ReportarPerdidaAsync(prestamo.Id, "otra vez")).Error);
        }

        [Fact]
        public async Task CobrarCalculaValorPorPiezasPerdidas()
        {
            var (contexto, taladro) = Escenario();
            var prestamo = await Prestada(contexto, taladro, 2);

            Assert.Equal(TipoError.Conflicto, (await Prestamos(contexto, ComoEncargado()).CobrarAsync(prestamo.Id, null)).Error);   // todavía no se perdió
            await Prestamos(contexto, ComoEncargado()).ReportarPerdidaAsync(prestamo.Id, "Perdida");
            var resultado = await Prestamos(contexto, ComoEncargado()).CobrarAsync(prestamo.Id, "Descuento en nómina");

            Assert.Equal(("Cobrada", 1700m, RelojDePrueba.Ahora, "Descuento en nómina"),
                (resultado.Valor!.Estado, resultado.Valor.MontoCobrado, resultado.Valor.FechaCobro, resultado.Valor.Observaciones));
            Assert.Equal(TipoError.Conflicto, (await Prestamos(contexto, ComoEncargado()).CobrarAsync(prestamo.Id, null)).Error);
            Assert.Contains(await contexto.Bitacora.ToListAsync(), b => b.Accion == AccionBitacora.HerramientaCobrada && b.Detalle!.Contains("1700"));
        }

        [Fact]
        public async Task LaCuentaDesactivadaDelEncargadoNoRecibeHerramientas()
        {
            var (contexto, taladro) = Escenario();
            var prestamo = await Prestada(contexto, taladro);
            (await contexto.Usuarios.FindAsync(Encargado))!.Desactivar();
            await contexto.SaveChangesAsync();

            Assert.Equal(TipoError.NoAutorizado, (await Prestamos(contexto, ComoEncargado()).DevolverAsync(prestamo.Id, new DevolverPrestamoDto())).Error);
        }

        [Fact]
        public async Task ElCobroUsaElValorDeReposicionDelMomentoDeLaPerdida()
        {
            var (contexto, taladro) = Escenario();
            var prestamo = await Prestada(contexto, taladro, 2);
            await Prestamos(contexto, ComoEncargado()).ReportarPerdidaAsync(prestamo.Id, "Perdida");
            await Herramientas(contexto, ComoAdmin()).ActualizarAsync(taladro.Cod_Herramientas,
                new ActualizarHerramientaDto { Nombre = "Taladro", Marca = "DeWalt", ValorReposicion = 5000m, CondicionId = 1, EstadoId = 1 });

            var resultado = await Prestamos(contexto, ComoEncargado()).CobrarAsync(prestamo.Id, null);

            Assert.Equal(1700m, resultado.Valor!.MontoCobrado);   // 850 x 2, no 5000 x 2
        }

        [Fact]
        public async Task NoSeReportaUnaPerdidaCuyoCobroPasaDelTopeDeLaColumna()
        {
            var (contexto, taladro) = Escenario();
            var prestamo = await Prestada(contexto, taladro, 2);
            await Herramientas(contexto, ComoAdmin()).ActualizarAsync(taladro.Cod_Herramientas,
                new ActualizarHerramientaDto { Nombre = "Taladro", Marca = "DeWalt", ValorReposicion = 99_999_999m, CondicionId = 1, EstadoId = 1 });

            var resultado = await Prestamos(contexto, ComoEncargado()).ReportarPerdidaAsync(prestamo.Id, "Perdida");

            Assert.Equal(TipoError.Invalido, resultado.Error);
            Assert.Equal(5, (await Herramientas(contexto, ComoAdmin()).ObtenerAsync(taladro.Cod_Herramientas)).Valor!.Cantidad);
        }

        [Fact]
        public async Task SinValorDeReposicionNoSeReportaLaPerdidaNiSeCobraEnCero()
        {
            var (contexto, taladro) = Escenario();
            var prestamo = await Prestada(contexto, taladro, 1);
            await Herramientas(contexto, ComoAdmin()).ActualizarAsync(taladro.Cod_Herramientas,
                new ActualizarHerramientaDto { Nombre = "Taladro", Marca = "DeWalt", ValorReposicion = 0m, CondicionId = 1, EstadoId = 1 });

            var perdida = await Prestamos(contexto, ComoEncargado()).ReportarPerdidaAsync(prestamo.Id, "Se perdió");

            Assert.Equal(TipoError.Invalido, perdida.Error);
            Assert.Contains("valor de reposición", perdida.Mensaje);
            Assert.Equal(5, (await Herramientas(contexto, ComoAdmin()).ObtenerAsync(taladro.Cod_Herramientas)).Valor!.Cantidad);
        }

        [Fact]
        public async Task UnaPerdidaAnteriorAlValorGuardadoSeCobraConElValorActualYSiNoHayNoSeCobraEnCero()
        {
            var (contexto, taladro) = Escenario();
            var prestamo = await Prestada(contexto, taladro, 2);
            await Prestamos(contexto, ComoEncargado()).ReportarPerdidaAsync(prestamo.Id, "Se perdió");
            // Una pérdida de antes del cambio: no guardó el valor de reposición del momento
            var fila = await contexto.OrdenHerramientas.SingleAsync(oh => oh.Id == prestamo.Id);
            typeof(SistemaSolicitudesCore.Entidades.Ordenes.OrdenHerramienta).GetProperty(nameof(OrdenHerramienta.ValorReposicionAlPerder))!.GetSetMethod(true)!.Invoke(fila, [null]);
            await contexto.SaveChangesAsync();
            await Herramientas(contexto, ComoAdmin()).ActualizarAsync(taladro.Cod_Herramientas,
                new ActualizarHerramientaDto { Nombre = "Taladro", Marca = "DeWalt", ValorReposicion = 0m, CondicionId = 1, EstadoId = 1 });

            Assert.Equal(TipoError.Invalido, (await Prestamos(contexto, ComoEncargado()).CobrarAsync(prestamo.Id, null)).Error);

            await Herramientas(contexto, ComoAdmin()).ActualizarAsync(taladro.Cod_Herramientas,
                new ActualizarHerramientaDto { Nombre = "Taladro", Marca = "DeWalt", ValorReposicion = 500m, CondicionId = 1, EstadoId = 1 });
            var cobro = await Prestamos(contexto, ComoEncargado()).CobrarAsync(prestamo.Id, null);

            Assert.Equal(1000m, cobro.Valor!.MontoCobrado);
        }

        [Fact]
        public async Task NoSeEntregaHerramientaAUnTecnicoQueYaNoEstaActivo()
        {
            var (contexto, taladro) = Escenario();
            var pedida = (await Prestamos(contexto, ComoPerez()).PedirAsync(Pedir(1, herramienta: taladro.Cod_Herramientas))).Valor!;
            (await contexto.Usuarios.FindAsync(Perez))!.Desactivar();
            await contexto.SaveChangesAsync();

            Assert.Equal(TipoError.Conflicto, (await Prestamos(contexto, ComoEncargado()).EntregarAsync(pedida.Id)).Error);
        }

        [Fact]
        public async Task UnaHerramientaConSerieYSinPiezasSigueEditable()
        {
            var (contexto, _) = Escenario();
            var unica = Herramienta.Crear("Osciloscopio", "Rigol", "SN-9", 1, 5000m, RelojDePrueba.Ahora.AddDays(-1), 1, 1, null, null, RelojDePrueba.Ahora, Admin);
            contexto.Herramientas.Add(unica);
            await contexto.SaveChangesAsync();
            unica.DarPorPerdidas(1, RelojDePrueba.Ahora, Admin);
            await contexto.SaveChangesAsync();

            var resultado = await Herramientas(contexto, ComoAdmin()).ActualizarAsync(unica.Cod_Herramientas,
                new ActualizarHerramientaDto { Nombre = "Osciloscopio", Marca = "Rigol", NumeroSerie = "SN-9", ValorReposicion = 6000m, CondicionId = 1, EstadoId = 1 });

            Assert.True(resultado.Exito);
            Assert.Equal((0, "SN-9"), (resultado.Valor!.Cantidad, resultado.Valor.NumeroSerie));
        }

        [Fact]
        public void UnInterbloqueoSeReconoceSinImportarDondeSalga()
        {
            Assert.True(Interbloqueo.Es(new InterbloqueoException("x", new Exception())));
            Assert.False(Interbloqueo.Es(new InvalidOperationException()));
            Assert.False(Interbloqueo.Es(new DbUpdateException()));
        }

        // ---------- Listar préstamos ----------

        [Fact]
        public async Task ElTecnicoSoloVeSusPrestamosYElEncargadoFiltra()
        {
            var (contexto, taladro) = Escenario();
            await Prestada(contexto, taladro, 1);
            contexto.OrdenHerramientas.Add(OrdenHerramienta.Solicitar(OrdenExterna, taladro.Cod_Herramientas, 1, Torres, RelojDePrueba.Ahora));
            await contexto.SaveChangesAsync();

            Assert.Equal(1, (await Prestamos(contexto, ComoPerez()).ListarAsync(new FiltroPrestamos { TecnicoId = Torres })).Valor!.Total);
            Assert.Equal(1, (await Prestamos(contexto, Como(Torres, Rol.Tecnico)).ListarAsync(new FiltroPrestamos())).Valor!.Total);
            Assert.Equal(2, (await Prestamos(contexto, ComoEncargado()).ListarAsync(new FiltroPrestamos())).Valor!.Total);
            Assert.Equal(1, (await Prestamos(contexto, ComoEncargado()).ListarAsync(new FiltroPrestamos { Estado = "solicitada" })).Valor!.Total);
            Assert.Equal(1, (await Prestamos(contexto, ComoEncargado()).ListarAsync(new FiltroPrestamos { TecnicoId = Perez })).Valor!.Total);
            Assert.Equal(1, (await Prestamos(contexto, ComoEncargado()).ListarAsync(new FiltroPrestamos { NumControl = OrdenExterna })).Valor!.Total);
            Assert.Equal(TipoError.Invalido, (await Prestamos(contexto, ComoEncargado()).ListarAsync(new FiltroPrestamos { Estado = "Rara" })).Error);
            Assert.Equal(TipoError.Invalido, (await Prestamos(contexto, ComoEncargado()).ListarAsync(new FiltroPrestamos { Estado = "99" })).Error);
        }

        [Fact]
        public async Task ListarPaginaConUnTamanoAcotado()
        {
            var (contexto, taladro) = Escenario();
            for (var i = 0; i < 3; i++)
                contexto.OrdenHerramientas.Add(OrdenHerramienta.Prestar(Orden, taladro.Cod_Herramientas, 1, Perez, RelojDePrueba.Ahora.AddMinutes(i)));
            await contexto.SaveChangesAsync();

            var pagina = (await Prestamos(contexto, ComoEncargado()).ListarAsync(new FiltroPrestamos { Pagina = 2, TamanoPagina = 2 })).Valor!;
            var enorme = (await Prestamos(contexto, ComoEncargado()).ListarAsync(new FiltroPrestamos { TamanoPagina = 1000 })).Valor!;

            Assert.Equal((2, 2, 3, 1), (pagina.Pagina, pagina.TamanoPagina, pagina.Total, pagina.Datos.Count));
            Assert.Equal(20, enorme.TamanoPagina);
        }
    }
}
