using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using SistemaSolicitudesApplication.Auth;
using SistemaSolicitudesApplication.Common;
using SistemaSolicitudesApplication.Common.Interfaces;
using SistemaSolicitudesApplication.Usuarios;
using SistemaSolicitudesCore.Entidades.Auditoria;
using SistemaSolicitudesCore.Entidades.Catalogos;
using SistemaSolicitudesCore.Entidades.Ordenes;
using SistemaSolicitudesCore.Entidades.Usuarios;
using SistemaSolicitudesInfrastructure.Data;

namespace SistemaSolicitudes.Tests.Application
{
    public class UsuarioServiceTests
    {
        private const int Admin = 1, OtroAdmin = 2, Tecnico = 3, Solicitante = 4;
        private const int RolAdmin = 1, RolTecnico = 2, RolSolicitante = 3;

        private sealed class HasherDePrueba : IContrasenaHasher
        {
            public string Hashear(string contrasena) => "hash:" + contrasena;
            public VerificacionContrasena Verificar(string hash, string contrasena) =>
                hash == "hash:" + contrasena ? VerificacionContrasena.Correcta : VerificacionContrasena.Incorrecta;
            public bool EsHash(string valor) => valor.StartsWith("hash:");
        }

        private static Usuario Persona(int id, string correo, int rolId, bool activo = true, int? areaId = null) => new()
        {
            Id = id, Nombre = "Nombre" + id, Apellido = "Apellido" + id, Correo = correo, Contrasena = "hash:Contrasena" + id,
            activo = activo, RolId = rolId, AreaId = areaId, FechaCreacion = RelojDePrueba.Ahora
        };

        private static (UsuarioService Servicio, AplicacionDbContext Contexto, IntentosLoginService Intentos) Preparar(int? actualId = Admin, string? rol = Rol.SuperAdmin)
        {
            var contexto = BaseDePrueba.Nueva();
            contexto.Roles.AddRange(new Rol { Id = RolAdmin, RolNombre = Rol.SuperAdmin }, new Rol { Id = RolTecnico, RolNombre = Rol.Tecnico },
                new Rol { Id = RolSolicitante, RolNombre = Rol.Solicitante });
            contexto.Areas.Add(new Area { Id = 1, Nombre = "Mantenimiento" });
            contexto.Areas.Add(new Area { Id = 2, Nombre = "Dirección" });
            contexto.Usuarios.AddRange(
                Persona(Admin, "admin@t.mx", RolAdmin),
                Persona(OtroAdmin, "admin2@t.mx", RolAdmin),
                Persona(Tecnico, "tec@t.mx", RolTecnico, areaId: 1),
                Persona(Solicitante, "sol@t.mx", RolSolicitante, areaId: 2));
            contexto.SaveChanges();

            var intentos = new IntentosLoginService(new MemoryCache(new MemoryCacheOptions()));
            var servicio = new UsuarioService(contexto, new RelojDePrueba(), new UsuarioDePrueba(actualId, rol), new HasherDePrueba(), intentos, null);
            return (servicio, contexto, intentos);
        }

        private static CrearUsuarioDto Nuevo(string correo = "nuevo@t.mx", string contrasena = "Contrasena1", int rolId = RolTecnico) => new()
        {
            Nombre = "Nuevo", Apellido = "Usuario", Correo = correo, Contrasena = contrasena, RolId = rolId, AreaId = 1
        };

        private static ActualizarUsuarioDto Edicion(int rolId, int? areaId, string correo = "tec@t.mx") => new()
        {
            Nombre = "Nombre3", Apellido = "Apellido3", Correo = correo, RolId = rolId, AreaId = areaId
        };

        // ---------- Acceso ----------

        [Fact]
        public async Task SinSesionNoHacePorNadaNiLista()
        {
            var (servicio, _, _) = Preparar(actualId: null);

            Assert.Equal(TipoError.NoAutorizado, (await servicio.ListarAsync(null, null, null)).Error);
            Assert.Equal(TipoError.NoAutorizado, (await servicio.CrearAsync(Nuevo())).Error);
        }

        [Theory]
        [InlineData(Rol.Tecnico)]
        [InlineData(Rol.JefeEjecutor)]
        [InlineData(Rol.Solicitante)]
        public async Task SoloElAdministradorGestionaUsuarios(string rol)
        {
            var (servicio, contexto, _) = Preparar(Tecnico, rol);

            Assert.Equal(TipoError.Prohibido, (await servicio.CrearAsync(Nuevo())).Error);
            Assert.Equal(TipoError.Prohibido, (await servicio.DesactivarAsync(Solicitante, "x")).Error);
            Assert.Equal(TipoError.Prohibido, (await servicio.RestablecerContrasenaAsync(Solicitante)).Error);
            Assert.True((await contexto.Usuarios.FindAsync(Solicitante))!.activo);
        }

        [Fact]
        public async Task UnAdministradorDesactivadoConTokenViejoNoPuedeGestionar()
        {
            var (servicio, contexto, _) = Preparar();
            (await contexto.Usuarios.FindAsync(Admin))!.activo = false;
            await contexto.SaveChangesAsync();

            Assert.Equal(TipoError.NoAutorizado, (await servicio.CrearAsync(Nuevo())).Error);
        }

        // ---------- Consultas ----------

        [Fact]
        public async Task ListaFiltraPorTextoEstadoYRolSinMostrarContrasenas()
        {
            var (servicio, contexto, _) = Preparar();
            (await contexto.Usuarios.FindAsync(Solicitante))!.activo = false;
            await contexto.SaveChangesAsync();

            Assert.Equal(4, (await servicio.ListarAsync(null, null, null)).Valor!.Count);
            Assert.Equal([Tecnico], (await servicio.ListarAsync("tec@", null, null)).Valor!.Select(u => u.Id));
            Assert.Equal([Solicitante], (await servicio.ListarAsync(null, false, null)).Valor!.Select(u => u.Id));
            Assert.Equal([Admin, OtroAdmin], (await servicio.ListarAsync(null, true, RolAdmin)).Valor!.Select(u => u.Id).OrderBy(i => i));
            Assert.All((await servicio.ListarAsync(null, null, null)).Valor!, u => Assert.DoesNotContain("hash", System.Text.Json.JsonSerializer.Serialize(u)));
        }

        [Fact]
        public async Task ObtenerUnUsuarioQueNoExisteEsNoEncontrado()
        {
            var (servicio, _, _) = Preparar();

            Assert.Equal(TipoError.NoEncontrado, (await servicio.ObtenerAsync(99)).Error);
            var dto = (await servicio.ObtenerAsync(Tecnico)).Valor!;
            Assert.Equal(Rol.Tecnico, dto.Rol);
            Assert.Equal("Mantenimiento", dto.Area);
        }

        // ---------- Alta ----------

        [Fact]
        public async Task CrearGuardaElHashLaFechaYLaBitacora()
        {
            var (servicio, contexto, _) = Preparar();

            var resultado = await servicio.CrearAsync(Nuevo(correo: "  Nuevo@T.mx "));

            Assert.True(resultado.Exito);
            var usuario = await contexto.Usuarios.SingleAsync(u => u.Id == resultado.Valor!.Id);
            Assert.Equal("Nuevo@T.mx", usuario.Correo);
            Assert.Equal("hash:Contrasena1", usuario.Contrasena);
            Assert.True(usuario.activo);
            Assert.Equal(RelojDePrueba.Ahora, usuario.FechaCreacion);
            var registro = await contexto.Bitacora.SingleAsync();
            Assert.Equal((EntidadBitacora.Usuario, usuario.Id.ToString(), AccionBitacora.UsuarioCreado, Admin), (registro.Entidad, registro.Clave, registro.Accion, registro.UsuarioId));
            Assert.DoesNotContain("Contrasena1", registro.Detalle);
        }

        [Theory]
        [InlineData("", "Apellido", "a@t.mx")]
        [InlineData("Ana", "", "a@t.mx")]
        [InlineData("Ana", "Apellido", "sin-arroba")]
        [InlineData("Ana", "Apellido", "dos@@t.mx")]
        [InlineData("Ana", "Apellido", "con espacio@t.mx")]
        [InlineData("Ana", "Apellido", "Ana <a@t.mx>")]
        public async Task CrearRechazaDatosInvalidos(string nombre, string apellido, string correo)
        {
            var (servicio, contexto, _) = Preparar();
            var datos = Nuevo(correo);
            datos.Nombre = nombre;
            datos.Apellido = apellido;

            Assert.Equal(TipoError.Invalido, (await servicio.CrearAsync(datos)).Error);
            Assert.Equal(4, await contexto.Usuarios.CountAsync());
        }

        [Fact]
        public async Task CrearRespetaLosLargosMaximosDeLaBase()
        {
            var (servicio, _, _) = Preparar();

            var nombre = Nuevo(); nombre.Nombre = new string('a', 26);
            var apellido = Nuevo(); apellido.Apellido = new string('a', 51);
            var correo = Nuevo(correo: new string('a', 46) + "@t.mx");
            var exacto = Nuevo(correo: "b@t.mx"); exacto.Nombre = new string('a', 25); exacto.Apellido = new string('a', 50);

            Assert.Equal(TipoError.Invalido, (await servicio.CrearAsync(nombre)).Error);
            Assert.Equal(TipoError.Invalido, (await servicio.CrearAsync(apellido)).Error);
            Assert.Equal(TipoError.Invalido, (await servicio.CrearAsync(correo)).Error);
            Assert.True((await servicio.CrearAsync(exacto)).Exito);
        }

        [Theory]
        [InlineData("corta1")]
        [InlineData("        ")]
        [InlineData("")]
        public async Task CrearExigeUnaContrasenaDeAlMenosOchoCaracteres(string contrasena)
        {
            var (servicio, _, _) = Preparar();

            Assert.Equal(TipoError.Invalido, (await servicio.CrearAsync(Nuevo(contrasena: contrasena))).Error);
            Assert.Equal(TipoError.Invalido, (await servicio.CrearAsync(Nuevo(contrasena: new string('a', 257)))).Error);
            Assert.True((await servicio.CrearAsync(Nuevo(contrasena: "12345678"))).Exito);
        }

        [Fact]
        public async Task CrearRechazaCorreoRepetidoSinImportarMayusculas()
        {
            var (servicio, contexto, _) = Preparar();

            Assert.Equal(TipoError.Conflicto, (await servicio.CrearAsync(Nuevo(correo: "TEC@t.mx"))).Error);
            Assert.Equal(4, await contexto.Usuarios.CountAsync());
        }

        [Fact]
        public async Task CrearConElIndiceUnicoRepetidoPorCarreraEsConflicto()
        {
            var contexto = new ContextoQueFalla(BaseDePrueba.Opciones());
            contexto.Roles.Add(new Rol { Id = RolAdmin, RolNombre = Rol.SuperAdmin });
            contexto.Usuarios.Add(Persona(Admin, "admin@t.mx", RolAdmin));
            contexto.SaveChanges();
            var servicio = new UsuarioService(contexto, new RelojDePrueba(), new UsuarioDePrueba(Admin, Rol.SuperAdmin), new HasherDePrueba(),
                new IntentosLoginService(new MemoryCache(new MemoryCacheOptions())), null);
            contexto.Falla = new LlaveDuplicadaException("dup", new Exception());
            var datos = Nuevo(rolId: RolAdmin);
            datos.AreaId = null;

            Assert.Equal(TipoError.Conflicto, (await servicio.CrearAsync(datos)).Error);
        }

        [Fact]
        public async Task CrearConRolOAreaInexistentesEsInvalido()
        {
            var (servicio, _, _) = Preparar();
            var rolMalo = Nuevo(); rolMalo.RolId = 99;
            var areaMala = Nuevo(); areaMala.AreaId = 99;

            Assert.Equal(TipoError.Invalido, (await servicio.CrearAsync(rolMalo)).Error);
            Assert.Equal(TipoError.Invalido, (await servicio.CrearAsync(areaMala)).Error);
        }

        // ---------- Edición ----------

        [Fact]
        public async Task ActualizarCambiaLosDatosYDejaConstanciaDeLoQueCambio()
        {
            var (servicio, contexto, _) = Preparar();

            var resultado = await servicio.ActualizarAsync(Tecnico, Edicion(RolSolicitante, 2, "nuevo@t.mx"));

            Assert.True(resultado.Exito);
            var usuario = await contexto.Usuarios.FindAsync(Tecnico);
            Assert.Equal((RolSolicitante, 2, "nuevo@t.mx"), (usuario!.RolId, usuario.AreaId, usuario.Correo));
            var registro = await contexto.Bitacora.SingleAsync();
            Assert.Equal(AccionBitacora.UsuarioActualizado, registro.Accion);
            Assert.Contains("rol TECNICO a SOLICITANTE", registro.Detalle);
        }

        [Fact]
        public async Task ActualizarSinCambiosNoEscribeEnLaBitacora()
        {
            var (servicio, contexto, _) = Preparar();

            Assert.True((await servicio.ActualizarAsync(Tecnico, Edicion(RolTecnico, 1))).Exito);
            Assert.Empty(contexto.Bitacora);
        }

        [Fact]
        public async Task ActualizarNoDejaElCorreoDeOtroPeroSiElPropio()
        {
            var (servicio, _, _) = Preparar();

            Assert.Equal(TipoError.Conflicto, (await servicio.ActualizarAsync(Tecnico, Edicion(RolTecnico, 1, "sol@t.mx"))).Error);
            Assert.True((await servicio.ActualizarAsync(Tecnico, Edicion(RolTecnico, 1, "TEC@t.mx"))).Exito);
        }

        [Fact]
        public async Task ActualizarUnUsuarioQueNoExisteEsNoEncontrado()
        {
            var (servicio, _, _) = Preparar();

            Assert.Equal(TipoError.NoEncontrado, (await servicio.ActualizarAsync(99, Edicion(RolTecnico, 1))).Error);
        }

        [Fact]
        public async Task ElUnicoAdministradorActivoNoPuedeCambiarDeRol()
        {
            var (servicio, contexto, _) = Preparar();
            (await contexto.Usuarios.FindAsync(OtroAdmin))!.activo = false;
            await contexto.SaveChangesAsync();

            var resultado = await servicio.ActualizarAsync(Admin, new ActualizarUsuarioDto { Nombre = "Nombre1", Apellido = "Apellido1", Correo = "admin@t.mx", RolId = RolTecnico });

            Assert.Equal(TipoError.Conflicto, resultado.Error);
            Assert.Equal(RolAdmin, (await contexto.Usuarios.FindAsync(Admin))!.RolId);
        }

        [Fact]
        public async Task SiHayOtroAdministradorSePuedeCambiarElRolDeUno()
        {
            var (servicio, _, _) = Preparar();

            var resultado = await servicio.ActualizarAsync(OtroAdmin, new ActualizarUsuarioDto { Nombre = "Nombre2", Apellido = "Apellido2", Correo = "admin2@t.mx", RolId = RolTecnico });

            Assert.True(resultado.Exito);
        }

        [Fact]
        public async Task UnTecnicoConOrdenesAbiertasNoCambiaDeRolPeroConLasCerradasSi()
        {
            var (servicio, contexto, _) = Preparar();
            contexto.OrdenesDeTrabajo.Add(new OrdenDePrueba { Num_control = 1, TecnicoIdAsignado = Tecnico, Estado = EstadoOrden.EnProceso });
            await contexto.SaveChangesAsync();

            Assert.Equal(TipoError.Conflicto, (await servicio.ActualizarAsync(Tecnico, Edicion(RolSolicitante, 1))).Error);

            OrdenDePrueba.Fijar(await contexto.OrdenesDeTrabajo.SingleAsync(), nameof(OrdenDeTrabajo.Estado), EstadoOrden.Cerrada);
            await contexto.SaveChangesAsync();
            Assert.True((await servicio.ActualizarAsync(Tecnico, Edicion(RolSolicitante, 1))).Exito);
        }

        [Fact]
        public async Task ElJefeDeUnAreaNoCambiaDeAreaHastaQuitarleLaJefatura()
        {
            var (servicio, contexto, _) = Preparar();
            (await contexto.Areas.FindAsync(1))!.JefeId = Tecnico;
            await contexto.SaveChangesAsync();

            Assert.Equal(TipoError.Conflicto, (await servicio.ActualizarAsync(Tecnico, Edicion(RolTecnico, 2))).Error);
            Assert.True((await servicio.ActualizarAsync(Tecnico, Edicion(RolTecnico, 1, "tec2@t.mx"))).Exito);
        }

        // ---------- Baja y reactivación ----------

        [Fact]
        public async Task DesactivarDejaElMotivoEnLaBitacoraYBloqueaLaCuenta()
        {
            var (servicio, contexto, _) = Preparar();

            var resultado = await servicio.DesactivarAsync(Solicitante, "  Dejó la institución ");

            Assert.True(resultado.Exito);
            Assert.False(resultado.Valor!.Activo);
            Assert.False((await contexto.Usuarios.FindAsync(Solicitante))!.activo);
            var registro = await contexto.Bitacora.SingleAsync();
            Assert.Equal((AccionBitacora.UsuarioDesactivado, "Dejó la institución", Solicitante.ToString()), (registro.Accion, registro.Detalle, registro.Clave));
            Assert.False(await CuentaVigente.EsVigenteAsync(contexto, Solicitante, Rol.Solicitante));
        }

        [Fact]
        public async Task DesactivarExigeMotivoYNoAdmiteUnoLargo()
        {
            var (servicio, _, _) = Preparar();

            Assert.Equal(TipoError.Invalido, (await servicio.DesactivarAsync(Solicitante, "  ")).Error);
            Assert.Equal(TipoError.Invalido, (await servicio.DesactivarAsync(Solicitante, new string('a', 301))).Error);
        }

        [Fact]
        public async Task NoPuedeDesactivarSuPropiaCuenta()
        {
            var (servicio, contexto, _) = Preparar();

            Assert.Equal(TipoError.Conflicto, (await servicio.DesactivarAsync(Admin, "x")).Error);
            Assert.True((await contexto.Usuarios.FindAsync(Admin))!.activo);
        }

        [Fact]
        public async Task NoDesactivaAlUnicoAdministradorActivo()
        {
            var (servicio, contexto, _) = Preparar();
            (await contexto.Usuarios.FindAsync(Admin))!.activo = false;
            await contexto.SaveChangesAsync();
            var (otro, _, _) = (new UsuarioService(contexto, new RelojDePrueba(), new UsuarioDePrueba(OtroAdmin, Rol.SuperAdmin), new HasherDePrueba(),
                new IntentosLoginService(new MemoryCache(new MemoryCacheOptions())), null), 0, 0);

            // OtroAdmin es el único activo: otro administrador (ya inactivo) no puede ser desactivado de nuevo, y él no puede desactivarse
            Assert.Equal(TipoError.Conflicto, (await otro.DesactivarAsync(OtroAdmin, "x")).Error);
            Assert.Equal(TipoError.Conflicto, (await otro.DesactivarAsync(Admin, "x")).Error);
        }

        [Fact]
        public async Task NoDesactivaAlJefeDeUnArea()
        {
            var (servicio, contexto, _) = Preparar();
            (await contexto.Areas.FindAsync(2))!.JefeId = Solicitante;
            await contexto.SaveChangesAsync();

            Assert.Equal(TipoError.Conflicto, (await servicio.DesactivarAsync(Solicitante, "x")).Error);
        }

        [Fact]
        public async Task NoDesactivaAUnTecnicoConOrdenesAbiertasNiConHerramientasPrestadas()
        {
            var (servicio, contexto, _) = Preparar();
            contexto.OrdenesDeTrabajo.Add(new OrdenDePrueba { Num_control = 1, TecnicoIdAsignado = Tecnico, Estado = EstadoOrden.FinalizadaTecnico });
            await contexto.SaveChangesAsync();
            Assert.Equal(TipoError.Conflicto, (await servicio.DesactivarAsync(Tecnico, "x")).Error);

            OrdenDePrueba.Fijar(await contexto.OrdenesDeTrabajo.SingleAsync(), nameof(OrdenDeTrabajo.Estado), EstadoOrden.Cancelada);
            contexto.OrdenHerramientas.Add(new OrdenHerramienta { Num_Control = 1, Cod_Herramientas = 1, Cantidad_Utilizada = 1, TecnicoId = Tecnico, FechaPrestamo = RelojDePrueba.Ahora });
            await contexto.SaveChangesAsync();
            Assert.Equal(TipoError.Conflicto, (await servicio.DesactivarAsync(Tecnico, "x")).Error);

            (await contexto.OrdenHerramientas.SingleAsync()).Estado = EstadoPrestamo.Devuelta;
            await contexto.SaveChangesAsync();
            Assert.True((await servicio.DesactivarAsync(Tecnico, "x")).Exito);
        }

        [Fact]
        public async Task NoDesactivaAUnTecnicoConPeticionesDeHerramientaPendientes()
        {
            var (servicio, contexto, _) = Preparar();
            contexto.OrdenHerramientas.Add(OrdenHerramienta.Solicitar(1, 1, 1, Tecnico, RelojDePrueba.Ahora));
            await contexto.SaveChangesAsync();

            Assert.Equal(TipoError.Conflicto, (await servicio.DesactivarAsync(Tecnico, "x")).Error);
        }

        [Fact]
        public async Task CambiarOReestablecerLaContrasenaDejaLaFechaParaInvalidarLosTokensViejos()
        {
            var (servicio, contexto, _) = Preparar();

            await servicio.RestablecerContrasenaAsync(Solicitante);
            Assert.NotNull((await contexto.Usuarios.AsNoTracking().SingleAsync(u => u.Id == Solicitante)).ContrasenaCambiadaEn);

            var propio = new UsuarioService(contexto, new RelojDePrueba(), new UsuarioDePrueba(Tecnico, Rol.Tecnico), new HasherDePrueba(),
                new IntentosLoginService(new MemoryCache(new MemoryCacheOptions())), null);
            Assert.Null((await contexto.Usuarios.AsNoTracking().SingleAsync(u => u.Id == Tecnico)).ContrasenaCambiadaEn);
            await propio.CambiarContrasenaPropiaAsync("Contrasena3", "OtraClave123");
            Assert.NotNull((await contexto.Usuarios.AsNoTracking().SingleAsync(u => u.Id == Tecnico)).ContrasenaCambiadaEn);
        }

        [Fact]
        public async Task DesactivarDosVecesOUnoQueNoExisteFalla()
        {
            var (servicio, _, _) = Preparar();

            Assert.True((await servicio.DesactivarAsync(Solicitante, "x")).Exito);
            Assert.Equal(TipoError.Conflicto, (await servicio.DesactivarAsync(Solicitante, "x")).Error);
            Assert.Equal(TipoError.NoEncontrado, (await servicio.DesactivarAsync(99, "x")).Error);
        }

        [Fact]
        public async Task ReactivarVuelveAActivarYLimpiaElBloqueoDeIntentos()
        {
            var (servicio, contexto, intentos) = Preparar();
            await servicio.DesactivarAsync(Solicitante, "x");
            for (var i = 0; i < IntentosLoginService.MaximoIntentos; i++) intentos.RegistrarFallo("sol@t.mx");
            Assert.NotNull(intentos.TiempoBloqueoRestante("sol@t.mx"));

            var resultado = await servicio.ReactivarAsync(Solicitante);

            Assert.True(resultado.Valor!.Activo);
            Assert.Null(intentos.TiempoBloqueoRestante("sol@t.mx"));
            Assert.Equal(AccionBitacora.UsuarioReactivado, (await contexto.Bitacora.OrderBy(b => b.Id).LastAsync()).Accion);
            Assert.Equal(TipoError.Conflicto, (await servicio.ReactivarAsync(Solicitante)).Error);
            Assert.Equal(TipoError.NoEncontrado, (await servicio.ReactivarAsync(99)).Error);
        }

        // ---------- Contraseñas ----------

        [Fact]
        public async Task RestablecerGeneraUnaContrasenaTemporalQueSoloSeVeUnaVezYDesbloquea()
        {
            var (servicio, contexto, intentos) = Preparar();
            for (var i = 0; i < IntentosLoginService.MaximoIntentos; i++) intentos.RegistrarFallo("sol@t.mx");

            var resultado = await servicio.RestablecerContrasenaAsync(Solicitante);

            Assert.True(resultado.Exito);
            var temporal = resultado.Valor!.ContrasenaTemporal;
            Assert.Equal(12, temporal.Length);
            var usuario = await contexto.Usuarios.FindAsync(Solicitante);
            Assert.Equal("hash:" + temporal, usuario!.Contrasena);
            Assert.True(usuario.DebeCambiarContrasena);
            Assert.Null(intentos.TiempoBloqueoRestante("sol@t.mx"));
            var registro = await contexto.Bitacora.SingleAsync();
            Assert.Equal(AccionBitacora.ContrasenaRestablecida, registro.Accion);
            Assert.Null(registro.Detalle);
        }

        [Fact]
        public async Task CadaRestablecimientoGeneraUnaContrasenaDistinta()
        {
            var (servicio, _, _) = Preparar();

            var uno = (await servicio.RestablecerContrasenaAsync(Solicitante)).Valor!.ContrasenaTemporal;
            var dos = (await servicio.RestablecerContrasenaAsync(Solicitante)).Valor!.ContrasenaTemporal;

            Assert.NotEqual(uno, dos);
        }

        [Fact]
        public async Task RestablecerUnUsuarioQueNoExisteEsNoEncontrado()
        {
            var (servicio, contexto, _) = Preparar();

            Assert.Equal(TipoError.NoEncontrado, (await servicio.RestablecerContrasenaAsync(99)).Error);
            Assert.Equal("hash:Contrasena4", (await contexto.Usuarios.FindAsync(Solicitante))!.Contrasena);
        }

        [Fact]
        public async Task UnUsuarioNuevoDebeCambiarSuContrasenaYAlCambiarlaYaNo()
        {
            var (servicio, contexto, _) = Preparar(Admin);
            var creado = (await servicio.CrearAsync(Nuevo())).Valor!;
            Assert.True((await contexto.Usuarios.FindAsync(creado.Id))!.DebeCambiarContrasena);

            var propio = new UsuarioService(contexto, new RelojDePrueba(), new UsuarioDePrueba(creado.Id, Rol.Tecnico), new HasherDePrueba(),
                new IntentosLoginService(new MemoryCache(new MemoryCacheOptions())), null);
            Assert.True((await propio.CambiarContrasenaPropiaAsync("Contrasena1", "OtraClave123")).Exito);

            Assert.False((await contexto.Usuarios.FindAsync(creado.Id))!.DebeCambiarContrasena);
        }

        [Fact]
        public async Task CualquierUsuarioCambiaSuPropiaContrasenaConLaActual()
        {
            var (servicio, contexto, _) = Preparar(Solicitante, Rol.Solicitante);

            var resultado = await servicio.CambiarContrasenaPropiaAsync("Contrasena4", "NuevaClave1");

            Assert.True(resultado.Exito);
            Assert.Equal("hash:NuevaClave1", (await contexto.Usuarios.FindAsync(Solicitante))!.Contrasena);
            Assert.Equal(AccionBitacora.ContrasenaCambiada, (await contexto.Bitacora.SingleAsync()).Accion);
        }

        [Fact]
        public async Task CambiarLaPropiaContrasenaConLaActualIncorrectaFallaYSeBloqueaTrasCincoIntentos()
        {
            var (servicio, contexto, _) = Preparar(Solicitante, Rol.Solicitante);

            for (var i = 1; i < IntentosLoginService.MaximoIntentos; i++)
                Assert.Equal(TipoError.Invalido, (await servicio.CambiarContrasenaPropiaAsync("mala", "NuevaClave1")).Error);
            Assert.Equal(TipoError.DemasiadosIntentos, (await servicio.CambiarContrasenaPropiaAsync("mala", "NuevaClave1")).Error);
            // Ya bloqueado, ni la contraseña correcta pasa
            Assert.Equal(TipoError.DemasiadosIntentos, (await servicio.CambiarContrasenaPropiaAsync("Contrasena4", "NuevaClave1")).Error);
            Assert.Equal("hash:Contrasena4", (await contexto.Usuarios.FindAsync(Solicitante))!.Contrasena);
        }

        [Fact]
        public async Task CambiarLaPropiaContrasenaValidaLaNuevaYLaSesion()
        {
            var (servicio, _, _) = Preparar(Solicitante, Rol.Solicitante);

            Assert.Equal(TipoError.Invalido, (await servicio.CambiarContrasenaPropiaAsync("Contrasena4", "corta")).Error);
            Assert.Equal(TipoError.Invalido, (await servicio.CambiarContrasenaPropiaAsync("Contrasena4", "Contrasena4")).Error);
            Assert.Equal(TipoError.Invalido, (await servicio.CambiarContrasenaPropiaAsync("", "NuevaClave1")).Error);
            Assert.Equal(TipoError.Invalido, (await servicio.CambiarContrasenaPropiaAsync(new string('a', 257), "NuevaClave1")).Error);
        }

        [Fact]
        public async Task CambiarLaPropiaContrasenaSinSesionOConCuentaInactivaNoAutoriza()
        {
            var (sinSesion, _, _) = Preparar(actualId: null, rol: null);
            Assert.Equal(TipoError.NoAutorizado, (await sinSesion.CambiarContrasenaPropiaAsync("Contrasena4", "NuevaClave1")).Error);

            var (servicio, contexto, _) = Preparar(Solicitante, Rol.Solicitante);
            (await contexto.Usuarios.FindAsync(Solicitante))!.activo = false;
            await contexto.SaveChangesAsync();
            Assert.Equal(TipoError.NoAutorizado, (await servicio.CambiarContrasenaPropiaAsync("Contrasena4", "NuevaClave1")).Error);
        }
    }
}
