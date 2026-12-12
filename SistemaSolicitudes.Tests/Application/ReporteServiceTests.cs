using SistemaSolicitudesApplication.Common;
using SistemaSolicitudesApplication.Reportes;
using SistemaSolicitudesCore.Entidades.Catalogos;
using SistemaSolicitudesCore.Entidades.Inventario;
using SistemaSolicitudesCore.Entidades.Ordenes;
using SistemaSolicitudesCore.Entidades.Solicitudes;
using SistemaSolicitudesCore.Entidades.Usuarios;
using SistemaSolicitudesInfrastructure.Data;
using SistemaSolicitudesInfrastructure.Reportes;

namespace SistemaSolicitudes.Tests.Application
{
    // Reportes de órdenes, préstamos y consumo de materiales (RF-019)
    public class ReporteServiceTests
    {
        private const int Admin = 1, Encargado = 2, Perez = 3, Torres = 4, Ana = 5;
        private static readonly DateTime Hoy = RelojDePrueba.Ahora.Date;   // 2026-11-25

        private static (ReporteService Servicio, AplicacionDbContext Contexto) Preparar(int? usuarioId = Encargado, string? rol = Rol.JefeEjecutor)
        {
            var c = BaseDePrueba.Nueva();
            c.Roles.AddRange(new Rol { Id = 1, RolNombre = Rol.SuperAdmin }, new Rol { Id = 2, RolNombre = Rol.JefeEjecutor },
                new Rol { Id = 3, RolNombre = Rol.Tecnico }, new Rol { Id = 4, RolNombre = Rol.Solicitante });
            foreach (var (id, rolId) in new[] { (Admin, 1), (Encargado, 2), (Perez, 3), (Torres, 3), (Ana, 4) })
                c.Usuarios.Add(new Usuario { Id = id, Nombre = "U" + id, Apellido = "A" + id, Correo = $"u{id}@t.mx", Contrasena = "x", RolId = rolId, FechaCreacion = Hoy });
            c.Areas.AddRange(new Area { Id = 1, Nombre = "Mantenimiento" }, new Area { Id = 2, Nombre = "Dirección" });
            c.TiposDeServicio.Add(new TipoServicio { Id = 1, Nombre = "Eléctrico" });
            // Dónde está cada falla: la 1 en el Aula 1 (Edificio A), la 2 en el Taller (Edificio B) y la 3 en el Edificio A escrita en "Otro"
            c.Edificios.AddRange(new Edificio { Id = 1, Nombre = "Edificio A" }, new Edificio { Id = 2, Nombre = "Edificio B" });
            c.Lugares.AddRange(new Lugar { Id = 1, Nombre = "Aula 1", EdificioId = 1 }, new Lugar { Id = 2, Nombre = "Taller", EdificioId = 2 });
            c.Solicitudes.AddRange(
                Solicitud.Crear("SOL-26-001", "Falla uno", 1, Ana, TipoEjecucion.Interno, Hoy.AddDays(-9), false, 1, "Aula 1", 1),
                Solicitud.Crear("SOL-26-002", "Falla dos", 2, Ana, TipoEjecucion.Interno, Hoy.AddDays(-5), false, 2, "Taller", 2),
                Solicitud.Crear("SOL-26-003", "Falla tres", 1, Ana, TipoEjecucion.Interno, Hoy.AddDays(-60), false, 1, "Pasillo"));
            c.OrdenesDeTrabajo.AddRange(
                new OrdenDePrueba { Num_control = 1, Folio_Solicitud = "SOL-26-001", TipoServicioId = 1, TecnicoIdAsignado = Perez, FechaRealizacion = Hoy.AddDays(-8), Estado = EstadoOrden.Cerrada, MontoAutorizado = 1500m },
                new OrdenDePrueba { Num_control = 2, Folio_Solicitud = "SOL-26-002", TipoServicioId = 1, TecnicoIdAsignado = Torres, FechaRealizacion = Hoy.AddDays(-4), Estado = EstadoOrden.EnProceso },
                new OrdenDePrueba { Num_control = 3, Folio_Solicitud = "SOL-26-003", TipoServicioId = 1, TecnicoIdAsignado = Perez, FechaRealizacion = Hoy.AddDays(-59), Estado = EstadoOrden.Cerrada });
            var cable = Material.Crear("MAT-1", "Cable", "Metro", 100, 10);
            var cinta = Material.Crear("MAT-2", "Cinta", "Rollo", 50, 5);
            c.Materiales.AddRange(cable, cinta);
            var taladro = Herramienta.Crear("Taladro", "DeWalt", null, 3, 850m, Hoy.AddYears(-1), 1, 1, null, null, Hoy, Admin);
            c.Herramientas.Add(taladro);
            c.SaveChanges();
            c.OrdenMateriales.AddRange(
                new OrdenMaterialDePrueba { Num_Control = 1, MaterialId = cable.Id, Cantidad_Utilizada = 10 },
                new OrdenMaterialDePrueba { Num_Control = 1, MaterialId = cinta.Id, Cantidad_Utilizada = 2 },
                new OrdenMaterialDePrueba { Num_Control = 2, MaterialId = cable.Id, Cantidad_Utilizada = 5 });
            var devuelta = OrdenHerramienta.Prestar(1, taladro.Cod_Herramientas, 1, Perez, Hoy.AddDays(-8));
            devuelta.Devolver(Hoy.AddDays(-7), null);
            var perdida = OrdenHerramienta.Prestar(2, taladro.Cod_Herramientas, 2, Torres, Hoy.AddDays(-4));
            perdida.ReportarPerdida("Se cayó", 850m);
            perdida.Cobrar(Hoy.AddDays(-2), null);
            c.OrdenHerramientas.AddRange(devuelta, perdida);
            c.SaveChanges();
            return (new ReporteService(c, new RelojDePrueba(), new UsuarioDePrueba(usuarioId, rol), new GeneradorPdfReporte()), c);
        }

        // ---------- Acceso ----------

        [Theory]
        [InlineData(Perez, Rol.Tecnico)]
        [InlineData(Ana, Rol.Solicitante)]
        public async Task SoloElAdministradorYElEncargadoGeneranReportes(int id, string rol)
        {
            var (servicio, _) = Preparar(id, rol);

            Assert.Equal(TipoError.Prohibido, (await servicio.OrdenesAsync(new FiltroReporte())).Error);
            Assert.Equal(TipoError.Prohibido, (await servicio.PrestamosAsync(new FiltroReporte())).Error);
            Assert.Equal(TipoError.Prohibido, (await servicio.ConsumoDeMaterialesAsync(new FiltroReporte())).Error);
        }

        [Fact]
        public async Task SinSesionOConCuentaInactivaNoHayReporte()
        {
            Assert.Equal(TipoError.NoAutorizado, (await Preparar(null, null).Servicio.OrdenesAsync(new FiltroReporte())).Error);

            var (servicio, contexto) = Preparar();
            (await contexto.Usuarios.FindAsync(Encargado))!.Desactivar();
            await contexto.SaveChangesAsync();
            Assert.Equal(TipoError.NoAutorizado, (await servicio.OrdenesAsync(new FiltroReporte())).Error);
        }

        [Fact]
        public async Task ElAdministradorTambienGeneraReportes()
        {
            var (servicio, _) = Preparar(Admin, Rol.SuperAdmin);

            Assert.True((await servicio.OrdenesAsync(new FiltroReporte())).Exito);
        }

        // ---------- Órdenes ----------

        [Fact]
        public async Task SinFechasSeUsanLosUltimosTreintaDias()
        {
            var (servicio, _) = Preparar();

            var reporte = (await servicio.OrdenesAsync(new FiltroReporte())).Valor!;

            Assert.Equal((Hoy.AddDays(-30), Hoy), (reporte.Desde, reporte.Hasta));
            Assert.Equal(["1", "2"], reporte.Filas.Select(f => f[0]));   // la 3 es de hace 59 días
            Assert.Contains("Órdenes: 2", reporte.Totales);
            Assert.Contains("Cerrada: 1", reporte.Totales);
            Assert.Contains("EnProceso: 1", reporte.Totales);
            Assert.Equal("U2 A2", reporte.GeneradoPor);
        }

        [Fact]
        public async Task ElRangoIncluyeElDiaInicialYElFinalCompletos()
        {
            var (servicio, _) = Preparar();

            var reporte = (await servicio.OrdenesAsync(new FiltroReporte { Desde = Hoy.AddDays(-8), Hasta = Hoy.AddDays(-4) })).Valor!;

            Assert.Equal(["1", "2"], reporte.Filas.Select(f => f[0]));
            var unSoloDia = (await servicio.OrdenesAsync(new FiltroReporte { Desde = Hoy.AddDays(-4), Hasta = Hoy.AddDays(-4) })).Valor!;
            Assert.Equal(["2"], unSoloDia.Filas.Select(f => f[0]));
        }

        [Fact]
        public async Task FiltraPorEstadoTecnicoYArea()
        {
            var (servicio, _) = Preparar();
            var rango = new FiltroReporte { Desde = Hoy.AddDays(-90), Hasta = Hoy };

            rango.Estado = "cerrada";
            Assert.Equal(["3", "1"], (await servicio.OrdenesAsync(rango)).Valor!.Filas.Select(f => f[0]));
            rango.Estado = null;
            rango.TecnicoId = Torres;
            Assert.Equal(["2"], (await servicio.OrdenesAsync(rango)).Valor!.Filas.Select(f => f[0]));
            rango.TecnicoId = null;
            rango.AreaId = 1;
            var porArea = (await servicio.OrdenesAsync(rango)).Valor!;
            Assert.Equal(["3", "1"], porArea.Filas.Select(f => f[0]));
            Assert.Contains("Área: Mantenimiento", porArea.Filtros);
        }

        [Fact]
        public async Task LasFilasTraenLosDatosDeLaOrdenYElMonto()
        {
            var (servicio, _) = Preparar();

            var fila = (await servicio.OrdenesAsync(new FiltroReporte())).Valor!.Filas[0];

            Assert.Equal(["1", "SOL-26-001", "Eléctrico", "Mantenimiento", "U3 A3"], fila.Take(5));
            Assert.Equal("Cerrada", fila[6]);
            Assert.Contains("1,500.00", fila[9]);
        }

        [Fact]
        public async Task ValidaElRangoYElEstado()
        {
            var (servicio, _) = Preparar();

            Assert.Equal(TipoError.Invalido, (await servicio.OrdenesAsync(new FiltroReporte { Desde = Hoy, Hasta = Hoy.AddDays(-1) })).Error);
            Assert.Equal(TipoError.Invalido, (await servicio.OrdenesAsync(new FiltroReporte { Desde = Hoy.AddDays(-367), Hasta = Hoy })).Error);
            Assert.True((await servicio.OrdenesAsync(new FiltroReporte { Desde = Hoy.AddDays(-366), Hasta = Hoy })).Exito);
            Assert.Equal(TipoError.Invalido, (await servicio.OrdenesAsync(new FiltroReporte { Estado = "Rara" })).Error);
            Assert.Equal(TipoError.Invalido, (await servicio.OrdenesAsync(new FiltroReporte { Estado = "99" })).Error);
            Assert.Equal(TipoError.Invalido, (await servicio.PrestamosAsync(new FiltroReporte { Estado = "Rara" })).Error);
        }

        [Fact]
        public async Task UnaFechaFinalEnElLimiteDeDateTimeEsInvalidaYNoReventa()
        {
            var (servicio, _) = Preparar();

            Assert.Equal(TipoError.Invalido, (await servicio.OrdenesAsync(new FiltroReporte { Desde = DateTime.MaxValue.Date.AddDays(-5), Hasta = DateTime.MaxValue.Date })).Error);
        }

        [Fact]
        public async Task UnReporteConDemasiadasFilasPideAcotar()
        {
            var (servicio, contexto) = Preparar();
            for (var i = 0; i < ReporteService.MaximoFilas; i++)
                contexto.OrdenesDeTrabajo.Add(new OrdenDePrueba { Num_control = 100 + i, Folio_Solicitud = "SOL-26-001", TipoServicioId = 1, TecnicoIdAsignado = Perez, FechaRealizacion = Hoy.AddDays(-1) });
            await contexto.SaveChangesAsync();

            var resultado = await servicio.OrdenesAsync(new FiltroReporte());

            Assert.Equal(TipoError.Invalido, resultado.Error);
            Assert.Contains("máximo", resultado.Mensaje);
        }

        // ---------- Préstamos ----------

        [Fact]
        public async Task ElReporteDePrestamosTotalizaPiezasYCobros()
        {
            var (servicio, _) = Preparar();

            var reporte = (await servicio.PrestamosAsync(new FiltroReporte())).Valor!;

            Assert.Equal(2, reporte.Filas.Count);
            Assert.Contains("Préstamos: 2", reporte.Totales);
            Assert.Contains("Devuelta: 1 (1 pieza(s))", reporte.Totales);
            Assert.Contains("Cobrada: 1 (2 pieza(s))", reporte.Totales);
            Assert.Contains(reporte.Totales, t => t.StartsWith("Cobrado por pérdidas:") && t.Contains("1,700.00"));
        }

        [Fact]
        public async Task LosPrestamosSeFiltranPorEstadoTecnicoYAreaDeLaOrden()
        {
            var (servicio, _) = Preparar();

            Assert.Single((await servicio.PrestamosAsync(new FiltroReporte { Estado = "Devuelta" })).Valor!.Filas);
            Assert.Equal("U4 A4", (await servicio.PrestamosAsync(new FiltroReporte { TecnicoId = Torres })).Valor!.Filas.Single()[2]);
            Assert.Equal("1", (await servicio.PrestamosAsync(new FiltroReporte { AreaId = 1 })).Valor!.Filas.Single()[0]);
            Assert.Empty((await servicio.PrestamosAsync(new FiltroReporte { Desde = Hoy, Hasta = Hoy })).Valor!.Filas);
        }

        // ---------- Materiales ----------

        [Fact]
        public async Task ElConsumoDeMaterialesSumaPorMaterial()
        {
            var (servicio, _) = Preparar();

            var reporte = (await servicio.ConsumoDeMaterialesAsync(new FiltroReporte())).Valor!;

            Assert.Equal(3, reporte.Filas.Count);
            Assert.Contains("Cable (MAT-1): 15 Metro", reporte.Totales);
            Assert.Contains("Cinta (MAT-2): 2 Rollo", reporte.Totales);
        }

        [Fact]
        public async Task ElConsumoSeFiltraPorEstadoDeLaOrdenTecnicoYArea()
        {
            var (servicio, _) = Preparar();

            Assert.Equal(["1", "1"], (await servicio.ConsumoDeMaterialesAsync(new FiltroReporte { Estado = "Cerrada" })).Valor!.Filas.Select(f => f[0]));
            Assert.Equal(["2"], (await servicio.ConsumoDeMaterialesAsync(new FiltroReporte { TecnicoId = Torres })).Valor!.Filas.Select(f => f[0]));
            Assert.Equal(["2"], (await servicio.ConsumoDeMaterialesAsync(new FiltroReporte { AreaId = 2 })).Valor!.Filas.Select(f => f[0]));
        }

        // ---------- PDF ----------

        // ---------- Por edificio y lugar de la falla ----------

        private static string[] Ordenes(ResultadoServicio<ReporteDto> r) => r.Valor!.Filas.Select(f => f[0]).Distinct().ToArray();

        [Fact]
        public async Task LosReportesFiltranPorEdificio()
        {
            var (servicio, _) = Preparar();
            var desde = Hoy.AddDays(-70);

            Assert.Equal(new[] { "3", "1" }, Ordenes(await servicio.OrdenesAsync(new FiltroReporte { Desde = desde, EdificioId = 1 })));
            Assert.Equal(new[] { "2" }, Ordenes(await servicio.OrdenesAsync(new FiltroReporte { Desde = desde, EdificioId = 2 })));
            Assert.Equal(new[] { "1" }, Ordenes(await servicio.PrestamosAsync(new FiltroReporte { EdificioId = 1 })));
            Assert.Equal(new[] { "2" }, Ordenes(await servicio.ConsumoDeMaterialesAsync(new FiltroReporte { EdificioId = 2 })));
        }

        // La falla escrita en "Otro" no tiene lugar del catálogo: sale por su edificio, no por lugar
        [Fact]
        public async Task LosReportesFiltranPorLugar()
        {
            var (servicio, _) = Preparar();

            Assert.Equal(new[] { "1" }, Ordenes(await servicio.OrdenesAsync(new FiltroReporte { Desde = Hoy.AddDays(-70), LugarId = 1 })));
            Assert.Equal(new[] { "2" }, Ordenes(await servicio.PrestamosAsync(new FiltroReporte { LugarId = 2 })));
            Assert.Equal(new[] { "1" }, Ordenes(await servicio.ConsumoDeMaterialesAsync(new FiltroReporte { EdificioId = 1, LugarId = 1 })));
        }

        [Fact]
        public async Task ElLugarDeOtroEdificioEsInvalido()
        {
            var (servicio, _) = Preparar();
            var filtro = new FiltroReporte { EdificioId = 2, LugarId = 1 };

            foreach (var r in new[] { await servicio.OrdenesAsync(filtro), await servicio.PrestamosAsync(filtro), await servicio.ConsumoDeMaterialesAsync(filtro) })
                Assert.Equal((TipoError.Invalido, "El lugar no es de ese edificio."), (r.Error, r.Mensaje));
        }

        [Fact]
        public async Task ElEncabezadoNombraEdificioYLugar()
        {
            var (servicio, _) = Preparar();

            var filtros = (await servicio.OrdenesAsync(new FiltroReporte { EdificioId = 1, LugarId = 1 })).Valor!.Filtros;

            Assert.Contains("Edificio: Edificio A", filtros);
            Assert.Contains("Lugar: Aula 1", filtros);
        }

        [Fact]
        public async Task ElPdfEsUnPdfConNombreSinAcentosYDeLaFechaDelReporte()
        {
            var (servicio, _) = Preparar();

            var pdf = await servicio.PdfAsync(await servicio.OrdenesAsync(new FiltroReporte { Desde = Hoy.AddDays(-8), Hasta = Hoy }));

            Assert.True(pdf.Exito);
            Assert.Equal("%PDF-", System.Text.Encoding.ASCII.GetString(pdf.Valor!.Contenido, 0, 5));
            Assert.Equal($"reporte-ordenes-de-trabajo-{Hoy.AddDays(-8):yyyyMMdd}-{Hoy:yyyyMMdd}.pdf", pdf.Valor.NombreArchivo);
        }

        [Fact]
        public async Task ElPdfDeUnReporteVacioTambienSeGenera()
        {
            var (servicio, _) = Preparar();

            var pdf = await servicio.PdfAsync(await servicio.PrestamosAsync(new FiltroReporte { Desde = Hoy, Hasta = Hoy }));

            Assert.True(pdf.Exito);
            Assert.True(pdf.Valor!.Contenido.Length > 500);
        }

        [Fact]
        public async Task SiElReporteFalloElPdfDevuelveElMismoError()
        {
            var (servicio, _) = Preparar(Perez, Rol.Tecnico);

            var pdf = await servicio.PdfAsync(await servicio.OrdenesAsync(new FiltroReporte()));

            Assert.Equal(TipoError.Prohibido, pdf.Error);
        }
    }
}
