using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using SistemaSolicitudesApplication.Auditoria;
using SistemaSolicitudesApplication.Catalogos;
using SistemaSolicitudesApplication.Common;
using SistemaSolicitudesApplication.Common.Interfaces;
using SistemaSolicitudesCore.Entidades.Auditoria;
using SistemaSolicitudesCore.Entidades.Catalogos;
using SistemaSolicitudesCore.Entidades.Inventario;
using SistemaSolicitudesCore.Entidades.Solicitudes;
using SistemaSolicitudesCore.Entidades.Usuarios;
using SistemaSolicitudesInfrastructure.Data;

namespace SistemaSolicitudes.Tests.Application
{
    // Administración de catálogos (RF-004) y consulta de la bitácora (RF-027)
    public class CatalogosYBitacoraTests
    {
        private const int Admin = 1, Encargado = 2;
        private static readonly DateTime Ahora = RelojDePrueba.Ahora;

        private static (AplicacionDbContext C, CatalogoAdminService S) Preparar(int usuario = Admin, string rol = Rol.SuperAdmin)
        {
            var c = BaseDePrueba.Nueva();
            c.Roles.AddRange(new Rol { Id = 1, RolNombre = Rol.SuperAdmin }, new Rol { Id = 2, RolNombre = Rol.JefeEjecutor });
            c.Usuarios.AddRange(
                new Usuario { Id = Admin, Nombre = "Ad", Apellido = "Min", Correo = "a@t.mx", Contrasena = "x", RolId = 1, FechaCreacion = Ahora },
                new Usuario { Id = Encargado, Nombre = "En", Apellido = "Cargado", Correo = "e@t.mx", Contrasena = "x", RolId = 2, FechaCreacion = Ahora });
            c.SaveChanges();
            return (c, new CatalogoAdminService(c, new RelojDePrueba(), new UsuarioDePrueba(usuario, rol)));
        }

        [Fact]
        public async Task SoloElAdministradorAdministraLosCatalogos()
        {
            var (c, s) = Preparar(Encargado, Rol.JefeEjecutor);

            Assert.Equal(TipoError.Prohibido, (await s.ListarAsync("edificios")).Error);
            Assert.Equal(TipoError.Prohibido, (await s.CrearAsync("edificios", new GuardarCatalogoDto { Nombre = "A" })).Error);
            Assert.Equal(TipoError.Prohibido, (await s.EliminarAsync("edificios", 1)).Error);
            Assert.Empty(c.Edificios);
        }

        [Theory]
        [InlineData("otros")]
        [InlineData("")]
        [InlineData(null)]
        public async Task UnCatalogoQueNoExisteEsNoEncontrado(string? catalogo)
        {
            var (_, s) = Preparar();

            Assert.Equal(TipoError.NoEncontrado, (await s.ListarAsync(catalogo!)).Error);
            Assert.Equal(TipoError.NoEncontrado, (await s.CrearAsync(catalogo!, new GuardarCatalogoDto { Nombre = "A" })).Error);
            Assert.Equal(TipoError.NoEncontrado, (await s.EliminarAsync(catalogo!, 1)).Error);
        }

        [Fact]
        public async Task CreaUnEdificioConSusDatosYDejaBitacora()
        {
            var (c, s) = Preparar();

            var r = await s.CrearAsync("Edificios", new GuardarCatalogoDto { Nombre = " Edificio A ", Ubicacion = " Norte ", Descripcion = "  " });

            Assert.Equal(("Edificio A", "Norte", null), (r.Valor!.Nombre, r.Valor.Ubicacion, r.Valor.Descripcion));
            var registro = await c.Bitacora.SingleAsync();
            Assert.Equal((EntidadBitacora.Catalogo, $"edificios:{r.Valor.Id}", AccionBitacora.CatalogoCreado, Admin), (registro.Entidad, registro.Clave, registro.Accion, registro.UsuarioId));
        }

        [Fact]
        public async Task LosTiposYLasCategoriasNacenActivosYSePuedenDesactivar()
        {
            var (_, s) = Preparar();
            var tipo = (await s.CrearAsync("tipos-servicio", new GuardarCatalogoDto { Nombre = "Plomería" })).Valor!;
            var categoria = (await s.CrearAsync("categorias", new GuardarCatalogoDto { Nombre = "Pinturas", Activo = false })).Valor!;

            Assert.True(tipo.Activo);
            Assert.False(categoria.Activo);
            var cambiado = await s.ActualizarAsync("tipos-servicio", tipo.Id, new GuardarCatalogoDto { Nombre = "Plomería general", Activo = false });
            Assert.Equal(("Plomería general", false), (cambiado.Valor!.Nombre, cambiado.Valor.Activo));
            // Sin mandar Activo se conserva el que tenía
            Assert.False((await s.ActualizarAsync("tipos-servicio", tipo.Id, new GuardarCatalogoDto { Nombre = "Plomería" })).Valor!.Activo);
        }

        [Fact]
        public async Task LosCatalogosSinActivoNoLoMuestran()
        {
            var (_, s) = Preparar();

            var condicion = (await s.CrearAsync("condiciones", new GuardarCatalogoDto { Nombre = "Buena", Activo = false })).Valor!;
            var estado = (await s.CrearAsync("estados", new GuardarCatalogoDto { Nombre = "Activa" })).Valor!;

            Assert.Null(condicion.Activo);
            Assert.Null(estado.Activo);
        }

        [Theory]
        [InlineData("edificios", 50)]
        [InlineData("tipos-servicio", 50)]
        [InlineData("categorias", 50)]
        [InlineData("condiciones", 20)]
        [InlineData("estados", 20)]
        public async Task ValidaElNombreSuLargoYQueNoSeRepita(string catalogo, int maximo)
        {
            var (c, s) = Preparar();
            await s.CrearAsync(catalogo, new GuardarCatalogoDto { Nombre = "Uno" });

            Assert.Equal(TipoError.Invalido, (await s.CrearAsync(catalogo, new GuardarCatalogoDto { Nombre = "  " })).Error);
            Assert.Equal(TipoError.Invalido, (await s.CrearAsync(catalogo, new GuardarCatalogoDto { Nombre = new string('a', maximo + 1) })).Error);
            Assert.True((await s.CrearAsync(catalogo, new GuardarCatalogoDto { Nombre = new string('a', maximo) })).Exito);
            Assert.Equal(TipoError.Conflicto, (await s.CrearAsync(catalogo, new GuardarCatalogoDto { Nombre = "UNO" })).Error);
            Assert.Equal(2, (await s.ListarAsync(catalogo)).Valor!.Count);
        }

        [Fact]
        public async Task EditarPermiteConservarSuPropioNombreYNoTomarElDeOtro()
        {
            var (_, s) = Preparar();
            var uno = (await s.CrearAsync("categorias", new GuardarCatalogoDto { Nombre = "Uno" })).Valor!;
            await s.CrearAsync("categorias", new GuardarCatalogoDto { Nombre = "Dos" });

            Assert.True((await s.ActualizarAsync("categorias", uno.Id, new GuardarCatalogoDto { Nombre = "UNO" })).Exito);
            Assert.Equal(TipoError.Conflicto, (await s.ActualizarAsync("categorias", uno.Id, new GuardarCatalogoDto { Nombre = "dos" })).Error);
            Assert.Equal(TipoError.NoEncontrado, (await s.ActualizarAsync("categorias", 99, new GuardarCatalogoDto { Nombre = "Tres" })).Error);
        }

        [Fact]
        public async Task ElCambioDeNombreQuedaEnLaBitacora()
        {
            var (c, s) = Preparar();
            var e = (await s.CrearAsync("edificios", new GuardarCatalogoDto { Nombre = "A" })).Valor!;

            await s.ActualizarAsync("edificios", e.Id, new GuardarCatalogoDto { Nombre = "B" });

            Assert.Contains(await c.Bitacora.ToListAsync(), b => b.Accion == AccionBitacora.CatalogoActualizado && b.Detalle == "A -> B");
        }

        [Fact]
        public async Task LoQueYaSeUsaNoSeEliminaYLoQueNoSeUsaSi()
        {
            var (c, s) = Preparar();
            var enUso = (await s.CrearAsync("edificios", new GuardarCatalogoDto { Nombre = "Usado" })).Valor!;
            var libre = (await s.CrearAsync("edificios", new GuardarCatalogoDto { Nombre = "Libre" })).Valor!;
            c.Areas.Add(new Area { Id = 1, Nombre = "Taller", EdificioId = enUso.Id });
            await c.SaveChangesAsync();

            Assert.Equal(1, (await s.ListarAsync("edificios")).Valor!.Single(i => i.Id == enUso.Id).EnUso);
            Assert.Equal(TipoError.Conflicto, (await s.EliminarAsync("edificios", enUso.Id)).Error);
            Assert.True((await s.EliminarAsync("edificios", libre.Id)).Exito);
            Assert.Single(c.Edificios);
            Assert.Contains(await c.Bitacora.ToListAsync(), b => b.Accion == AccionBitacora.CatalogoEliminado && b.Detalle == "Libre");
            Assert.Equal(TipoError.NoEncontrado, (await s.EliminarAsync("edificios", libre.Id)).Error);
        }

        // ---------- Lugares (cada uno dentro de un edificio) ----------

        private static async Task<(int A, int B)> DosEdificios(CatalogoAdminService s) =>
            ((await s.CrearAsync("edificios", new GuardarCatalogoDto { Nombre = "Edificio A" })).Valor!.Id,
             (await s.CrearAsync("edificios", new GuardarCatalogoDto { Nombre = "Edificio B" })).Valor!.Id);

        private static GuardarCatalogoDto Lugar(string nombre, int? edificioId, bool? activo = null) =>
            new() { Nombre = nombre, EdificioId = edificioId, Activo = activo };

        private static void SolicitudEn(AplicacionDbContext c, int edificioId, int lugarId)
        {
            c.Areas.Add(new Area { Id = 50, Nombre = "Sistemas" });
            c.Solicitudes.Add(Solicitud.Crear("SOL-26-001", "Falla", 50, Admin, SistemaSolicitudesCore.Entidades.Ordenes.TipoEjecucion.Interno,
                Ahora, requiereAprobacion: false, edificioId, "Aula 1", lugarId));
            c.SaveChanges();
        }

        [Fact]
        public async Task CreaUnLugarEnSuEdificioYLoListaConElNombreDelEdificio()
        {
            var (c, s) = Preparar();
            var (a, _) = await DosEdificios(s);

            var r = await s.CrearAsync("lugares", Lugar(" Aula 1 ", a));

            Assert.True(r.Exito);
            var item = Assert.Single((await s.ListarAsync("lugares")).Valor!);
            Assert.Equal(("Aula 1", (int?)a, "Edificio A", (bool?)true), (item.Nombre, item.EdificioId, item.Edificio, item.Activo));
            Assert.Contains(await c.Bitacora.ToListAsync(), b => b.Clave == $"lugares:{r.Valor!.Id}" && b.Accion == AccionBitacora.CatalogoCreado);
        }

        [Fact]
        public async Task UnLugarNecesitaUnEdificioQueExista()
        {
            var (_, s) = Preparar();

            var sinEdificio = await s.CrearAsync("lugares", Lugar("Aula 1", null));
            var inexistente = await s.CrearAsync("lugares", Lugar("Aula 1", 99));

            Assert.Equal((TipoError.Invalido, "Selecciona el edificio del lugar."), (sinEdificio.Error, sinEdificio.Mensaje));
            Assert.Equal((TipoError.Invalido, "El edificio seleccionado no existe."), (inexistente.Error, inexistente.Mensaje));
        }

        [Fact]
        public async Task ElNombreDelLugarNoSeRepiteEnElMismoEdificioPeroSiEnOtro()
        {
            var (_, s) = Preparar();
            var (a, b) = await DosEdificios(s);
            await s.CrearAsync("lugares", Lugar("Aula 1", a));

            Assert.Equal(TipoError.Conflicto, (await s.CrearAsync("lugares", Lugar(" aula 1 ", a))).Error);
            Assert.True((await s.CrearAsync("lugares", Lugar("Aula 1", b))).Exito);
            Assert.Equal(TipoError.Invalido, (await s.CrearAsync("lugares", Lugar(new string('a', 101), a))).Error);
            Assert.True((await s.CrearAsync("lugares", Lugar(new string('a', 100), a))).Exito);
        }

        [Fact]
        public async Task UnLugarEnUsoNoSeEliminaSeDesactivaYNoCambiaDeEdificio()
        {
            var (c, s) = Preparar();
            var (a, b) = await DosEdificios(s);
            var lugar = (await s.CrearAsync("lugares", Lugar("Aula 1", a))).Valor!;
            SolicitudEn(c, a, lugar.Id);

            Assert.Equal(1, (await s.ListarAsync("lugares")).Valor!.Single().EnUso);
            Assert.Equal(TipoError.Conflicto, (await s.EliminarAsync("lugares", lugar.Id)).Error);
            Assert.Equal(TipoError.Conflicto, (await s.ActualizarAsync("lugares", lugar.Id, Lugar("Aula 1", b))).Error);
            var desactivado = await s.ActualizarAsync("lugares", lugar.Id, Lugar("Aula 1", a, activo: false));
            Assert.Equal(false, desactivado.Valor!.Activo);
        }

        [Fact]
        public async Task UnLugarSinUsoCambiaDeEdificioYSeElimina()
        {
            var (c, s) = Preparar();
            var (a, b) = await DosEdificios(s);
            var lugar = (await s.CrearAsync("lugares", Lugar("Aula 1", a))).Valor!;

            Assert.Equal(b, (await s.ActualizarAsync("lugares", lugar.Id, Lugar("Aula 1", b))).Valor!.EdificioId);
            Assert.True((await s.EliminarAsync("lugares", lugar.Id)).Exito);
            Assert.Empty(c.Lugares);
        }

        [Fact]
        public async Task UnEdificioConLugaresCuentaComoEnUso()
        {
            var (_, s) = Preparar();
            var (a, _) = await DosEdificios(s);
            await s.CrearAsync("lugares", Lugar("Aula 1", a));

            Assert.Equal(1, (await s.ListarAsync("edificios")).Valor!.Single(i => i.Id == a).EnUso);
            var eliminar = await s.EliminarAsync("edificios", a);
            Assert.Equal(TipoError.Conflicto, eliminar.Error);
            // Quien lo intenta tiene que saber que también cuentan los lugares, no solo áreas y solicitudes
            Assert.Contains("lugares", eliminar.Mensaje);
        }

        [Fact]
        public async Task MoverUnLugarDeEdificioYDesactivarloQuedaEnLaBitacora()
        {
            var (c, s) = Preparar();
            var (a, b) = await DosEdificios(s);
            var lugar = (await s.CrearAsync("lugares", Lugar("Aula 1", a))).Valor!;

            await s.ActualizarAsync("lugares", lugar.Id, Lugar("Aula 1", b));
            await s.ActualizarAsync("lugares", lugar.Id, Lugar("Aula 1", b, activo: false));

            var detalles = (await c.Bitacora.Where(x => x.Accion == AccionBitacora.CatalogoActualizado).OrderBy(x => x.Id).ToListAsync()).Select(x => x.Detalle).ToArray();
            Assert.Equal(new[] { "Aula 1; edificio: Edificio A -> Edificio B", "Aula 1; desactivado" }, detalles);
        }

        [Fact]
        public async Task DesactivarUnTipoDeServicioQuedaEnLaBitacora()
        {
            var (c, s) = Preparar();
            var tipo = (await s.CrearAsync("tipos-servicio", new GuardarCatalogoDto { Nombre = "Pintura" })).Valor!;

            await s.ActualizarAsync("tipos-servicio", tipo.Id, new GuardarCatalogoDto { Nombre = "Pintura", Activo = false });
            await s.ActualizarAsync("tipos-servicio", tipo.Id, new GuardarCatalogoDto { Nombre = "Pinturas", Activo = true });

            var detalles = (await c.Bitacora.Where(x => x.Accion == AccionBitacora.CatalogoActualizado).OrderBy(x => x.Id).ToListAsync()).Select(x => x.Detalle).ToArray();
            Assert.Equal(new[] { "Pintura; desactivado", "Pintura -> Pinturas; activado" }, detalles);
        }

        [Fact]
        public async Task UnTipoDeServicioEnUsoSeDesactivaEnLugarDeEliminarse()
        {
            var (c, s) = Preparar();
            var tipo = (await s.CrearAsync("tipos-servicio", new GuardarCatalogoDto { Nombre = "Eléctrico" })).Valor!;
            c.OrdenesDeTrabajo.Add(new OrdenDePrueba { Num_control = 1, Folio_Solicitud = "SOL-26-001", TipoServicioId = tipo.Id });
            await c.SaveChangesAsync();

            var r = await s.EliminarAsync("tipos-servicio", tipo.Id);

            Assert.Equal(TipoError.Conflicto, r.Error);
            Assert.Contains("Desactívalo", r.Mensaje);
        }

        [Fact]
        public async Task LasCategoriasCondicionesYEstadosCuentanSusUsos()
        {
            var (c, s) = Preparar();
            var cat = (await s.CrearAsync("categorias", new GuardarCatalogoDto { Nombre = "Limpieza" })).Valor!;
            var con = (await s.CrearAsync("condiciones", new GuardarCatalogoDto { Nombre = "Buena" })).Valor!;
            var est = (await s.CrearAsync("estados", new GuardarCatalogoDto { Nombre = "Reparación" })).Valor!;
            c.Materiales.Add(Material.Crear("M-1", "Cloro", "Litro", 1, 1, cat.Id));
            c.Herramientas.Add(Herramienta.Crear("Taladro", "M", null, 1, 1m, Ahora, con.Id, est.Id, null, cat.Id, Ahora, Admin));
            await c.SaveChangesAsync();

            Assert.Equal(2, (await s.ListarAsync("categorias")).Valor!.Single().EnUso);
            Assert.Equal(1, (await s.ListarAsync("condiciones")).Valor!.Single().EnUso);
            Assert.Equal(1, (await s.ListarAsync("estados")).Valor!.Single().EnUso);
            Assert.Equal(TipoError.Conflicto, (await s.EliminarAsync("condiciones", con.Id)).Error);
            Assert.Equal(TipoError.Conflicto, (await s.EliminarAsync("estados", est.Id)).Error);
        }

        [Fact]
        public async Task ElEstadoActivaNoSeRenombraNiSeElimina()
        {
            var (_, s) = Preparar();
            var activa = (await s.CrearAsync("estados", new GuardarCatalogoDto { Nombre = Herramienta.EstadoActiva })).Valor!;

            Assert.Equal(TipoError.Conflicto, (await s.ActualizarAsync("estados", activa.Id, new GuardarCatalogoDto { Nombre = "Disponible" })).Error);
            Assert.Equal(TipoError.Conflicto, (await s.EliminarAsync("estados", activa.Id)).Error);
            Assert.Equal(TipoError.Conflicto, (await s.ActualizarAsync("estados", activa.Id, new GuardarCatalogoDto { Nombre = "ACTIVA" })).Error);   // los préstamos comparan el nombre exacto
            Assert.True((await s.ActualizarAsync("estados", activa.Id, new GuardarCatalogoDto { Nombre = Herramienta.EstadoActiva })).Exito);
        }

        [Fact]
        public async Task UnaCuentaDesactivadaConTokenViejoNoAdministraCatalogos()
        {
            var (c, s) = Preparar();
            (await c.Usuarios.FindAsync(Admin))!.Desactivar();
            await c.SaveChangesAsync();

            Assert.Equal(TipoError.NoAutorizado, (await s.CrearAsync("edificios", new GuardarCatalogoDto { Nombre = "A" })).Error);
        }

        // ---------- Bitácora ----------

        private sealed class PurgaDePrueba : IPurgaBitacora
        {
            public Task<ResultadoServicio<int>> PurgarBitacoraAsync(int usuarioId, string motivo) => Task.FromResult(ResultadoServicio<int>.Ok(0));
        }

        private static async Task<(AplicacionDbContext C, BitacoraService S)> ConBitacora(int usuario = Admin, string rol = Rol.SuperAdmin)
        {
            var (c, _) = Preparar();
            for (var i = 0; i < 5; i++)
                c.Bitacora.Add(RegistroBitacora.Crear(i % 2 == 0 ? EntidadBitacora.Orden : EntidadBitacora.Solicitud, i % 2 == 0 ? "12" : "SOL-26-001",
                    i < 3 ? AccionBitacora.Creada : AccionBitacora.Rechazada, i == 4 ? Encargado : Admin, Ahora.AddDays(i)));
            await c.SaveChangesAsync();
            return (c, new BitacoraService(c, new PurgaDePrueba(), new UsuarioDePrueba(usuario, rol), NullLogger<BitacoraService>.Instance));
        }

        [Fact]
        public async Task LaBitacoraSeConsultaDelMasNuevoAlMasViejoConNombreDeQuienActuo()
        {
            var (_, s) = await ConBitacora();

            var pagina = (await s.ConsultarAsync(new FiltroBitacora())).Valor!;

            Assert.Equal(5, pagina.Total);
            Assert.Equal(Ahora.AddDays(4), pagina.Datos[0].Fecha);
            Assert.Equal("En Cargado", pagina.Datos[0].Usuario);
            Assert.True(pagina.Datos.Zip(pagina.Datos.Skip(1)).All(p => p.First.Fecha >= p.Second.Fecha));
        }

        [Fact]
        public async Task LaBitacoraSeFiltraPorEntidadClaveAccionUsuarioYFechas()
        {
            var (_, s) = await ConBitacora();

            Assert.Equal(3, (await s.ConsultarAsync(new FiltroBitacora { Entidad = EntidadBitacora.Orden })).Valor!.Total);
            Assert.Equal(2, (await s.ConsultarAsync(new FiltroBitacora { Clave = "SOL-26-001" })).Valor!.Total);
            Assert.Equal(2, (await s.ConsultarAsync(new FiltroBitacora { Accion = AccionBitacora.Rechazada })).Valor!.Total);
            Assert.Equal(1, (await s.ConsultarAsync(new FiltroBitacora { UsuarioId = Encargado })).Valor!.Total);
            Assert.Equal(2, (await s.ConsultarAsync(new FiltroBitacora { Desde = Ahora.AddDays(1), Hasta = Ahora.AddDays(2) })).Valor!.Total);
            Assert.Equal(1, (await s.ConsultarAsync(new FiltroBitacora { Desde = Ahora.AddDays(2), Hasta = Ahora.AddDays(2) })).Valor!.Total);   // el día final entra completo
            Assert.Equal(TipoError.Invalido, (await s.ConsultarAsync(new FiltroBitacora { Desde = Ahora.AddDays(3), Hasta = Ahora })).Error);
        }

        [Fact]
        public async Task UnaPaginaEnormeNoDesbordaElDesplazamiento()
        {
            var (_, s) = await ConBitacora();

            var r = await s.ConsultarAsync(new FiltroBitacora { Pagina = int.MaxValue, TamanoPagina = 100 });

            Assert.True(r.Exito);
            Assert.Empty(r.Valor!.Datos);
            Assert.Equal(100_000, r.Valor.Pagina);
        }

        [Fact]
        public async Task LaBitacoraSePaginaYElTamanoTieneTope()
        {
            var (_, s) = await ConBitacora();

            var segunda = (await s.ConsultarAsync(new FiltroBitacora { Pagina = 2, TamanoPagina = 2 })).Valor!;
            var enorme = (await s.ConsultarAsync(new FiltroBitacora { TamanoPagina = 100000 })).Valor!;

            Assert.Equal((2, 2, 5, 2), (segunda.Pagina, segunda.TamanoPagina, segunda.Total, segunda.Datos.Count));
            Assert.Equal(50, enorme.TamanoPagina);
            Assert.Equal(1, (await s.ConsultarAsync(new FiltroBitacora { Pagina = 0 })).Valor!.Pagina);
        }

        [Fact]
        public async Task SoloElAdministradorConsultaLaBitacora()
        {
            var (_, s) = await ConBitacora(Encargado, Rol.JefeEjecutor);

            Assert.Equal(TipoError.Prohibido, (await s.ConsultarAsync(new FiltroBitacora())).Error);
        }
    }
}
