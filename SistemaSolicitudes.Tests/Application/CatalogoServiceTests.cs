using SistemaSolicitudesApplication.Catalogos;
using SistemaSolicitudesCore.Entidades.Catalogos;
using SistemaSolicitudesCore.Entidades.Usuarios;

namespace SistemaSolicitudes.Tests.Application
{
    public class CatalogoServiceTests
    {
        private static CatalogoService Servicio(Action<SistemaSolicitudesInfrastructure.Data.AplicacionDbContext> sembrar)
        {
            var contexto = BaseDePrueba.Nueva();
            sembrar(contexto);
            contexto.SaveChanges();
            return new CatalogoService(contexto);
        }

        [Fact]
        public async Task AreasYEdificiosSalenOrdenadosPorNombre()
        {
            var servicio = Servicio(c =>
            {
                c.Areas.AddRange(new Area { Id = 1, Nombre = "Sistemas" }, new Area { Id = 2, Nombre = "Dirección" });
                c.Edificios.AddRange(new Edificio { Id = 1, Nombre = "Laboratorios" }, new Edificio { Id = 2, Nombre = "Edificio A" });
            });

            Assert.Equal(["Dirección", "Sistemas"], (await servicio.ListarAreasAsync()).Select(o => o.Nombre).ToArray());
            Assert.Equal(["Edificio A", "Laboratorios"], (await servicio.ListarEdificiosAsync()).Select(o => o.Nombre).ToArray());
            Assert.Equal(2, (await servicio.ListarAreasAsync()).First().Id);
        }

        [Fact]
        public async Task LosLugaresSonSoloLosActivosDelEdificioOrdenadosPorNombre()
        {
            var servicio = Servicio(c =>
            {
                c.Edificios.AddRange(new Edificio { Id = 1, Nombre = "B" }, new Edificio { Id = 2, Nombre = "C" });
                c.Lugares.AddRange(
                    new Lugar { Id = 1, Nombre = "Aula B-102", EdificioId = 1 },
                    new Lugar { Id = 2, Nombre = "Aula B-101", EdificioId = 1 },
                    new Lugar { Id = 3, Nombre = "Bodega", EdificioId = 1, Activo = false },
                    new Lugar { Id = 4, Nombre = "Taller", EdificioId = 2 });
            });

            var lugares = await servicio.ListarLugaresAsync(1);

            Assert.Equal(["Aula B-101", "Aula B-102"], lugares.Select(o => o.Nombre).ToArray());
            Assert.Equal([2, 1], lugares.Select(o => o.Id).ToArray());
        }

        [Fact]
        public async Task UnEdificioQueNoExisteNoTieneLugares()
        {
            var servicio = Servicio(c => c.Edificios.Add(new Edificio { Id = 1, Nombre = "B" }));

            Assert.Empty(await servicio.ListarLugaresAsync(99));
        }

        [Fact]
        public async Task SoloSalenLosTiposDeServicioYCategoriasActivos()
        {
            var servicio = Servicio(c =>
            {
                c.TiposDeServicio.AddRange(
                    new TipoServicio { Id = 1, Nombre = "Redes", Activo = true },
                    new TipoServicio { Id = 2, Nombre = "Antiguo", Activo = false },
                    new TipoServicio { Id = 3, Nombre = "Electricidad", Activo = true });
                c.Categorias.AddRange(
                    new Categoria { Id = 1, Nombre = "Limpieza", Activo = true },
                    new Categoria { Id = 2, Nombre = "Descontinuada", Activo = false });
            });

            Assert.Equal(["Electricidad", "Redes"], (await servicio.ListarTiposServicioAsync()).Select(o => o.Nombre).ToArray());
            Assert.Equal(["Limpieza"], (await servicio.ListarCategoriasAsync()).Select(o => o.Nombre).ToArray());
        }

        [Fact]
        public async Task SoloSalenLosTecnicosActivosOrdenadosPorNombreYApellido()
        {
            var tecnico = new Rol { Id = 1, RolNombre = Rol.Tecnico };
            var jefe = new Rol { Id = 2, RolNombre = Rol.JefeEjecutor };
            var servicio = Servicio(c =>
            {
                c.Roles.AddRange(tecnico, jefe);
                Usuario(c, 1, "Beto", "Zamora", tecnico, true);
                Usuario(c, 2, "Ana", "Pérez", tecnico, true);
                Usuario(c, 3, "Ana", "López", tecnico, true);
                Usuario(c, 4, "Carlos", "Inactivo", tecnico, false);
                Usuario(c, 5, "Laura", "Jefa", jefe, true);
            });

            var tecnicos = await servicio.ListarTecnicosAsync();

            Assert.Equal(["Ana López", "Ana Pérez", "Beto Zamora"], tecnicos.Select(t => t.Nombre).ToArray());
        }

        private static void Usuario(SistemaSolicitudesInfrastructure.Data.AplicacionDbContext c, int id, string nombre, string apellido, Rol rol, bool activo) =>
            c.Usuarios.Add(new SistemaSolicitudesCore.Entidades.Usuarios.Usuario
            {
                Id = id, Nombre = nombre, Apellido = apellido, Rol = rol, RolId = rol.Id, activo = activo, FechaCreacion = RelojDePrueba.Ahora
            });
    }
}
