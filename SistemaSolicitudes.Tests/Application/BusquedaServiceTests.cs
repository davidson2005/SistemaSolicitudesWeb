using SistemaSolicitudesApplication.Busqueda;
using SistemaSolicitudesCore.Entidades.Inventario;
using SistemaSolicitudesCore.Entidades.Ordenes;
using SistemaSolicitudesCore.Entidades.Solicitudes;
using SistemaSolicitudesCore.Entidades.Usuarios;
using SistemaSolicitudesInfrastructure.Data;

namespace SistemaSolicitudes.Tests.Application
{
    public class BusquedaServiceTests
    {
        private static readonly DateTime Ahora = RelojDePrueba.Ahora;

        private static void Solicitud(AplicacionDbContext c, string folio, string descripcion, int diasAtras = 0) =>
            c.Solicitudes.Add(SistemaSolicitudesCore.Entidades.Solicitudes.Solicitud.Crear(folio, descripcion, 1, 1, TipoEjecucion.Interno,
                Ahora.AddDays(-diasAtras), false));

        private static void Usuario(AplicacionDbContext c, int id, string nombre, string apellido, Rol rol, bool activo = true) =>
            c.Usuarios.Add(new Usuario { Id = id, Nombre = nombre, Apellido = apellido, Correo = $"u{id}@t.mx", Rol = rol, RolId = rol.Id, activo = activo, FechaCreacion = Ahora });

        private static void Herramienta(AplicacionDbContext c, int id, string nombre, string marca, string? serie) =>
            c.Herramientas.Add(new Herramienta { Cod_Herramientas = id, Nombre_Herramientas = nombre, Marca = marca, Numero_Serie = serie, Cantidad = 1, Fecha_Adquisicion = Ahora });

        private static BusquedaService Servicio(Action<AplicacionDbContext> sembrar)
        {
            var contexto = BaseDePrueba.Nueva();
            sembrar(contexto);
            contexto.SaveChanges();
            return new BusquedaService(contexto);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        [InlineData("a")]
        [InlineData(" a ")]
        public async Task UnTerminoVacioOMuyCortoNoBuscaNada(string? termino)
        {
            var servicio = Servicio(c => Solicitud(c, "SOL-26-001", "aire"));

            Assert.Empty(await servicio.BuscarAsync(termino));
        }

        [Fact]
        public async Task BuscaSolicitudesPorFolioOPorDescripcion()
        {
            var servicio = Servicio(c =>
            {
                Solicitud(c, "SOL-26-001", "Aire acondicionado descompuesto");
                Solicitud(c, "SOL-26-002", "Proyector sin imagen");
            });

            var porFolio = await servicio.BuscarAsync("SOL-26-002");
            var porDescripcion = await servicio.BuscarAsync("Proyector");

            var resultado = Assert.Single(porFolio);
            Assert.Equal("solicitud", resultado.Tipo);
            Assert.Equal("SOL-26-002", resultado.Clave);
            Assert.Equal("SOL-26-002", resultado.Titulo);
            Assert.Equal("Proyector sin imagen", resultado.Detalle);
            Assert.Equal("SOL-26-002", Assert.Single(porDescripcion).Clave);
        }

        [Fact]
        public async Task ElTerminoSeRecortaAntesDeBuscar()
        {
            var servicio = Servicio(c => Solicitud(c, "SOL-26-001", "Aire"));

            Assert.Single(await servicio.BuscarAsync("  SOL-26  "));
        }

        [Fact]
        public async Task ConUnTerminoComunSoloDevuelveLas5SolicitudesMasRecientes()
        {
            var servicio = Servicio(c =>
            {
                for (var i = 1; i <= 7; i++)
                    Solicitud(c, $"SOL-26-{i:D3}", "Falla", diasAtras: 10 - i);
            });

            var resultados = await servicio.BuscarAsync("SOL-26");

            Assert.Equal(5, resultados.Count);
            // La 007 es la más reciente (menos días atrás)
            Assert.Equal(["SOL-26-007", "SOL-26-006", "SOL-26-005", "SOL-26-004", "SOL-26-003"], resultados.Select(r => r.Clave).ToArray());
        }

        [Fact]
        public async Task BuscaSoloTecnicosActivosPorNombreApellidoONombreCompleto()
        {
            var tecnico = new Rol { Id = 1, RolNombre = Rol.Tecnico };
            var jefe = new Rol { Id = 2, RolNombre = Rol.JefeEjecutor };
            var servicio = Servicio(c =>
            {
                c.Roles.AddRange(tecnico, jefe);
                Usuario(c, 1, "Marcos", "Torres", tecnico);
                Usuario(c, 2, "Marcela", "Inactiva", tecnico, activo: false);
                Usuario(c, 3, "Marta", "Jefa", jefe);
            });

            var porNombre = await servicio.BuscarAsync("Marc");
            var porApellido = await servicio.BuscarAsync("Torres");
            var completo = await servicio.BuscarAsync("Marcos Torres");

            var resultado = Assert.Single(porNombre);
            Assert.Equal("tecnico", resultado.Tipo);
            Assert.Equal("1", resultado.Clave);
            Assert.Equal("Marcos Torres", resultado.Titulo);
            Assert.Equal("u1@t.mx", resultado.Detalle);
            Assert.Single(porApellido);
            Assert.Single(completo);
            Assert.Empty(await servicio.BuscarAsync("Marta"));   // no es técnica
        }

        [Fact]
        public async Task BuscaHerramientasPorNombreSerieOMarca()
        {
            var servicio = Servicio(c =>
            {
                Herramienta(c, 1, "Taladro", "Bosch", "SN-100");
                Herramienta(c, 2, "Martillo", "Truper", "SN-200");
            });

            Assert.Equal("1", Assert.Single(await servicio.BuscarAsync("Taladro")).Clave);
            Assert.Equal("2", Assert.Single(await servicio.BuscarAsync("SN-200")).Clave);
            var porMarca = Assert.Single(await servicio.BuscarAsync("Bosch"));
            Assert.Equal("herramienta", porMarca.Tipo);
            Assert.Equal("Taladro", porMarca.Titulo);
            Assert.Equal("Bosch · Serie SN-100", porMarca.Detalle);
        }

        [Fact]
        public async Task UnaHerramientaSinSerieMuestraSoloLaMarca()
        {
            var servicio = Servicio(c => Herramienta(c, 1, "Escalera", "Cuprum", null));

            Assert.Equal("Cuprum", Assert.Single(await servicio.BuscarAsync("Escalera")).Detalle);
        }

        [Fact]
        public async Task BuscaMaterialesPorNombreYMuestraLasExistencias()
        {
            var servicio = Servicio(c =>
            {
                c.Materiales.Add(new MaterialDePrueba { Id = 7, Codigo = "MAT-007", Nombre = "Cable UTP", UnidadMedida = "Metro", CantidadDisponible = 120, CantidadMinima = 10 });
                c.Materiales.Add(new MaterialDePrueba { Id = 8, Codigo = "MAT-008", Nombre = "Foco LED", UnidadMedida = "Pieza", CantidadDisponible = 3, CantidadMinima = 5 });
            });

            var resultado = Assert.Single(await servicio.BuscarAsync("Cable"));

            Assert.Equal("material", resultado.Tipo);
            Assert.Equal("7", resultado.Clave);
            Assert.Equal("120 Metro disponibles", resultado.Detalle);
        }

        [Fact]
        public async Task LosResultadosVienenAgrupadosPorTipoEnUnOrdenFijo()
        {
            var tecnico = new Rol { Id = 1, RolNombre = Rol.Tecnico };
            var servicio = Servicio(c =>
            {
                c.Roles.Add(tecnico);
                Material(c);
                Herramienta(c, 1, "Cable para pruebas", "X", "S1");
                Usuario(c, 1, "Cablero", "Pérez", tecnico);
                Solicitud(c, "SOL-26-001", "Cable roto");
            });

            var tipos = (await servicio.BuscarAsync("able")).Select(r => r.Tipo).ToArray();

            Assert.Equal(["solicitud", "tecnico", "herramienta", "material"], tipos);
        }

        private static void Material(AplicacionDbContext c) =>
            c.Materiales.Add(new MaterialDePrueba { Id = 1, Codigo = "M1", Nombre = "Cable", UnidadMedida = "Metro", CantidadDisponible = 1, CantidadMinima = 0 });

        [Fact]
        public async Task SinCoincidenciasDevuelveUnaListaVacia()
        {
            var servicio = Servicio(c => Solicitud(c, "SOL-26-001", "Aire"));

            Assert.Empty(await servicio.BuscarAsync("zzzz"));
        }
    }
}
