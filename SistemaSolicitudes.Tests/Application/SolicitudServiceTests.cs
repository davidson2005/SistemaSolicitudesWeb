using Microsoft.EntityFrameworkCore;
using SistemaSolicitudesApplication.Common;
using SistemaSolicitudesApplication.Common.Interfaces;
using SistemaSolicitudesApplication.Solicitudes;
using SistemaSolicitudesCore.Entidades.Auditoria;
using SistemaSolicitudesCore.Entidades.Catalogos;
using SistemaSolicitudesCore.Entidades.Ordenes;
using SistemaSolicitudesCore.Entidades.Solicitudes;
using SistemaSolicitudesCore.Entidades.Usuarios;
using SistemaSolicitudesInfrastructure.Data;

namespace SistemaSolicitudes.Tests.Application
{
    public class SolicitudServiceTests
    {
        // Usuarios: el área 1 (Dirección) la dirige el 10; su subárea 2 (Sistemas), el 11; el área 3 (Mantenimiento), el 12
        private const int AdminId = 1, JefeEjecId = 2, TecnicoId = 5, SolicitanteId = 6, OtroSolicitanteId = 7;
        private const int JefeDireccionId = 10, JefeSistemasId = 11, JefeMantenimientoId = 12, InactivoId = 13, SinAreaId = 14;
        private static readonly DateTime Ahora = RelojDePrueba.Ahora;

        private static void AgregarUsuario(AplicacionDbContext contexto, int id, string nombre, int? areaId, bool activo = true) =>
            contexto.Usuarios.Add(new Usuario
            {
                Id = id,
                Nombre = nombre,
                Apellido = "Prueba",
                Correo = $"u{id}@t.mx",
                AreaId = areaId,
                activo = activo,
                FechaCreacion = Ahora
            });

        private static AplicacionDbContext Base(AplicacionDbContext? contexto = null)
        {
            contexto ??= BaseDePrueba.Nueva();
            contexto.Edificios.AddRange(new Edificio { Id = 1, Nombre = "Edificio A" }, new Edificio { Id = 2, Nombre = "Edificio B" });
            contexto.Lugares.AddRange(
                new Lugar { Id = 1, Nombre = "Aula B-101", EdificioId = 1 },
                new Lugar { Id = 2, Nombre = "Taller", EdificioId = 2 },
                new Lugar { Id = 3, Nombre = "Bodega", EdificioId = 1, Activo = false });
            contexto.TiposDeServicio.Add(new TipoServicio { Id = 1, Nombre = "Electricidad" });
            contexto.Areas.AddRange(
                new Area { Id = 1, Nombre = "Dirección", JefeId = JefeDireccionId },
                new Area { Id = 2, Nombre = "Sistemas", AreaPadreId = 1, JefeId = JefeSistemasId },
                new Area { Id = 3, Nombre = "Mantenimiento", JefeId = JefeMantenimientoId });
            AgregarUsuario(contexto, AdminId, "Admin", null);
            AgregarUsuario(contexto, JefeEjecId, "JefeEjec", null);
            AgregarUsuario(contexto, TecnicoId, "Tecnico", 2);
            AgregarUsuario(contexto, SolicitanteId, "Soli", 2);
            AgregarUsuario(contexto, OtroSolicitanteId, "OtroSoli", 2);
            AgregarUsuario(contexto, JefeDireccionId, "JefeDir", 1);
            AgregarUsuario(contexto, JefeSistemasId, "JefeSis", 2);
            AgregarUsuario(contexto, JefeMantenimientoId, "JefeMant", 3);
            AgregarUsuario(contexto, InactivoId, "Inactivo", 2, activo: false);
            AgregarUsuario(contexto, SinAreaId, "SinArea", null);
            contexto.SaveChanges();
            return contexto;
        }

        private static SolicitudService Servicio(AplicacionDbContext contexto, string? rol, int? id) =>
            new(contexto, new RelojDePrueba(), new UsuarioDePrueba(id, rol));

        private static Solicitud Agregar(AplicacionDbContext contexto, string folio, int areaId, int solicitanteId, bool porAprobar,
            DateTime? fecha = null, string? lugar = "Aula 3")
        {
            var solicitud = Solicitud.Crear(folio, $"Falla {folio}", areaId, solicitanteId, TipoEjecucion.Interno,
                fecha ?? Ahora, porAprobar, 1, lugar);
            contexto.Solicitudes.Add(solicitud);
            contexto.SaveChanges();
            return solicitud;
        }

        private static Solicitud Leer(AplicacionDbContext contexto, string folio) =>
            contexto.Solicitudes.AsNoTracking().Single(s => s.Folio == folio);

        private static CrearSolicitudDto Datos(string descripcion = "Aire descompuesto", string ejecucion = "Interno",
            string lugar = "Aula 3", int edificio = 1, int? areaId = null, int? lugarId = null) => new()
            {
                Descripcion = descripcion,
                Ejecucion = ejecucion,
                LugarFalla = lugar,
                LugarId = lugarId,
                EdificioId = edificio,
                AreaId = areaId
            };

        // Escenario de visibilidad: 1 por aprobar (área 2, de 6), 2 pendiente (área 2, de 7), 3 por aprobar (área 3, del jefe 12),
        // 4 aceptada (área 2, de 6)
        private static AplicacionDbContext Escenario()
        {
            var contexto = Base();
            Agregar(contexto, "SOL-26-001", 2, SolicitanteId, porAprobar: true, fecha: Ahora.AddDays(-4));
            Agregar(contexto, "SOL-26-002", 2, OtroSolicitanteId, porAprobar: false, fecha: Ahora.AddDays(-3));
            Agregar(contexto, "SOL-26-003", 3, JefeMantenimientoId, porAprobar: true, fecha: Ahora.AddDays(-2));
            var aceptada = Agregar(contexto, "SOL-26-004", 2, SolicitanteId, porAprobar: false, fecha: Ahora.AddMinutes(-90));
            aceptada.Aceptar(Ahora.AddMinutes(-30));
            contexto.SaveChanges();
            return contexto;
        }

        private static async Task<string[]> Folios(SolicitudService servicio, FiltroSolicitudes? filtro = null) =>
            (await servicio.ListarAsync(filtro ?? new FiltroSolicitudes { TamanoPagina = 50 })).Valor!.Datos.Select(d => d.Folio).OrderBy(f => f).ToArray();

        // ---------- CrearAsync ----------

        [Fact]
        public async Task UnSolicitanteDeOtroJefeCreaUnaSolicitudPorAprobarConSuAreaYSuBitacora()
        {
            var contexto = Base();

            var resultado = await Servicio(contexto, Rol.Solicitante, SolicitanteId).CrearAsync(Datos("  Aire descompuesto  "), "u6@t.mx");

            Assert.True(resultado.Exito);
            Assert.Equal("SOL-26-001", resultado.Valor!.Folio);
            var solicitud = Leer(contexto, "SOL-26-001");
            Assert.Equal(EstadoSolicitud.PorAprobar, solicitud.Estado);
            Assert.Equal("Aire descompuesto", solicitud.Descripcion_Servicio);
            Assert.Equal(2, solicitud.AreaID_Solicitante);
            Assert.Equal(SolicitanteId, solicitud.UsuarioId_Solicitante);
            Assert.Equal(1, solicitud.EdificioId);
            Assert.Equal("Aula 3", solicitud.LugarFalla);
            Assert.Equal(TipoEjecucion.Interno, solicitud.Ejecucion);
            Assert.Equal(Ahora, solicitud.Fecha_Elaboracion);
            var registro = Assert.Single(contexto.Bitacora);
            Assert.Equal(AccionBitacora.Creada, registro.Accion);
            Assert.Equal(EntidadBitacora.Solicitud, registro.Entidad);
            Assert.Equal("SOL-26-001", registro.Clave);
            Assert.Equal("Espera la aprobación del jefe del área.", registro.Detalle);
        }

        [Fact]
        public async Task QuienDirigeSuAreaCreaLaSolicitudDirectoPendiente()
        {
            var contexto = Base();

            var resultado = await Servicio(contexto, Rol.JefeAreaSolicitante, JefeSistemasId).CrearAsync(Datos(), "u11@t.mx");

            Assert.True(resultado.Exito);
            Assert.Equal(EstadoSolicitud.Pendiente, Leer(contexto, resultado.Valor!.Folio).Estado);
            Assert.Null(Assert.Single(contexto.Bitacora).Detalle);
        }

        [Fact]
        public async Task ElJefeDeUnAreaSuperiorTambienCreaDirectoPendienteEnSuPropiaArea()
        {
            var contexto = Base();

            var resultado = await Servicio(contexto, Rol.JefeAreaSolicitante, JefeDireccionId).CrearAsync(Datos(), "u10@t.mx");

            Assert.Equal(EstadoSolicitud.Pendiente, Leer(contexto, resultado.Valor!.Folio).Estado);
        }

        [Fact]
        public async Task UnJefeQueNoDirigeSuAreaNecesitaLaAprobacionDeOtro()
        {
            var contexto = Base();
            // El jefe de Mantenimiento trabaja en Sistemas (área 2) pero dirige solo el área 3
            contexto.Usuarios.Single(u => u.Id == JefeMantenimientoId).AreaId = 2;
            contexto.SaveChanges();

            var resultado = await Servicio(contexto, Rol.JefeAreaSolicitante, JefeMantenimientoId).CrearAsync(Datos(), "u12@t.mx");

            Assert.Equal(EstadoSolicitud.PorAprobar, Leer(contexto, resultado.Valor!.Folio).Estado);
        }

        [Fact]
        public async Task UnTecnicoTambienCreaSolicitudesEnSuArea()
        {
            var contexto = Base();

            var resultado = await Servicio(contexto, Rol.Tecnico, TecnicoId).CrearAsync(Datos(), "u5@t.mx");

            Assert.True(resultado.Exito);
            Assert.Equal(EstadoSolicitud.PorAprobar, Leer(contexto, resultado.Valor!.Folio).Estado);
        }

        [Fact]
        public async Task SuperAdminCreaPendienteEnElAreaQueElijaSinAprobacion()
        {
            var contexto = Base();

            var resultado = await Servicio(contexto, Rol.SuperAdmin, AdminId).CrearAsync(Datos(areaId: 3), "u1@t.mx");

            var solicitud = Leer(contexto, resultado.Valor!.Folio);
            Assert.Equal(EstadoSolicitud.Pendiente, solicitud.Estado);
            Assert.Equal(3, solicitud.AreaID_Solicitante);
            Assert.Equal(AdminId, solicitud.UsuarioId_Solicitante);
        }

        [Fact]
        public async Task SuperAdminSinAreaPropiaDebeElegirUna()
        {
            var contexto = Base();

            var resultado = await Servicio(contexto, Rol.SuperAdmin, AdminId).CrearAsync(Datos(), "u1@t.mx");

            Assert.Equal(TipoError.Conflicto, resultado.Error);
            Assert.Empty(contexto.Solicitudes);
        }

        [Fact]
        public async Task UnAreaQueNoExisteSeRechaza()
        {
            var contexto = Base();

            var resultado = await Servicio(contexto, Rol.SuperAdmin, AdminId).CrearAsync(Datos(areaId: 99), "u1@t.mx");

            Assert.Equal(TipoError.Invalido, resultado.Error);
        }

        [Fact]
        public async Task QuienNoEsSuperAdminNoPuedeElegirElArea()
        {
            var contexto = Base();

            var resultado = await Servicio(contexto, Rol.Solicitante, SolicitanteId).CrearAsync(Datos(areaId: 3), "u6@t.mx");

            Assert.Equal(2, Leer(contexto, resultado.Valor!.Folio).AreaID_Solicitante);
        }

        [Fact]
        public async Task UnUsuarioSinAreaNoPuedeCrearSolicitudes()
        {
            var contexto = Base();

            var resultado = await Servicio(contexto, Rol.Solicitante, SinAreaId).CrearAsync(Datos(), "u14@t.mx");

            Assert.Equal(TipoError.Conflicto, resultado.Error);
            Assert.Empty(contexto.Solicitudes);
        }

        [Fact]
        public async Task UnUsuarioInactivoNoCreaSolicitudes()
        {
            var contexto = Base();

            var resultado = await Servicio(contexto, Rol.Solicitante, InactivoId).CrearAsync(Datos(), "u13@t.mx");

            Assert.Equal(TipoError.NoAutorizado, resultado.Error);
            Assert.Empty(contexto.Solicitudes);
        }

        [Fact]
        public async Task UnTokenSinIdUsaElCorreoDelSolicitante()
        {
            var contexto = Base();

            var resultado = await Servicio(contexto, Rol.Solicitante, null).CrearAsync(Datos(), "u6@t.mx");

            Assert.True(resultado.Exito);
            Assert.Equal(SolicitanteId, Leer(contexto, resultado.Valor!.Folio).UsuarioId_Solicitante);
        }

        [Fact]
        public async Task UnCorreoQueNoExisteNoCreaNada()
        {
            var contexto = Base();

            var resultado = await Servicio(contexto, Rol.Solicitante, null).CrearAsync(Datos(), "nadie@t.mx");

            Assert.Equal(TipoError.NoAutorizado, resultado.Error);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        public async Task LaDescripcionEsObligatoria(string? descripcion)
        {
            var contexto = Base();

            var resultado = await Servicio(contexto, Rol.Solicitante, SolicitanteId).CrearAsync(Datos(descripcion!), "u6@t.mx");

            Assert.Equal(TipoError.Invalido, resultado.Error);
            Assert.Empty(contexto.Solicitudes);
        }

        [Theory]
        [InlineData("")]
        [InlineData("Otro")]
        [InlineData("99")]
        [InlineData("0")]
        public async Task LaEjecucionDebeSerInternoOExterno(string ejecucion)
        {
            var contexto = Base();

            var resultado = await Servicio(contexto, Rol.Solicitante, SolicitanteId).CrearAsync(Datos(ejecucion: ejecucion), "u6@t.mx");

            Assert.Equal(TipoError.Invalido, resultado.Error);
        }

        [Theory]
        [InlineData("externo")]
        [InlineData("EXTERNO")]
        public async Task LaEjecucionNoDistingueMayusculas(string ejecucion)
        {
            var contexto = Base();

            var resultado = await Servicio(contexto, Rol.Solicitante, SolicitanteId).CrearAsync(Datos(ejecucion: ejecucion), "u6@t.mx");

            Assert.Equal(TipoEjecucion.Externo, Leer(contexto, resultado.Valor!.Folio).Ejecucion);
        }

        [Theory]
        [InlineData("")]
        [InlineData("   ")]
        public async Task ElLugarDeLaFallaEsObligatorio(string lugar)
        {
            var contexto = Base();

            Assert.Equal(TipoError.Invalido,
                (await Servicio(contexto, Rol.Solicitante, SolicitanteId).CrearAsync(Datos(lugar: lugar), "u6@t.mx")).Error);
        }

        [Fact]
        public async Task ElLugarDe100CaracteresSeAceptaYElDe101No()
        {
            var contexto = Base();
            var servicio = Servicio(contexto, Rol.Solicitante, SolicitanteId);

            Assert.Equal(TipoError.Invalido, (await servicio.CrearAsync(Datos(lugar: new string('a', 101)), "u6@t.mx")).Error);
            Assert.True((await servicio.CrearAsync(Datos(lugar: new string('a', 100)), "u6@t.mx")).Exito);
        }

        [Fact]
        public async Task ConUnLugarDelEdificioGuardaSuIdYSuNombre()
        {
            var contexto = Base();

            var resultado = await Servicio(contexto, Rol.Solicitante, SolicitanteId).CrearAsync(Datos(lugar: "lo que sea", lugarId: 1), "u6@t.mx");

            Assert.True(resultado.Exito);
            var solicitud = Leer(contexto, resultado.Valor!.Folio);
            Assert.Equal(1, solicitud.LugarId);
            Assert.Equal("Aula B-101", solicitud.LugarFalla);
        }

        [Fact]
        public async Task ConLugarDelCatalogoNoHaceFaltaEscribirElLugar()
        {
            var contexto = Base();

            var resultado = await Servicio(contexto, Rol.Solicitante, SolicitanteId).CrearAsync(Datos(lugar: "", lugarId: 1), "u6@t.mx");

            Assert.True(resultado.Exito);
            Assert.Equal("Aula B-101", Leer(contexto, resultado.Valor!.Folio).LugarFalla);
        }

        [Fact]
        public async Task SinLugarDelCatalogoSeGuardaElTextoEscritoYElLugarIdQuedaNulo()
        {
            var contexto = Base();

            var resultado = await Servicio(contexto, Rol.Solicitante, SolicitanteId).CrearAsync(Datos(lugar: " Pasillo norte "), "u6@t.mx");

            var solicitud = Leer(contexto, resultado.Valor!.Folio);
            Assert.Null(solicitud.LugarId);
            Assert.Equal("Pasillo norte", solicitud.LugarFalla);
        }

        [Fact]
        public async Task UnLugarDeOtroEdificioSeRechaza()
        {
            var contexto = Base();

            var resultado = await Servicio(contexto, Rol.Solicitante, SolicitanteId).CrearAsync(Datos(edificio: 1, lugarId: 2), "u6@t.mx");

            Assert.Equal(TipoError.Invalido, resultado.Error);
            Assert.Equal("El lugar seleccionado no es de ese edificio.", resultado.Mensaje);
            Assert.Empty(contexto.Solicitudes);
        }

        [Theory]
        [InlineData(99)]
        [InlineData(3)]
        public async Task UnLugarQueNoExisteOInactivoSeRechaza(int lugarId)
        {
            var contexto = Base();

            var resultado = await Servicio(contexto, Rol.Solicitante, SolicitanteId).CrearAsync(Datos(lugarId: lugarId), "u6@t.mx");

            Assert.Equal(TipoError.Invalido, resultado.Error);
            Assert.Equal("El lugar seleccionado no existe o ya no está disponible.", resultado.Mensaje);
            Assert.Empty(contexto.Solicitudes);
        }

        // Con un lugar del catálogo el texto se ignora: aunque pase de 100 caracteres no estorba
        [Fact]
        public async Task ConLugarDelCatalogoElTextoLargoSeIgnora()
        {
            var contexto = Base();

            var resultado = await Servicio(contexto, Rol.Solicitante, SolicitanteId).CrearAsync(Datos(lugar: new string('a', 101), lugarId: 1), "u6@t.mx");

            Assert.True(resultado.Exito);
            Assert.Equal("Aula B-101", Leer(contexto, resultado.Valor!.Folio).LugarFalla);
        }

        [Fact]
        public async Task ElLugarFallaNoTieneTopeEnElDtoPorqueLoValidaElServicio()
        {
            var datos = Datos(lugar: new string('a', 101), lugarId: 1);

            Assert.True(System.ComponentModel.DataAnnotations.Validator.TryValidateObject(datos,
                new System.ComponentModel.DataAnnotations.ValidationContext(datos), null, validateAllProperties: true));
        }

        // Si el lugar se borra entre la validación y el guardado, la llave foránea falla: se responde como un lugar que ya no existe
        [Fact]
        public async Task SiElLugarDesapareceAlGuardarSeRespondeComoLugarNoDisponible()
        {
            var contexto = Base(new ContextoQueBorraElLugar(BaseDePrueba.Opciones(), lugarId: 1));

            var resultado = await Servicio(contexto, Rol.Solicitante, SolicitanteId).CrearAsync(Datos(lugarId: 1), "u6@t.mx");

            Assert.Equal(TipoError.Invalido, resultado.Error);
            Assert.Equal("El lugar seleccionado no existe o ya no está disponible.", resultado.Mensaje);
            Assert.Empty(contexto.Solicitudes);
            Assert.Empty(contexto.Bitacora);
        }

        // Otro error al guardar (el lugar sigue ahí) no se disfraza de lugar no disponible
        [Fact]
        public async Task OtroErrorAlGuardarConLugarSube()
        {
            var contexto = (ContextoQueFalla)Base(new ContextoQueFalla(BaseDePrueba.Opciones()));
            contexto.Falla = new DbUpdateException("otra falla");

            await Assert.ThrowsAsync<DbUpdateException>(() =>
                Servicio(contexto, Rol.Solicitante, SolicitanteId).CrearAsync(Datos(lugarId: 1), "u6@t.mx"));
        }

        // Al guardar, otra persona ya borró el lugar (en otro contexto de la misma base) y la llave foránea falla
        private sealed class ContextoQueBorraElLugar(DbContextOptions<AplicacionDbContext> opciones, int lugarId) : AplicacionDbContext(opciones)
        {
            public override async Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
            {
                if (ChangeTracker.Entries<Solicitud>().Any(e => e.State == EntityState.Added))
                {
                    using var otro = new AplicacionDbContext(opciones);
                    otro.Lugares.Remove(otro.Lugares.Single(l => l.Id == lugarId));
                    await otro.SaveChangesAsync(cancellationToken);
                    throw new DbUpdateException("FK_Solicitudes_Lugares_LugarId", new Exception());
                }
                return await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
            }
        }

        [Fact]
        public async Task UnEdificioQueNoExisteSeRechaza()
        {
            var contexto = Base();

            var resultado = await Servicio(contexto, Rol.Solicitante, SolicitanteId).CrearAsync(Datos(edificio: 99), "u6@t.mx");

            Assert.Equal(TipoError.Invalido, resultado.Error);
        }

        [Fact]
        public async Task LosFoliosSonConsecutivosDentroDelAnio()
        {
            var contexto = Base();
            var servicio = Servicio(contexto, Rol.SuperAdmin, AdminId);

            var primero = await servicio.CrearAsync(Datos(areaId: 3), "u1@t.mx");
            var segundo = await servicio.CrearAsync(Datos(areaId: 3), "u1@t.mx");

            Assert.Equal(["SOL-26-001", "SOL-26-002"], [primero.Valor!.Folio, segundo.Valor!.Folio]);
        }

        [Fact]
        public async Task LosFoliosDeOtroAnioNoCuentanParaElConsecutivo()
        {
            var contexto = Base();
            Agregar(contexto, "SOL-25-120", 2, OtroSolicitanteId, porAprobar: false);

            var resultado = await Servicio(contexto, Rol.Solicitante, SolicitanteId).CrearAsync(Datos(), "u6@t.mx");

            Assert.Equal("SOL-26-001", resultado.Valor!.Folio);
        }

        [Fact]
        public async Task CuandoSeAgotanLos999FoliosDelAnioEsConflicto()
        {
            var contexto = Base();
            Agregar(contexto, "SOL-26-999", 2, OtroSolicitanteId, porAprobar: false);

            var resultado = await Servicio(contexto, Rol.Solicitante, SolicitanteId).CrearAsync(Datos(), "u6@t.mx");

            Assert.Equal(TipoError.Conflicto, resultado.Error);
            Assert.Single(contexto.Solicitudes);
        }

        [Fact]
        public async Task UnaPersonaNoPuedeTenerMasDe5SolicitudesAbiertas()
        {
            var contexto = Base();
            var servicio = Servicio(contexto, Rol.Solicitante, SolicitanteId);
            for (var i = 1; i <= 5; i++)
                Assert.True((await servicio.CrearAsync(Datos(), "u6@t.mx")).Exito);

            var sexta = await servicio.CrearAsync(Datos(), "u6@t.mx");

            Assert.Equal(TipoError.Conflicto, sexta.Error);
            Assert.Equal(5, contexto.Solicitudes.Count());
        }

        [Fact]
        public async Task LasCanceladasYAceptadasNoCuentanParaElTope()
        {
            var contexto = Base();
            var servicio = Servicio(contexto, Rol.Solicitante, SolicitanteId);
            for (var i = 1; i <= 5; i++)
                await servicio.CrearAsync(Datos(), "u6@t.mx");
            Assert.Equal(TipoError.Conflicto, (await servicio.CrearAsync(Datos(), "u6@t.mx")).Error);

            Assert.True((await servicio.CancelarAsync("SOL-26-001")).Exito);

            Assert.True((await servicio.CrearAsync(Datos(), "u6@t.mx")).Exito);
        }

        [Fact]
        public async Task ElTopeEsPorPersona()
        {
            var contexto = Base();
            for (var i = 1; i <= 5; i++)
                await Servicio(contexto, Rol.Solicitante, SolicitanteId).CrearAsync(Datos(), "u6@t.mx");

            Assert.True((await Servicio(contexto, Rol.Solicitante, OtroSolicitanteId).CrearAsync(Datos(), "u7@t.mx")).Exito);
        }

        [Fact]
        public async Task SuperAdminNoTieneTopeDeSolicitudesAbiertas()
        {
            var contexto = Base();
            var servicio = Servicio(contexto, Rol.SuperAdmin, AdminId);
            for (var i = 1; i <= 7; i++)
                Assert.True((await servicio.CrearAsync(Datos(areaId: 3), "u1@t.mx")).Exito);
        }

        [Fact]
        public async Task SiOtraPersonaTomoElFolioPrimeroSeReintentaConElSiguiente()
        {
            var opciones = BaseDePrueba.Opciones();
            var contexto = Base(new ContextoConChoqueDeFolio(opciones, choques: 1));

            var resultado = await Servicio(contexto, Rol.Solicitante, SolicitanteId).CrearAsync(Datos(), "u6@t.mx");

            Assert.True(resultado.Exito);
            Assert.Equal("SOL-26-002", resultado.Valor!.Folio);
            // La solicitud del intento fallido no quedó ni en la base ni en la bitácora
            var registro = Assert.Single(contexto.Bitacora);
            Assert.Equal("SOL-26-002", registro.Clave);
            Assert.Equal(2, contexto.Solicitudes.Count());
        }

        [Fact]
        public async Task SiElChoqueDeFolioSeRepiteTresVecesElErrorSube()
        {
            var contexto = Base(new ContextoConChoqueDeFolio(BaseDePrueba.Opciones(), choques: 5));

            await Assert.ThrowsAsync<LlaveDuplicadaException>(() =>
                Servicio(contexto, Rol.Solicitante, SolicitanteId).CrearAsync(Datos(), "u6@t.mx"));
        }

        // Al guardar choca con el folio de otra persona que lo registró primero (en otro contexto de la misma base)
        private sealed class ContextoConChoqueDeFolio(DbContextOptions<AplicacionDbContext> opciones, int choques) : AplicacionDbContext(opciones)
        {
            private int _restantes = choques;

            public override async Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
            {
                if (_restantes > 0 && ChangeTracker.Entries<Solicitud>().FirstOrDefault(e => e.State == EntityState.Added) is { } nueva)
                {
                    _restantes--;
                    using var otro = new AplicacionDbContext(opciones);
                    otro.Solicitudes.Add(Solicitud.Crear(nueva.Entity.Folio, "Otra persona la registró primero", 2, OtroSolicitanteId,
                        TipoEjecucion.Interno, Ahora, false));
                    await otro.SaveChangesAsync(cancellationToken);
                    throw new LlaveDuplicadaException("folio duplicado", new Exception());
                }
                return await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
            }
        }

        // ---------- Quién ve qué ----------

        [Fact]
        public async Task SuperAdminVeTodas()
        {
            Assert.Equal(["SOL-26-001", "SOL-26-002", "SOL-26-003", "SOL-26-004"], await Folios(Servicio(Escenario(), Rol.SuperAdmin, AdminId)));
        }

        [Fact]
        public async Task ElJefeEjecutorNoVeLasQueEsperanAlJefeDelArea()
        {
            Assert.Equal(["SOL-26-002", "SOL-26-004"], await Folios(Servicio(Escenario(), Rol.JefeEjecutor, JefeEjecId)));
        }

        [Fact]
        public async Task ElSolicitanteVeSoloLasSuyas()
        {
            Assert.Equal(["SOL-26-001", "SOL-26-004"], await Folios(Servicio(Escenario(), Rol.Solicitante, SolicitanteId)));
        }

        [Fact]
        public async Task UnTecnicoSinSolicitudesPropiasNoVeNinguna()
        {
            Assert.Empty(await Folios(Servicio(Escenario(), Rol.Tecnico, TecnicoId)));
        }

        [Theory]
        [InlineData(JefeDireccionId)]
        [InlineData(JefeSistemasId)]
        public async Task ElJefeVeLasDeSuAreaYSusSubareas(int jefeId)
        {
            Assert.Equal(["SOL-26-001", "SOL-26-002", "SOL-26-004"], await Folios(Servicio(Escenario(), Rol.JefeAreaSolicitante, jefeId)));
        }

        [Fact]
        public async Task ElJefeDeMantenimientoVeSoloLasDeSuAreaYLasQueElCreo()
        {
            Assert.Equal(["SOL-26-003"], await Folios(Servicio(Escenario(), Rol.JefeAreaSolicitante, JefeMantenimientoId)));
        }

        // Todos los roles crean solicitudes: los que no aprueban ni aceptan ven solo las que crearon
        [Theory]
        [InlineData(Rol.SubdirAdmin)]
        [InlineData(Rol.Finanzas)]
        [InlineData(Rol.JefeOficina)]
        public async Task LosRolesSinPasoEnLaSolicitudVenSoloLasSuyas(string rol)
        {
            Assert.Equal(["SOL-26-001", "SOL-26-004"], await Folios(Servicio(Escenario(), rol, SolicitanteId)));
        }

        [Fact]
        public async Task UnRolDesconocidoNoVeNinguna()
        {
            Assert.Empty(await Folios(Servicio(Escenario(), null, SolicitanteId)));
        }

        [Fact]
        public async Task UnTokenSinIdNoVeNada()
        {
            Assert.Empty(await Folios(Servicio(Escenario(), Rol.Solicitante, null)));
        }

        // ---------- ListarAsync ----------

        [Fact]
        public async Task ListarFiltraPorEstadoSinDistinguirMayusculas()
        {
            var servicio = Servicio(Escenario(), Rol.SuperAdmin, AdminId);

            Assert.Equal(["SOL-26-002"], await Folios(servicio, new FiltroSolicitudes { Estado = "pendiente" }));
            Assert.Equal(["SOL-26-001", "SOL-26-003"], await Folios(servicio, new FiltroSolicitudes { Estado = "PorAprobar" }));
        }

        [Fact]
        public async Task ListarConUnEstadoQueNoExisteEsInvalido()
        {
            var resultado = await Servicio(Escenario(), Rol.SuperAdmin, AdminId).ListarAsync(new FiltroSolicitudes { Estado = "Inventado" });

            Assert.Equal(TipoError.Invalido, resultado.Error);
        }

        [Fact]
        public async Task ListarFiltraPorParteDelFolio()
        {
            var servicio = Servicio(Escenario(), Rol.SuperAdmin, AdminId);

            Assert.Equal(["SOL-26-003"], await Folios(servicio, new FiltroSolicitudes { Folio = " 003 " }));
        }

        [Fact]
        public async Task ListarOrdenaPorRecientesOPorAntiguas()
        {
            var servicio = Servicio(Escenario(), Rol.SuperAdmin, AdminId);

            var recientes = (await servicio.ListarAsync(new FiltroSolicitudes())).Valor!.Datos.Select(d => d.Folio).ToArray();
            var antiguas = (await servicio.ListarAsync(new FiltroSolicitudes { Orden = "antiguas" })).Valor!.Datos.Select(d => d.Folio).ToArray();

            Assert.Equal(["SOL-26-004", "SOL-26-003", "SOL-26-002", "SOL-26-001"], recientes);
            Assert.Equal(["SOL-26-001", "SOL-26-002", "SOL-26-003", "SOL-26-004"], antiguas);
        }

        [Fact]
        public async Task ListarPaginaConElTotalCompleto()
        {
            var servicio = Servicio(Escenario(), Rol.SuperAdmin, AdminId);

            var pagina = (await servicio.ListarAsync(new FiltroSolicitudes { Pagina = 2, TamanoPagina = 3 })).Valor!;

            Assert.Equal(4, pagina.Total);
            Assert.Equal(2, pagina.Pagina);
            Assert.Single(pagina.Datos);
        }

        // Una página pasada del final (dos clics rápidos en "Siguiente") devuelve la última, no una página vacía con un total que no cuadra
        [Fact]
        public async Task UnaPaginaPasadaDelFinalDevuelveLaUltima()
        {
            var servicio = Servicio(Escenario(), Rol.SuperAdmin, AdminId);

            var pagina = (await servicio.ListarAsync(new FiltroSolicitudes { Pagina = 99, TamanoPagina = 3 })).Valor!;

            Assert.Equal(2, pagina.Pagina);
            Assert.Equal(4, pagina.Total);
            Assert.Single(pagina.Datos);
        }

        [Fact]
        public async Task SinResultadosLaPaginaEsLaPrimeraAunqueSePidaOtra()
        {
            var servicio = Servicio(Escenario(), Rol.SuperAdmin, AdminId);

            var pagina = (await servicio.ListarAsync(new FiltroSolicitudes { Pagina = 5, Folio = "NO-EXISTE" })).Valor!;

            Assert.Equal(1, pagina.Pagina);
            Assert.Equal(0, pagina.Total);
            Assert.Empty(pagina.Datos);
        }

        [Theory]
        [InlineData(0, 10)]
        [InlineData(-3, 10)]
        [InlineData(51, 10)]
        [InlineData(50, 50)]
        public async Task ElTamanoDePaginaFueraDeRangoVuelveAlPredeterminado(int pedido, int esperado)
        {
            var servicio = Servicio(Escenario(), Rol.SuperAdmin, AdminId);

            Assert.Equal(esperado, (await servicio.ListarAsync(new FiltroSolicitudes { TamanoPagina = pedido })).Valor!.TamanoPagina);
        }

        [Fact]
        public async Task ListarSinOrdenMuestraSinAsignarYUnaPaginaMinimaDeUno()
        {
            var servicio = Servicio(Escenario(), Rol.SuperAdmin, AdminId);

            var pagina = (await servicio.ListarAsync(new FiltroSolicitudes { Pagina = 0 })).Valor!;

            Assert.Equal(1, pagina.Pagina);
            Assert.All(pagina.Datos, d => Assert.Equal("Sin asignar", d.TipoServicio));
            Assert.All(pagina.Datos, d => Assert.Null(d.EstadoOrden));
        }

        // ---------- ObtenerDetalleAsync ----------

        [Fact]
        public async Task ElDetalleIncluyeEdificioLugarYSolicitante()
        {
            var detalle = (await Servicio(Escenario(), Rol.Solicitante, SolicitanteId).ObtenerDetalleAsync("SOL-26-001")).Valor!;

            Assert.Equal("Soli Prueba", detalle.Solicitante);
            Assert.Equal("u6@t.mx", detalle.CorreoSolicitante);
            Assert.Equal("Sistemas", detalle.Area);
            Assert.Equal("Edificio A", detalle.Edificio);
            Assert.Equal("Aula 3", detalle.LugarFalla);
            Assert.Equal("PorAprobar", detalle.Estado);
            Assert.Equal("Sin asignar", detalle.TipoServicio);
            Assert.Null(detalle.Orden);
        }

        [Fact]
        public async Task ElDetalleMuestraLaOrdenMasRecienteConSuTecnicoOSuProveedor()
        {
            var contexto = Escenario();
            contexto.OrdenesDeTrabajo.AddRange(
                new OrdenDePrueba
                {
                    Num_control = 1, Folio_Solicitud = "SOL-26-004", TipoServicioId = 1, TecnicoIdAsignado = TecnicoId,
                    FechaRealizacion = Ahora.AddDays(-1), TrabajoARealizar = "Vieja", Estado = EstadoOrden.Cancelada
                },
                new OrdenDePrueba
                {
                    Num_control = 2, Folio_Solicitud = "SOL-26-004", TipoServicioId = 1, TecnicoIdAsignado = null,
                    FechaRealizacion = Ahora, TrabajoARealizar = "Nueva", Ejecucion = TipoEjecucion.Externo,
                    ProveedorExterno = "ACME", Estado = EstadoOrden.EnProceso, DiasEstimados = 5
                });
            contexto.SaveChanges();

            var detalle = (await Servicio(contexto, Rol.Solicitante, SolicitanteId).ObtenerDetalleAsync("SOL-26-004")).Valor!;

            Assert.Equal("Electricidad", detalle.TipoServicio);
            Assert.Equal(2, detalle.Orden!.NumControl);
            Assert.Equal("ACME", detalle.Orden.Tecnico);
            Assert.Equal("EnProceso", detalle.Orden.Estado);
            Assert.Equal(5, detalle.Orden.DiasEstimados);      // cuánto estará fuera de servicio lo que reportó
        }

        [Fact]
        public async Task UnaSolicitudAjenaSaleComoSiNoExistiera()
        {
            var contexto = Escenario();

            Assert.Equal(TipoError.NoEncontrado, (await Servicio(contexto, Rol.Solicitante, OtroSolicitanteId).ObtenerDetalleAsync("SOL-26-001")).Error);
            Assert.Equal(TipoError.NoEncontrado, (await Servicio(contexto, Rol.Solicitante, SolicitanteId).ObtenerDetalleAsync("SOL-26-999")).Error);
        }

        // ---------- ObtenerResumenAsync ----------

        [Fact]
        public async Task ElResumenCuentaLasDeHoyLasPendientesYElTiempoDeRespuesta()
        {
            var contexto = Escenario();
            // Respondida hace más de 30 días: no entra en el promedio
            var vieja = Agregar(contexto, "SOL-26-005", 2, OtroSolicitanteId, porAprobar: false, fecha: Ahora.AddDays(-50));
            vieja.Rechazar("No procede", Ahora.AddDays(-40));
            contexto.SaveChanges();

            var resumen = await Servicio(contexto, Rol.SuperAdmin, AdminId).ObtenerResumenAsync();

            Assert.Equal(1, resumen.SolicitudesHoy);       // solo la 004 se elaboró hoy
            Assert.Equal(1, resumen.PorAtender);           // solo la 002 está pendiente
            Assert.Equal(60.0, resumen.TiempoRespuestaMinutos);
        }

        [Fact]
        public async Task SinSolicitudesRespondidasElTiempoDeRespuestaEsNulo()
        {
            var contexto = Base();
            Agregar(contexto, "SOL-26-001", 2, SolicitanteId, porAprobar: false);

            var resumen = await Servicio(contexto, Rol.SuperAdmin, AdminId).ObtenerResumenAsync();

            Assert.Null(resumen.TiempoRespuestaMinutos);
        }

        [Fact]
        public async Task ElResumenSoloCuentaLoQueElUsuarioPuedeVer()
        {
            var resumen = await Servicio(Escenario(), Rol.Solicitante, OtroSolicitanteId).ObtenerResumenAsync();

            Assert.Equal(0, resumen.SolicitudesHoy);
            Assert.Equal(1, resumen.PorAtender);           // la 002 es suya y está pendiente
        }

        // ---------- AprobarAsync ----------

        [Fact]
        public async Task ElJefeDelAreaApruebaYLaSolicitudPasaAPendiente()
        {
            var contexto = Escenario();

            Assert.True((await Servicio(contexto, Rol.JefeAreaSolicitante, JefeSistemasId).AprobarAsync("SOL-26-001")).Exito);

            Assert.Equal(EstadoSolicitud.Pendiente, Leer(contexto, "SOL-26-001").Estado);
            var registro = contexto.Bitacora.Single();
            Assert.Equal(AccionBitacora.AprobadaPorJefe, registro.Accion);
            Assert.Equal(JefeSistemasId, registro.UsuarioId);
            Assert.Equal(Ahora, registro.Fecha);
        }

        [Fact]
        public async Task ElJefeDeUnAreaSuperiorTambienPuedeAprobar()
        {
            var contexto = Escenario();

            Assert.True((await Servicio(contexto, Rol.JefeAreaSolicitante, JefeDireccionId).AprobarAsync("SOL-26-001")).Exito);
        }

        [Fact]
        public async Task SuperAdminPuedeAprobarPorElJefe()
        {
            var contexto = Escenario();

            Assert.True((await Servicio(contexto, Rol.SuperAdmin, AdminId).AprobarAsync("SOL-26-001")).Exito);
        }

        [Fact]
        public async Task ElJefeDeOtraAreaNiSiquieraVeLaSolicitud()
        {
            var contexto = Escenario();

            Assert.Equal(TipoError.NoEncontrado, (await Servicio(contexto, Rol.JefeAreaSolicitante, JefeMantenimientoId).AprobarAsync("SOL-26-001")).Error);
            Assert.Equal(EstadoSolicitud.PorAprobar, Leer(contexto, "SOL-26-001").Estado);
        }

        [Fact]
        public async Task UnJefeNoApruebaUnaSolicitudQueElMismoCreo()
        {
            var contexto = Base();
            Agregar(contexto, "SOL-26-001", 2, JefeSistemasId, porAprobar: true);

            var resultado = await Servicio(contexto, Rol.JefeAreaSolicitante, JefeSistemasId).AprobarAsync("SOL-26-001");

            Assert.Equal(TipoError.Prohibido, resultado.Error);
            Assert.Equal(EstadoSolicitud.PorAprobar, Leer(contexto, "SOL-26-001").Estado);
        }

        [Fact]
        public async Task UnSolicitanteNoApruebaLaSuya()
        {
            var contexto = Escenario();

            Assert.Equal(TipoError.Prohibido, (await Servicio(contexto, Rol.Solicitante, SolicitanteId).AprobarAsync("SOL-26-001")).Error);
        }

        [Fact]
        public async Task SoloSeApruebaLoQueEsperaAlJefe()
        {
            var contexto = Escenario();

            var resultado = await Servicio(contexto, Rol.SuperAdmin, AdminId).AprobarAsync("SOL-26-002");

            Assert.Equal(TipoError.Conflicto, resultado.Error);
            Assert.Empty(contexto.Bitacora);
        }

        // ---------- AceptarAsync ----------

        [Fact]
        public async Task ElJefeEjecutorAceptaUnaPendienteYQuedaLaFechaDeRespuesta()
        {
            var contexto = Escenario();

            Assert.True((await Servicio(contexto, Rol.JefeEjecutor, JefeEjecId).AceptarAsync("SOL-26-002")).Exito);

            var solicitud = Leer(contexto, "SOL-26-002");
            Assert.Equal(EstadoSolicitud.Aceptada, solicitud.Estado);
            Assert.Equal(Ahora, solicitud.FechaRespuesta);
            Assert.Equal(AccionBitacora.Aceptada, Assert.Single(contexto.Bitacora).Accion);
        }

        [Fact]
        public async Task SuperAdminTambienAcepta()
        {
            Assert.True((await Servicio(Escenario(), Rol.SuperAdmin, AdminId).AceptarAsync("SOL-26-002")).Exito);
        }

        [Fact]
        public async Task ElJefeEjecutorNoVeNiAceptaLasQueEsperanAlJefeDelArea()
        {
            var contexto = Escenario();

            Assert.Equal(TipoError.NoEncontrado, (await Servicio(contexto, Rol.JefeEjecutor, JefeEjecId).AceptarAsync("SOL-26-001")).Error);
        }

        [Fact]
        public async Task SuperAdminNoAceptaUnaSolicitudQueNoEstaPendiente()
        {
            var contexto = Escenario();

            Assert.Equal(TipoError.Conflicto, (await Servicio(contexto, Rol.SuperAdmin, AdminId).AceptarAsync("SOL-26-001")).Error);
            Assert.Equal(TipoError.Conflicto, (await Servicio(contexto, Rol.SuperAdmin, AdminId).AceptarAsync("SOL-26-004")).Error);
        }

        [Fact]
        public async Task UnSolicitanteNoPuedeAceptarLaSuya()
        {
            var contexto = Escenario();

            Assert.Equal(TipoError.Prohibido, (await Servicio(contexto, Rol.Solicitante, OtroSolicitanteId).AceptarAsync("SOL-26-002")).Error);
            Assert.Equal(EstadoSolicitud.Pendiente, Leer(contexto, "SOL-26-002").Estado);
        }

        // ---------- RechazarAsync ----------

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        public async Task RechazarExigeMotivoAntesDeConsultarNada(string? motivo)
        {
            var contexto = Escenario();

            Assert.Equal(TipoError.Invalido, (await Servicio(contexto, Rol.SuperAdmin, AdminId).RechazarAsync("SOL-26-002", motivo)).Error);
            Assert.Equal(EstadoSolicitud.Pendiente, Leer(contexto, "SOL-26-002").Estado);
        }

        [Fact]
        public async Task ElJefeEjecutorRechazaUnaPendienteYElMotivoQuedaEnLaSolicitudYLaBitacora()
        {
            var contexto = Escenario();

            Assert.True((await Servicio(contexto, Rol.JefeEjecutor, JefeEjecId).RechazarAsync("SOL-26-002", "  Fuera de alcance  ")).Exito);

            var solicitud = Leer(contexto, "SOL-26-002");
            Assert.Equal(EstadoSolicitud.Rechazada, solicitud.Estado);
            Assert.Equal("Fuera de alcance", solicitud.MotivoRechazo);
            Assert.Equal(Ahora, solicitud.FechaRespuesta);
            var registro = Assert.Single(contexto.Bitacora);
            Assert.Equal(AccionBitacora.Rechazada, registro.Accion);
            Assert.Equal("Fuera de alcance", registro.Detalle);
        }

        [Fact]
        public async Task ElJefeDelAreaRechazaLasQueEsperanSuAprobacion()
        {
            var contexto = Escenario();

            Assert.True((await Servicio(contexto, Rol.JefeAreaSolicitante, JefeSistemasId).RechazarAsync("SOL-26-001", "No procede")).Exito);
            Assert.Equal(EstadoSolicitud.Rechazada, Leer(contexto, "SOL-26-001").Estado);
        }

        [Fact]
        public async Task ElJefeDelAreaNoRechazaLasQueYaPasaronAlDepartamentoEjecutor()
        {
            var contexto = Escenario();

            Assert.Equal(TipoError.Prohibido, (await Servicio(contexto, Rol.JefeAreaSolicitante, JefeSistemasId).RechazarAsync("SOL-26-002", "No")).Error);
            Assert.Equal(EstadoSolicitud.Pendiente, Leer(contexto, "SOL-26-002").Estado);
        }

        [Fact]
        public async Task ElJefeEjecutorNoRechazaLasQueTodaviaEsperanAlJefeDelArea()
        {
            var contexto = Escenario();

            Assert.Equal(TipoError.NoEncontrado, (await Servicio(contexto, Rol.JefeEjecutor, JefeEjecId).RechazarAsync("SOL-26-001", "No")).Error);
        }

        [Fact]
        public async Task SuperAdminRechazaPorAprobarOPendiente()
        {
            var contexto = Escenario();
            var servicio = Servicio(contexto, Rol.SuperAdmin, AdminId);

            Assert.True((await servicio.RechazarAsync("SOL-26-001", "No")).Exito);
            Assert.True((await servicio.RechazarAsync("SOL-26-002", "No")).Exito);
        }

        [Fact]
        public async Task NoSeRechazaLoQueYaFueAceptadoORechazado()
        {
            var contexto = Escenario();
            var servicio = Servicio(contexto, Rol.SuperAdmin, AdminId);

            Assert.Equal(TipoError.Conflicto, (await servicio.RechazarAsync("SOL-26-004", "No")).Error);
            Assert.True((await servicio.RechazarAsync("SOL-26-002", "No")).Exito);
            Assert.Equal(TipoError.Conflicto, (await servicio.RechazarAsync("SOL-26-002", "Otra vez")).Error);
        }

        [Fact]
        public async Task UnSolicitanteNoRechazaSolicitudes()
        {
            var contexto = Escenario();

            Assert.Equal(TipoError.Prohibido, (await Servicio(contexto, Rol.Solicitante, SolicitanteId).RechazarAsync("SOL-26-001", "No")).Error);
        }

        // ---------- CancelarAsync ----------

        [Fact]
        public async Task ElSolicitanteCancelaLaSuyaMientrasNadieLaAcepte()
        {
            var contexto = Escenario();

            Assert.True((await Servicio(contexto, Rol.Solicitante, SolicitanteId).CancelarAsync("SOL-26-001")).Exito);

            Assert.Equal(EstadoSolicitud.Cancelada, Leer(contexto, "SOL-26-001").Estado);
            Assert.Equal(AccionBitacora.Cancelada, Assert.Single(contexto.Bitacora).Accion);
        }

        [Fact]
        public async Task ElSolicitanteNoCancelaUnaYaAceptada()
        {
            var contexto = Escenario();

            Assert.Equal(TipoError.Conflicto, (await Servicio(contexto, Rol.Solicitante, SolicitanteId).CancelarAsync("SOL-26-004")).Error);
            Assert.Equal(EstadoSolicitud.Aceptada, Leer(contexto, "SOL-26-004").Estado);
        }

        [Fact]
        public async Task OtroSolicitanteNoVeLaSolicitudAjenaParaCancelarla()
        {
            var contexto = Escenario();

            Assert.Equal(TipoError.NoEncontrado, (await Servicio(contexto, Rol.Solicitante, OtroSolicitanteId).CancelarAsync("SOL-26-001")).Error);
        }

        [Fact]
        public async Task ElJefeDelAreaVeLaSolicitudPeroNoPuedeCancelarLaDeOtro()
        {
            var contexto = Escenario();

            Assert.Equal(TipoError.Prohibido, (await Servicio(contexto, Rol.JefeAreaSolicitante, JefeSistemasId).CancelarAsync("SOL-26-001")).Error);
        }

        [Fact]
        public async Task SuperAdminCancelaCualquiera()
        {
            var contexto = Escenario();

            Assert.True((await Servicio(contexto, Rol.SuperAdmin, AdminId).CancelarAsync("SOL-26-002")).Exito);
        }

        // ---------- Comunes a los cambios de estado ----------

        [Fact]
        public async Task UnaSolicitudQueNoExisteEsNoEncontrado()
        {
            Assert.Equal(TipoError.NoEncontrado, (await Servicio(Escenario(), Rol.SuperAdmin, AdminId).AceptarAsync("SOL-26-999")).Error);
        }

        [Fact]
        public async Task UnTokenSinIdPideVolverAIniciarSesion()
        {
            var contexto = Escenario();

            Assert.Equal(TipoError.NoAutorizado, (await Servicio(contexto, Rol.SuperAdmin, null).AceptarAsync("SOL-26-002")).Error);
            Assert.Equal(EstadoSolicitud.Pendiente, Leer(contexto, "SOL-26-002").Estado);
        }

        [Fact]
        public async Task UnUsuarioDesactivadoNoCambiaNada()
        {
            var contexto = Escenario();

            Assert.Equal(TipoError.NoAutorizado, (await Servicio(contexto, Rol.SuperAdmin, InactivoId).AceptarAsync("SOL-26-002")).Error);
            Assert.Empty(contexto.Bitacora);
        }

        [Fact]
        public async Task SiDosPersonasRespondenALaVezLaSegundaRecibeConflictoSinBitacora()
        {
            var opciones = BaseDePrueba.Opciones();
            var contexto = Base(new ContextoQueFalla(opciones));
            Agregar(contexto, "SOL-26-001", 2, SolicitanteId, porAprobar: false);
            ((ContextoQueFalla)contexto).Falla = new DbUpdateConcurrencyException("otra persona respondió");

            var resultado = await Servicio(contexto, Rol.SuperAdmin, AdminId).AceptarAsync("SOL-26-001");

            Assert.Equal(TipoError.Conflicto, resultado.Error);
            Assert.Equal("Solo se pueden aceptar solicitudes pendientes.", resultado.Mensaje);
        }
    }
}
