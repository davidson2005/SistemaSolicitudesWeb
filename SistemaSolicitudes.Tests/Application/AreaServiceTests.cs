using SistemaSolicitudesApplication.Areas;
using SistemaSolicitudesApplication.Common;
using SistemaSolicitudesCore.Entidades.Catalogos;
using SistemaSolicitudesCore.Entidades.Usuarios;
using SistemaSolicitudesInfrastructure.Data;

namespace SistemaSolicitudes.Tests.Application
{
    public class AreaServiceTests
    {
        private static readonly DateTime Ahora = RelojDePrueba.Ahora;

        private static void Usuario(AplicacionDbContext c, int id, string nombre, int? areaId, bool activo = true) =>
            c.Usuarios.Add(new Usuario { Id = id, Nombre = nombre, Apellido = "Prueba", AreaId = areaId, activo = activo, FechaCreacion = Ahora });

        // Árbol: 1 Dirección > 2 Sistemas > 3 Redes; 4 Mantenimiento (raíz). Edificio 1.
        private static (AreaService Servicio, AplicacionDbContext Contexto) Preparar()
        {
            var contexto = BaseDePrueba.Nueva();
            contexto.Edificios.Add(new Edificio { Id = 1, Nombre = "Edificio A" });
            contexto.Areas.AddRange(
                new Area { Id = 1, Nombre = "Dirección", EdificioId = 1 },
                new Area { Id = 2, Nombre = "Sistemas", AreaPadreId = 1 },
                new Area { Id = 3, Nombre = "Redes", AreaPadreId = 2 },
                new Area { Id = 4, Nombre = "Mantenimiento" });
            Usuario(contexto, 10, "Ana", 3);
            Usuario(contexto, 11, "Beto", 3);
            Usuario(contexto, 12, "Carla", 3, activo: false);
            Usuario(contexto, 13, "Dani", 2);
            Usuario(contexto, 14, "Eva", 4);
            Usuario(contexto, 15, "SinArea", null);
            contexto.SaveChanges();
            return (new AreaService(contexto), contexto);
        }

        private static GuardarAreaDto Datos(string nombre = "Nueva", int? edificio = null, int? padre = null) =>
            new() { Nombre = nombre, EdificioId = edificio, AreaPadreId = padre };

        // ---------- Listar ----------

        [Fact]
        public async Task ListarDevuelveLasAreasPorNombreConEdificioJefeYPersonasActivas()
        {
            var (servicio, contexto) = Preparar();
            contexto.Areas.Single(a => a.Id == 3).JefeId = 10;
            contexto.SaveChanges();

            var areas = await servicio.ListarAsync();

            Assert.Equal(["Dirección", "Mantenimiento", "Redes", "Sistemas"], areas.Select(a => a.Nombre).ToArray());
            var direccion = areas.Single(a => a.Id == 1);
            Assert.Equal("Edificio A", direccion.Edificio);
            Assert.Null(direccion.AreaPadreId);
            var redes = areas.Single(a => a.Id == 3);
            Assert.Equal(2, redes.AreaPadreId);
            Assert.Equal(10, redes.JefeId);
            Assert.Equal("Ana Prueba", redes.Jefe);
            Assert.Equal(2, redes.Personas);    // Ana y Beto; Carla está inactiva
            Assert.Equal(0, direccion.Personas);
        }

        // ---------- Crear ----------

        [Fact]
        public async Task CrearGuardaElAreaConElNombreRecortado()
        {
            var (servicio, contexto) = Preparar();

            var resultado = await servicio.CrearAsync(Datos("  Cómputo  ", edificio: 1, padre: 2));

            Assert.True(resultado.Exito);
            Assert.Equal("Cómputo", resultado.Valor!.Nombre);
            Assert.Equal("Edificio A", resultado.Valor.Edificio);
            Assert.Equal(2, resultado.Valor.AreaPadreId);
            Assert.Equal(5, contexto.Areas.Count());
        }

        [Fact]
        public async Task SePuedeCrearUnAreaRaizSinEdificio()
        {
            var (servicio, _) = Preparar();

            var resultado = await servicio.CrearAsync(Datos());

            Assert.True(resultado.Exito);
            Assert.Null(resultado.Valor!.AreaPadreId);
            Assert.Null(resultado.Valor.EdificioId);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("    ")]
        public async Task ElNombreEsObligatorio(string? nombre)
        {
            var (servicio, contexto) = Preparar();

            Assert.Equal(TipoError.Invalido, (await servicio.CrearAsync(Datos(nombre!))).Error);
            Assert.Equal(4, contexto.Areas.Count());
        }

        [Fact]
        public async Task ElNombreDe50CaracteresSeAceptaYElDe51No()
        {
            var (servicio, _) = Preparar();

            Assert.Equal(TipoError.Invalido, (await servicio.CrearAsync(Datos(new string('a', 51)))).Error);
            Assert.True((await servicio.CrearAsync(Datos(new string('a', 50)))).Exito);
        }

        [Fact]
        public async Task UnEdificioQueNoExisteSeRechaza()
        {
            var (servicio, _) = Preparar();

            Assert.Equal(TipoError.Invalido, (await servicio.CrearAsync(Datos(edificio: 99))).Error);
        }

        [Fact]
        public async Task UnAreaSuperiorQueNoExisteSeRechaza()
        {
            var (servicio, _) = Preparar();

            Assert.Equal(TipoError.Invalido, (await servicio.CrearAsync(Datos(padre: 99))).Error);
        }

        // ---------- Actualizar ----------

        [Fact]
        public async Task ActualizarUnAreaQueNoExisteEsNoEncontrado()
        {
            var (servicio, _) = Preparar();

            Assert.Equal(TipoError.NoEncontrado, (await servicio.ActualizarAsync(99, Datos())).Error);
        }

        [Fact]
        public async Task ActualizarCambiaNombreEdificioYAreaSuperior()
        {
            var (servicio, _) = Preparar();

            var resultado = await servicio.ActualizarAsync(4, Datos(" Servicios ", edificio: 1, padre: 1));

            Assert.True(resultado.Exito);
            Assert.Equal("Servicios", resultado.Valor!.Nombre);
            Assert.Equal(1, resultado.Valor.EdificioId);
            Assert.Equal(1, resultado.Valor.AreaPadreId);
        }

        [Fact]
        public async Task UnAreaNoPuedeQuedarDentroDeSiMisma()
        {
            var (servicio, _) = Preparar();

            Assert.Equal(TipoError.Conflicto, (await servicio.ActualizarAsync(2, Datos("Sistemas", padre: 2))).Error);
        }

        [Fact]
        public async Task UnAreaNoPuedeQuedarDentroDeUnaDeSusSubareas()
        {
            var (servicio, contexto) = Preparar();

            // Dirección (1) bajo Redes (3), que está dentro de Dirección
            var resultado = await servicio.ActualizarAsync(1, Datos("Dirección", padre: 3));

            Assert.Equal(TipoError.Conflicto, resultado.Error);
            Assert.Null(contexto.Areas.AsEnumerable().Single(a => a.Id == 1).AreaPadreId);
        }

        [Fact]
        public async Task EditarSoloElNombreNoRevisaElArbolAunqueYaTengaUnCicloViejo()
        {
            var (servicio, contexto) = Preparar();
            contexto.Areas.AddRange(new Area { Id = 20, Nombre = "A", AreaPadreId = 21 }, new Area { Id = 21, Nombre = "B", AreaPadreId = 20 });
            contexto.SaveChanges();

            var resultado = await servicio.ActualizarAsync(20, Datos("A renombrada", padre: 21));

            Assert.True(resultado.Exito);
        }

        [Fact]
        public async Task LaJerarquiaTieneComoMaximo20Niveles()
        {
            var (servicio, contexto) = Preparar();
            // Cadena de 20 niveles: 101 es raíz y 120 es la más profunda
            for (var i = 101; i <= 120; i++)
                contexto.Areas.Add(new Area { Id = i, Nombre = $"Nivel {i}", AreaPadreId = i == 101 ? null : i - 1 });
            contexto.SaveChanges();

            Assert.Equal(TipoError.Conflicto, (await servicio.CrearAsync(Datos("Nivel 21", padre: 120))).Error);
            Assert.True((await servicio.CrearAsync(Datos("Nivel 20", padre: 119))).Exito);
        }

        [Fact]
        public async Task AlMoverUnAreaTambienCuentanLosNivelesDeSusSubareas()
        {
            var (servicio, contexto) = Preparar();
            // Cadena de 19 niveles (101..119) y, aparte, un área con una subárea (130 > 131)
            for (var i = 101; i <= 119; i++)
                contexto.Areas.Add(new Area { Id = i, Nombre = $"Nivel {i}", AreaPadreId = i == 101 ? null : i - 1 });
            contexto.Areas.AddRange(new Area { Id = 130, Nombre = "Con hija" }, new Area { Id = 131, Nombre = "Hija", AreaPadreId = 130 });
            contexto.SaveChanges();

            // 19 niveles + el área + su hija = 21
            Assert.Equal(TipoError.Conflicto, (await servicio.ActualizarAsync(130, Datos("Con hija", padre: 119))).Error);
            // Bajo el nivel 18: 18 + 1 + 1 = 20
            Assert.True((await servicio.ActualizarAsync(130, Datos("Con hija", padre: 118))).Exito);
        }

        [Fact]
        public async Task NoSeMueveUnAreaSiSuJefeDejariaDePertenecerALaQueDirige()
        {
            var (servicio, contexto) = Preparar();
            // Ana trabaja en Redes (3), dentro de Dirección (1) de la que es jefa
            contexto.Areas.Single(a => a.Id == 1).JefeId = 10;
            contexto.SaveChanges();

            var resultado = await servicio.ActualizarAsync(3, Datos("Redes"));   // Redes pasa a ser raíz

            Assert.Equal(TipoError.Conflicto, resultado.Error);
            Assert.Contains("Ana Prueba", resultado.Mensaje);
            Assert.Contains("Dirección", resultado.Mensaje);
            Assert.Equal(2, contexto.Areas.AsEnumerable().Single(a => a.Id == 3).AreaPadreId);
        }

        [Fact]
        public async Task SiElJefeSigueDentroDelAreaElCambioSePermite()
        {
            var (servicio, contexto) = Preparar();
            contexto.Areas.Single(a => a.Id == 1).JefeId = 10;
            contexto.SaveChanges();

            // Sistemas (2) pasa a ser raíz, pero Redes (3) sigue debajo de Sistemas, no de Dirección:
            // Ana quedaría fuera de Dirección, así que también se rechaza
            Assert.Equal(TipoError.Conflicto, (await servicio.ActualizarAsync(2, Datos("Sistemas"))).Error);
            // Mover Mantenimiento (4) no afecta a nadie
            Assert.True((await servicio.ActualizarAsync(4, Datos("Mantenimiento", padre: 1))).Exito);
        }

        // ---------- AsignarJefe ----------

        [Fact]
        public async Task AsignarJefeEnUnAreaQueNoExisteEsNoEncontrado()
        {
            var (servicio, _) = Preparar();

            Assert.Equal(TipoError.NoEncontrado, (await servicio.AsignarJefeAsync(99, 10)).Error);
        }

        [Fact]
        public async Task ElJefeDebeExistir()
        {
            var (servicio, _) = Preparar();

            Assert.Equal(TipoError.Invalido, (await servicio.AsignarJefeAsync(3, 99)).Error);
        }

        [Fact]
        public async Task ElJefeDebeEstarActivo()
        {
            var (servicio, contexto) = Preparar();

            Assert.Equal(TipoError.Invalido, (await servicio.AsignarJefeAsync(3, 12)).Error);
            Assert.Null(contexto.Areas.AsEnumerable().Single(a => a.Id == 3).JefeId);
        }

        [Theory]
        [InlineData(14)]   // trabaja en otra área
        [InlineData(15)]   // no tiene área
        public async Task ElJefeDebePertenecerAlAreaOASusSubareas(int usuarioId)
        {
            var (servicio, _) = Preparar();

            Assert.Equal(TipoError.Conflicto, (await servicio.AsignarJefeAsync(3, usuarioId)).Error);
        }

        [Fact]
        public async Task ElJefeDeUnAreaPuedeTrabajarEnUnaSubarea()
        {
            var (servicio, _) = Preparar();

            // Ana trabaja en Redes (3), subárea de Dirección (1)
            var resultado = await servicio.AsignarJefeAsync(1, 10);

            Assert.True(resultado.Exito);
            Assert.Equal(10, resultado.Valor!.JefeId);
            Assert.Equal("Ana Prueba", resultado.Valor.Jefe);
        }

        [Fact]
        public async Task ElJefeDeUnaSubareaNoPuedeVenirDeUnAreaSuperior()
        {
            var (servicio, _) = Preparar();

            // Dani trabaja en Sistemas (2), que es la superior de Redes (3)
            Assert.Equal(TipoError.Conflicto, (await servicio.AsignarJefeAsync(3, 13)).Error);
        }

        [Fact]
        public async Task AsignarJefeNuloQuitaAlJefe()
        {
            var (servicio, contexto) = Preparar();
            await servicio.AsignarJefeAsync(3, 10);

            var resultado = await servicio.AsignarJefeAsync(3, null);

            Assert.True(resultado.Exito);
            Assert.Null(resultado.Valor!.JefeId);
            Assert.Null(contexto.Areas.AsEnumerable().Single(a => a.Id == 3).JefeId);
        }
    }
}
