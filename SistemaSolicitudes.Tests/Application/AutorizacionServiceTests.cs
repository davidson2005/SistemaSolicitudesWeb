using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using SistemaSolicitudesApplication.Common;
using SistemaSolicitudesApplication.Common.Interfaces;
using SistemaSolicitudesApplication.Ordenes;
using SistemaSolicitudesCore.Entidades.Auditoria;
using SistemaSolicitudesCore.Entidades.Ordenes;
using SistemaSolicitudesCore.Entidades.Usuarios;
using SistemaSolicitudesInfrastructure.Data;
using System.Globalization;
using System.Security.Cryptography;

namespace SistemaSolicitudes.Tests.Application
{
    public class AutorizacionServiceTests
    {
        private const int NumControl = 1;
        private const int AdminId = 1, JefeId = 2, SubdirId = 3, FinanzasId = 4, TecnicoId = 5, SolicitanteId = 6;
        private static readonly DateTime Ahora = RelojDePrueba.Ahora;

        private static int IdDe(string? rol) => rol switch
        {
            Rol.SuperAdmin => AdminId,
            Rol.JefeEjecutor => JefeId,
            Rol.SubdirAdmin => SubdirId,
            Rol.Finanzas => FinanzasId,
            Rol.Tecnico => TecnicoId,
            _ => SolicitanteId
        };

        // Una orden en el paso de autorización pedido (con su dictamen de 1500.50 si es interna) y un servicio que actúa
        // como el rol dado
        private static (AutorizacionService Servicio, ContextoQueFalla Contexto, AlmacenDePrueba Almacen) Preparar(
            AutorizacionOrden autorizacion, string? rol = Rol.JefeEjecutor, EstadoOrden estado = EstadoOrden.EnDiagnostico,
            TipoEjecucion ejecucion = TipoEjecucion.Interno, decimal? costoEstimado = 1500.50m, bool sinSesion = false,
            bool cuentaActiva = true, string? rolEnLaBase = null)
        {
            var contexto = new ContextoQueFalla(BaseDePrueba.Opciones());
            // Cada usuario con su rol en la base: el servicio revisa que la cuenta siga activa y con el rol de su token.
            // Quien actúa puede estar dado de baja o tener otro rol en la base (cuentaActiva, rolEnLaBase)
            var roles = new Dictionary<string, Rol>();
            foreach (var nombreRol in new[] { Rol.SuperAdmin, Rol.JefeEjecutor, Rol.SubdirAdmin, Rol.Finanzas, Rol.Tecnico, Rol.Solicitante })
            {
                roles[nombreRol] = new Rol { Id = roles.Count + 1, RolNombre = nombreRol };
                contexto.Roles.Add(roles[nombreRol]);
            }
            var actua = sinSesion ? (int?)null : IdDe(rol);
            foreach (var (id, nombre, nombreRol) in new[] { (AdminId, "Admin", Rol.SuperAdmin), (JefeId, "Jefe", Rol.JefeEjecutor), (SubdirId, "Subdir", Rol.SubdirAdmin),
                (FinanzasId, "Finanzas", Rol.Finanzas), (TecnicoId, "Tecnico", Rol.Tecnico), (SolicitanteId, "Soli", Rol.Solicitante) })
            {
                var rolDelUsuario = roles[id == actua && rolEnLaBase is not null ? rolEnLaBase : nombreRol];
                contexto.Usuarios.Add(new Usuario
                {
                    Id = id, Nombre = nombre, Apellido = "Prueba", FechaCreacion = Ahora, Rol = rolDelUsuario, RolId = rolDelUsuario.Id,
                    activo = id != actua || cuentaActiva
                });
            }

            contexto.OrdenesDeTrabajo.Add(new OrdenDePrueba
            {
                Num_control = NumControl,
                Folio_Solicitud = "SOL-26-001",
                TipoServicioId = 1,
                TecnicoIdAsignado = ejecucion == TipoEjecucion.Interno ? TecnicoId : null,
                FechaRealizacion = Ahora,
                TrabajoARealizar = "Reparar el aire",
                Ejecucion = ejecucion,
                ProveedorExterno = ejecucion == TipoEjecucion.Externo ? "ACME" : null,
                Estado = estado,
                Autorizacion = autorizacion
            });
            if (ejecucion == TipoEjecucion.Interno && costoEstimado is not null)
                contexto.Dictamenes.Add(Dictamen.Crear(NumControl, TecnicoId, "Falla", true, costoEstimado, null, Ahora));
            contexto.SaveChanges();

            var almacen = new AlmacenDePrueba();
            var servicio = new AutorizacionService(contexto, new RelojDePrueba(), new UsuarioDePrueba(sinSesion ? null : IdDe(rol), rol),
                almacen, NullLogger<AutorizacionService>.Instance);
            return (servicio, contexto, almacen);
        }

        private static OrdenDeTrabajo Orden(AplicacionDbContext contexto) =>
            contexto.OrdenesDeTrabajo.AsNoTracking().Single(o => o.Num_control == NumControl);

        private static List<DecisionAutorizacion> Decisiones(AplicacionDbContext contexto) =>
            contexto.DecisionesAutorizacion.AsNoTracking().OrderBy(d => d.Id).ToList();

        private static AutorizarOrdenDto Datos(string? partida = "35101", decimal? monto = 1500.50m, string? motivo = null) =>
            new() { Partida = partida, MontoAutorizado = monto, MotivoCambioMonto = motivo };

        // ---------- Validar ----------

        [Fact]
        public async Task ValidarPasaDePorValidarAPorVoBoYDejaDecisionYBitacora()
        {
            var (servicio, contexto, _) = Preparar(AutorizacionOrden.PorValidar);

            var resultado = await servicio.ValidarAsync(NumControl);

            Assert.True(resultado.Exito);
            Assert.Equal(AutorizacionOrden.PorVoBo, Orden(contexto).Autorizacion);
            Assert.Equal(EstadoOrden.EnDiagnostico, Orden(contexto).Estado);
            var decision = Assert.Single(Decisiones(contexto));
            Assert.Equal(AutorizacionOrden.PorValidar, decision.Paso);
            Assert.Equal(ResolucionAutorizacion.Aprobada, decision.Resolucion);
            Assert.Equal(JefeId, decision.UsuarioId);
            Assert.Equal(Ahora, decision.Fecha);
            var registro = Assert.Single(contexto.Bitacora);
            Assert.Equal(AccionBitacora.AutorizacionValidada, registro.Accion);
            Assert.Equal(EntidadBitacora.Orden, registro.Entidad);
            Assert.Equal("1", registro.Clave);
            Assert.Equal(JefeId, registro.UsuarioId);
        }

        [Fact]
        public async Task ValidarLoPuedeHacerSuperAdmin()
        {
            var (servicio, contexto, _) = Preparar(AutorizacionOrden.PorValidar, Rol.SuperAdmin);

            Assert.True((await servicio.ValidarAsync(NumControl)).Exito);
            Assert.Equal(AutorizacionOrden.PorVoBo, Orden(contexto).Autorizacion);
        }

        [Theory]
        [InlineData(Rol.SubdirAdmin)]
        [InlineData(Rol.Finanzas)]
        [InlineData(Rol.Tecnico)]
        [InlineData(Rol.Solicitante)]
        public async Task ValidarEsDelJefeEjecutorYNadaMas(string rol)
        {
            var (servicio, contexto, _) = Preparar(AutorizacionOrden.PorValidar, rol);

            var resultado = await servicio.ValidarAsync(NumControl);

            Assert.Equal(TipoError.Prohibido, resultado.Error);
            Assert.Equal(AutorizacionOrden.PorValidar, Orden(contexto).Autorizacion);
            Assert.Empty(Decisiones(contexto));
        }

        [Fact]
        public async Task ValidarSinSesionConIdEsNoAutorizado()
        {
            var (servicio, contexto, _) = Preparar(AutorizacionOrden.PorValidar, sinSesion: true);

            Assert.Equal(TipoError.NoAutorizado, (await servicio.ValidarAsync(NumControl)).Error);
            Assert.Empty(Decisiones(contexto));
        }

        [Fact]
        public async Task ValidarUnaOrdenQueNoExisteEsNoEncontrado()
        {
            var (servicio, _, _) = Preparar(AutorizacionOrden.PorValidar);

            Assert.Equal(TipoError.NoEncontrado, (await servicio.ValidarAsync(99)).Error);
        }

        [Theory]
        [InlineData(AutorizacionOrden.NoRequiere)]
        [InlineData(AutorizacionOrden.PorVoBo)]
        [InlineData(AutorizacionOrden.PorPresupuesto)]
        [InlineData(AutorizacionOrden.Autorizada)]
        [InlineData(AutorizacionOrden.Rechazada)]
        public async Task ValidarSoloFuncionaEnPorValidar(AutorizacionOrden actual)
        {
            var (servicio, contexto, _) = Preparar(actual);

            Assert.Equal(TipoError.Conflicto, (await servicio.ValidarAsync(NumControl)).Error);
            Assert.Equal(actual, Orden(contexto).Autorizacion);
            Assert.Empty(Decisiones(contexto));
        }

        [Theory]
        [InlineData(EstadoOrden.Cancelada)]
        [InlineData(EstadoOrden.EnProceso)]
        [InlineData(EstadoOrden.Cerrada)]
        public async Task LaAutorizacionNoSeMueveSiLaOrdenYaNoEstaEsperandoElGasto(EstadoOrden estado)
        {
            var (servicio, contexto, _) = Preparar(AutorizacionOrden.PorValidar, estado: estado);

            Assert.Equal(TipoError.Conflicto, (await servicio.ValidarAsync(NumControl)).Error);
            Assert.Equal(AutorizacionOrden.PorValidar, Orden(contexto).Autorizacion);
        }

        // ---------- Visto bueno ----------

        [Fact]
        public async Task VistoBuenoPasaDePorVoBoAPorPresupuesto()
        {
            var (servicio, contexto, _) = Preparar(AutorizacionOrden.PorVoBo, Rol.SubdirAdmin);

            Assert.True((await servicio.DarVistoBuenoAsync(NumControl)).Exito);

            Assert.Equal(AutorizacionOrden.PorPresupuesto, Orden(contexto).Autorizacion);
            var decision = Assert.Single(Decisiones(contexto));
            Assert.Equal(AutorizacionOrden.PorVoBo, decision.Paso);
            Assert.Equal(ResolucionAutorizacion.Aprobada, decision.Resolucion);
            Assert.Equal(SubdirId, decision.UsuarioId);
            Assert.Equal(AccionBitacora.VistoBuenoDado, Assert.Single(contexto.Bitacora).Accion);
        }

        [Theory]
        [InlineData(Rol.JefeEjecutor)]
        [InlineData(Rol.Finanzas)]
        [InlineData(Rol.Tecnico)]
        public async Task VistoBuenoEsDelSubdirectorYNadaMas(string rol)
        {
            var (servicio, contexto, _) = Preparar(AutorizacionOrden.PorVoBo, rol);

            Assert.Equal(TipoError.Prohibido, (await servicio.DarVistoBuenoAsync(NumControl)).Error);
            Assert.Equal(AutorizacionOrden.PorVoBo, Orden(contexto).Autorizacion);
        }

        [Fact]
        public async Task ElSubdirectorNoVeUnaOrdenQueTodaviaEstaPorValidar()
        {
            var (servicio, _, _) = Preparar(AutorizacionOrden.PorValidar, Rol.SubdirAdmin);

            Assert.Equal(TipoError.NoEncontrado, (await servicio.DarVistoBuenoAsync(NumControl)).Error);
        }

        [Fact]
        public async Task VistoBuenoFueraDeSuPasoEsConflicto()
        {
            var (servicio, contexto, _) = Preparar(AutorizacionOrden.PorValidar, Rol.SuperAdmin);

            Assert.Equal(TipoError.Conflicto, (await servicio.DarVistoBuenoAsync(NumControl)).Error);
            Assert.Equal(AutorizacionOrden.PorValidar, Orden(contexto).Autorizacion);
        }

        // ---------- Rechazar ----------

        [Fact]
        public async Task RechazarDejaLaAutorizacionRechazadaSinMoverElEstadoYGuardaElMotivo()
        {
            var (servicio, contexto, _) = Preparar(AutorizacionOrden.PorValidar);

            var resultado = await servicio.RechazarAsync(NumControl, "  Falta justificar  ");

            Assert.True(resultado.Exito);
            Assert.Equal(AutorizacionOrden.Rechazada, Orden(contexto).Autorizacion);
            Assert.Equal(EstadoOrden.EnDiagnostico, Orden(contexto).Estado);
            var decision = Assert.Single(Decisiones(contexto));
            Assert.Equal(AutorizacionOrden.PorValidar, decision.Paso);
            Assert.Equal(ResolucionAutorizacion.Rechazada, decision.Resolucion);
            Assert.Equal("Falta justificar", decision.Motivo);
            var registro = Assert.Single(contexto.Bitacora);
            Assert.Equal(AccionBitacora.AutorizacionRechazada, registro.Accion);
            Assert.Equal("Falta justificar", registro.Detalle);
        }

        [Theory]
        [InlineData(AutorizacionOrden.PorValidar, Rol.JefeEjecutor)]
        [InlineData(AutorizacionOrden.PorVoBo, Rol.SubdirAdmin)]
        [InlineData(AutorizacionOrden.PorPresupuesto, Rol.Finanzas)]
        [InlineData(AutorizacionOrden.PorValidar, Rol.SuperAdmin)]
        [InlineData(AutorizacionOrden.PorVoBo, Rol.SuperAdmin)]
        [InlineData(AutorizacionOrden.PorPresupuesto, Rol.SuperAdmin)]
        public async Task RechazaQuienTieneElPasoActualOSuperAdmin(AutorizacionOrden paso, string rol)
        {
            var (servicio, contexto, _) = Preparar(paso, rol);

            Assert.True((await servicio.RechazarAsync(NumControl, "No")).Exito);

            Assert.Equal(AutorizacionOrden.Rechazada, Orden(contexto).Autorizacion);
            Assert.Equal(paso, Assert.Single(Decisiones(contexto)).Paso);
        }

        [Theory]
        [InlineData(AutorizacionOrden.PorVoBo, Rol.JefeEjecutor)]
        [InlineData(AutorizacionOrden.PorPresupuesto, Rol.JefeEjecutor)]
        [InlineData(AutorizacionOrden.PorPresupuesto, Rol.SubdirAdmin)]
        public async Task QuienNoTieneElPasoActualNoPuedeRechazar(AutorizacionOrden paso, string rol)
        {
            var (servicio, contexto, _) = Preparar(paso, rol);

            var resultado = await servicio.RechazarAsync(NumControl, "No");

            // El subdirector ni siquiera ve una orden que está en Finanzas
            Assert.True(resultado.Error is TipoError.Prohibido or TipoError.NoEncontrado);
            Assert.Equal(paso, Orden(contexto).Autorizacion);
            Assert.Empty(Decisiones(contexto));
        }

        [Theory]
        [InlineData(Rol.Tecnico)]
        [InlineData(Rol.Solicitante)]
        public async Task UnRolAjenoNoPuedeRechazar(string rol)
        {
            var (servicio, _, _) = Preparar(AutorizacionOrden.PorValidar, rol);

            Assert.Equal(TipoError.Prohibido, (await servicio.RechazarAsync(NumControl, "No")).Error);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        public async Task RechazarExigeMotivo(string? motivo)
        {
            var (servicio, contexto, _) = Preparar(AutorizacionOrden.PorValidar);

            Assert.Equal(TipoError.Invalido, (await servicio.RechazarAsync(NumControl, motivo)).Error);
            Assert.Equal(AutorizacionOrden.PorValidar, Orden(contexto).Autorizacion);
        }

        [Fact]
        public async Task ElMotivoDe500CaracteresSeAceptaYElDe501No()
        {
            var (servicio, contexto, _) = Preparar(AutorizacionOrden.PorValidar);

            Assert.Equal(TipoError.Invalido, (await servicio.RechazarAsync(NumControl, new string('a', 501))).Error);
            Assert.True((await servicio.RechazarAsync(NumControl, new string('a', 500))).Exito);
            Assert.Equal(AutorizacionOrden.Rechazada, Orden(contexto).Autorizacion);
        }

        [Theory]
        [InlineData(AutorizacionOrden.Rechazada)]
        [InlineData(AutorizacionOrden.NoRequiere)]
        public async Task NoSeRechazaLoQueYaEstaRechazadoNiLoQueNoLlevaGasto(AutorizacionOrden actual)
        {
            var (servicio, _, _) = Preparar(actual);

            Assert.Equal(TipoError.Conflicto, (await servicio.RechazarAsync(NumControl, "No")).Error);
        }

        [Fact]
        public async Task NoSeRechazaUnaOrdenYaAutorizada()
        {
            var (servicio, contexto, _) = Preparar(AutorizacionOrden.Autorizada, Rol.SuperAdmin, EstadoOrden.EnProceso);

            Assert.Equal(TipoError.Conflicto, (await servicio.RechazarAsync(NumControl, "No")).Error);
            Assert.Equal(AutorizacionOrden.Autorizada, Orden(contexto).Autorizacion);
        }

        // ---------- Reabrir ----------

        [Fact]
        public async Task ReabrirUnaInternaLaRegresaAPorValidarConSuNota()
        {
            var (servicio, contexto, _) = Preparar(AutorizacionOrden.Rechazada);

            Assert.True((await servicio.ReabrirAsync(NumControl, "Se corrigió el dictamen")).Exito);

            Assert.Equal(AutorizacionOrden.PorValidar, Orden(contexto).Autorizacion);
            var decision = Assert.Single(Decisiones(contexto));
            Assert.Equal(AutorizacionOrden.Rechazada, decision.Paso);
            Assert.Equal(ResolucionAutorizacion.Reabierta, decision.Resolucion);
            Assert.Equal("Se corrigió el dictamen", decision.Motivo);
            Assert.Equal(AccionBitacora.AutorizacionReabierta, Assert.Single(contexto.Bitacora).Accion);
        }

        [Fact]
        public async Task ReabrirUnaExternaLaRegresaAPorVoBo()
        {
            var (servicio, contexto, _) = Preparar(AutorizacionOrden.Rechazada, estado: EstadoOrden.Asignada, ejecucion: TipoEjecucion.Externo);

            Assert.True((await servicio.ReabrirAsync(NumControl, "Hay presupuesto")).Exito);

            Assert.Equal(AutorizacionOrden.PorVoBo, Orden(contexto).Autorizacion);
        }

        [Fact]
        public async Task ReabrirLoPuedeHacerSuperAdmin()
        {
            var (servicio, contexto, _) = Preparar(AutorizacionOrden.Rechazada, Rol.SuperAdmin);

            Assert.True((await servicio.ReabrirAsync(NumControl, "Nueva partida")).Exito);
            Assert.Equal(AutorizacionOrden.PorValidar, Orden(contexto).Autorizacion);
        }

        [Theory]
        [InlineData(Rol.SubdirAdmin)]
        [InlineData(Rol.Finanzas)]
        [InlineData(Rol.Tecnico)]
        public async Task ReabrirEsDelJefeEjecutorYNadaMas(string rol)
        {
            var (servicio, contexto, _) = Preparar(AutorizacionOrden.Rechazada, rol);

            Assert.Equal(TipoError.Prohibido, (await servicio.ReabrirAsync(NumControl, "x")).Error);
            Assert.Equal(AutorizacionOrden.Rechazada, Orden(contexto).Autorizacion);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("  ")]
        public async Task ReabrirExigeLaNota(string? nota)
        {
            var (servicio, _, _) = Preparar(AutorizacionOrden.Rechazada);

            Assert.Equal(TipoError.Invalido, (await servicio.ReabrirAsync(NumControl, nota)).Error);
        }

        [Theory]
        [InlineData(AutorizacionOrden.PorValidar)]
        [InlineData(AutorizacionOrden.PorVoBo)]
        [InlineData(AutorizacionOrden.PorPresupuesto)]
        [InlineData(AutorizacionOrden.NoRequiere)]
        public async Task SoloSeReabreLoRechazado(AutorizacionOrden actual)
        {
            var (servicio, _, _) = Preparar(actual);

            Assert.Equal(TipoError.Conflicto, (await servicio.ReabrirAsync(NumControl, "x")).Error);
        }

        [Fact]
        public async Task UnaOrdenCanceladaNoSeReabre()
        {
            var (servicio, contexto, _) = Preparar(AutorizacionOrden.Rechazada, estado: EstadoOrden.Cancelada);

            Assert.Equal(TipoError.Conflicto, (await servicio.ReabrirAsync(NumControl, "x")).Error);
            Assert.Equal(AutorizacionOrden.Rechazada, Orden(contexto).Autorizacion);
            Assert.Equal(EstadoOrden.Cancelada, Orden(contexto).Estado);
        }

        // ---------- Cancelar ----------

        [Fact]
        public async Task CancelarDejaLaOrdenCanceladaYLaAutorizacionRechazada()
        {
            var (servicio, contexto, _) = Preparar(AutorizacionOrden.Rechazada);

            Assert.True((await servicio.CancelarAsync(NumControl, "Ya no se hará")).Exito);

            Assert.Equal(EstadoOrden.Cancelada, Orden(contexto).Estado);
            Assert.Equal(AutorizacionOrden.Rechazada, Orden(contexto).Autorizacion);
            var decision = Assert.Single(Decisiones(contexto));
            Assert.Equal(ResolucionAutorizacion.Cancelada, decision.Resolucion);
            Assert.Equal("Ya no se hará", decision.Motivo);
            Assert.Equal(AccionBitacora.OrdenCanceladaPorRechazo, Assert.Single(contexto.Bitacora).Accion);
        }

        [Fact]
        public async Task CancelarDosVecesEsConflicto()
        {
            var (servicio, contexto, _) = Preparar(AutorizacionOrden.Rechazada);

            Assert.True((await servicio.CancelarAsync(NumControl, "Ya no se hará")).Exito);
            Assert.Equal(TipoError.Conflicto, (await servicio.CancelarAsync(NumControl, "otra vez")).Error);
            Assert.Single(Decisiones(contexto));
        }

        [Theory]
        [InlineData(AutorizacionOrden.PorValidar)]
        [InlineData(AutorizacionOrden.PorPresupuesto)]
        [InlineData(AutorizacionOrden.Autorizada)]
        public async Task SoloSeCancelaUnaOrdenConLaAutorizacionRechazada(AutorizacionOrden actual)
        {
            var (servicio, contexto, _) = Preparar(actual);

            Assert.Equal(TipoError.Conflicto, (await servicio.CancelarAsync(NumControl, "x")).Error);
            Assert.Equal(EstadoOrden.EnDiagnostico, Orden(contexto).Estado);
        }

        [Theory]
        [InlineData(Rol.SubdirAdmin)]
        [InlineData(Rol.Finanzas)]
        public async Task CancelarEsDelJefeEjecutorYNadaMas(string rol)
        {
            var (servicio, _, _) = Preparar(AutorizacionOrden.Rechazada, rol);

            Assert.Equal(TipoError.Prohibido, (await servicio.CancelarAsync(NumControl, "x")).Error);
        }

        [Fact]
        public async Task CancelarExigeMotivo()
        {
            var (servicio, _, _) = Preparar(AutorizacionOrden.Rechazada);

            Assert.Equal(TipoError.Invalido, (await servicio.CancelarAsync(NumControl, " ")).Error);
        }

        // ---------- Autorizar ----------

        [Fact]
        public async Task AutorizarFijaPartidaYMontoGuardaLaCotizacionYPasaLaOrdenAEnProceso()
        {
            var (servicio, contexto, almacen) = Preparar(AutorizacionOrden.PorPresupuesto, Rol.Finanzas);
            var pdf = ArchivosDePrueba.Pdf();

            var resultado = await servicio.AutorizarAsync(NumControl, Datos(), pdf);

            Assert.True(resultado.Exito);
            var orden = Orden(contexto);
            Assert.Equal(AutorizacionOrden.Autorizada, orden.Autorizacion);
            Assert.Equal(EstadoOrden.EnProceso, orden.Estado);
            Assert.Equal("35101", orden.Partida);
            Assert.Equal(1500.50m, orden.MontoAutorizado);

            var cotizacion = contexto.CotizacionesOrden.AsNoTracking().Single();
            Assert.Equal("application/pdf", cotizacion.TipoContenido);
            Assert.Equal(pdf.Length, cotizacion.Tamano);
            Assert.Equal(Convert.ToHexString(SHA256.HashData(pdf)).ToLowerInvariant(), cotizacion.HashSha256);
            Assert.Equal(FinanzasId, cotizacion.UsuarioId);
            Assert.Equal(pdf, almacen.Archivos[cotizacion.NombreArchivo]);

            var decision = Assert.Single(Decisiones(contexto));
            Assert.Equal(AutorizacionOrden.PorPresupuesto, decision.Paso);
            Assert.Equal(ResolucionAutorizacion.Aprobada, decision.Resolucion);
            Assert.Equal("35101", decision.Partida);
            Assert.Equal(1500.50m, decision.MontoAutorizado);
            Assert.Null(decision.Motivo);

            var registro = Assert.Single(contexto.Bitacora);
            Assert.Equal(AccionBitacora.OrdenAutorizada, registro.Accion);
            Assert.Equal("Partida 35101; monto 1500.50", registro.Detalle);
        }

        [Fact]
        public async Task UnaOrdenExternaSeAutorizaSinDictamenYSinMotivoYArrancaEnProceso()
        {
            var (servicio, contexto, _) = Preparar(AutorizacionOrden.PorPresupuesto, Rol.Finanzas, EstadoOrden.Asignada,
                TipoEjecucion.Externo, costoEstimado: null);

            Assert.True((await servicio.AutorizarAsync(NumControl, Datos("35301", 5000m), ArchivosDePrueba.Pdf())).Exito);

            Assert.Equal(EstadoOrden.EnProceso, Orden(contexto).Estado);
            Assert.Equal(AutorizacionOrden.Autorizada, Orden(contexto).Autorizacion);
            Assert.Equal(5000m, Orden(contexto).MontoAutorizado);
        }

        [Fact]
        public async Task ElMontoMaximoSeAcepta()
        {
            var (servicio, contexto, _) = Preparar(AutorizacionOrden.PorPresupuesto, Rol.Finanzas, EstadoOrden.Asignada,
                TipoEjecucion.Externo, costoEstimado: null);

            Assert.True((await servicio.AutorizarAsync(NumControl, Datos(monto: 99_999_999.99m), ArchivosDePrueba.Pdf())).Exito);
            Assert.Equal(99_999_999.99m, Orden(contexto).MontoAutorizado);
        }

        [Fact]
        public async Task UnMontoDistintoAlEstimadoExigeMotivo()
        {
            var (servicio, contexto, almacen) = Preparar(AutorizacionOrden.PorPresupuesto, Rol.Finanzas);

            var resultado = await servicio.AutorizarAsync(NumControl, Datos(monto: 2000m), ArchivosDePrueba.Pdf());

            Assert.Equal(TipoError.Invalido, resultado.Error);
            Assert.Equal(AutorizacionOrden.PorPresupuesto, Orden(contexto).Autorizacion);
            Assert.Empty(almacen.Archivos);
            Assert.Empty(contexto.CotizacionesOrden);
        }

        [Fact]
        public async Task UnMontoDistintoConMotivoSeAutorizaYElMotivoQuedaEnLaDecisionYLaBitacora()
        {
            var (servicio, contexto, _) = Preparar(AutorizacionOrden.PorPresupuesto, Rol.Finanzas);

            var resultado = await servicio.AutorizarAsync(NumControl, Datos(monto: 2000m, motivo: "  Cotización real  "), ArchivosDePrueba.Pdf());

            Assert.True(resultado.Exito);
            Assert.Equal(2000m, Orden(contexto).MontoAutorizado);
            Assert.Equal("Cotización real", Assert.Single(Decisiones(contexto)).Motivo);
            Assert.Equal("Partida 35101; monto 2000.00; Cotización real", Assert.Single(contexto.Bitacora).Detalle);
        }

        [Fact]
        public async Task ElMotivoDelCambioDeMontoNoPasaDe500Caracteres()
        {
            var (servicio, _, almacen) = Preparar(AutorizacionOrden.PorPresupuesto, Rol.Finanzas);

            var resultado = await servicio.AutorizarAsync(NumControl, Datos(monto: 2000m, motivo: new string('a', 501)), ArchivosDePrueba.Pdf());

            Assert.Equal(TipoError.Invalido, resultado.Error);
            Assert.Empty(almacen.Archivos);
        }

        [Fact]
        public async Task UnMotivoSinCambioDeMontoSeIgnora()
        {
            var (servicio, contexto, _) = Preparar(AutorizacionOrden.PorPresupuesto, Rol.Finanzas);

            Assert.True((await servicio.AutorizarAsync(NumControl, Datos(motivo: "no hacía falta"), ArchivosDePrueba.Pdf())).Exito);

            Assert.Null(Assert.Single(Decisiones(contexto)).Motivo);
        }

        [Theory]
        [InlineData("0")]
        [InlineData("-1")]
        [InlineData("1500.505")]
        [InlineData("100000000")]
        [InlineData("99999999.995")]
        public async Task UnMontoInvalidoSeRechazaYNoDejaArchivo(string monto)
        {
            var (servicio, contexto, almacen) = Preparar(AutorizacionOrden.PorPresupuesto, Rol.Finanzas);

            var resultado = await servicio.AutorizarAsync(NumControl,
                Datos(monto: decimal.Parse(monto, CultureInfo.InvariantCulture), motivo: "x"), ArchivosDePrueba.Pdf());

            Assert.Equal(TipoError.Invalido, resultado.Error);
            Assert.Empty(almacen.Archivos);
            Assert.Equal(AutorizacionOrden.PorPresupuesto, Orden(contexto).Autorizacion);
        }

        [Fact]
        public async Task SinMontoSeRechaza()
        {
            var (servicio, _, almacen) = Preparar(AutorizacionOrden.PorPresupuesto, Rol.Finanzas);

            Assert.Equal(TipoError.Invalido, (await servicio.AutorizarAsync(NumControl, Datos(monto: null), ArchivosDePrueba.Pdf())).Error);
            Assert.Empty(almacen.Archivos);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        [InlineData("3510")]
        [InlineData("3510A")]
        [InlineData("351011")]
        [InlineData("35 101")]
        [InlineData("３５１０１")]
        public async Task UnaPartidaQueNoSeaDe5DigitosSeRechaza(string? partida)
        {
            var (servicio, contexto, almacen) = Preparar(AutorizacionOrden.PorPresupuesto, Rol.Finanzas);

            var resultado = await servicio.AutorizarAsync(NumControl, Datos(partida), ArchivosDePrueba.Pdf());

            Assert.Equal(TipoError.Invalido, resultado.Error);
            Assert.Empty(almacen.Archivos);
            Assert.Null(Orden(contexto).Partida);
        }

        [Fact]
        public async Task LaPartidaSeRecortaAntesDeValidarla()
        {
            var (servicio, contexto, _) = Preparar(AutorizacionOrden.PorPresupuesto, Rol.Finanzas);

            Assert.True((await servicio.AutorizarAsync(NumControl, Datos(" 35101 "), ArchivosDePrueba.Pdf())).Exito);
            Assert.Equal("35101", Orden(contexto).Partida);
        }

        [Fact]
        public async Task UnaCotizacionVaciaSeRechaza()
        {
            var (servicio, _, almacen) = Preparar(AutorizacionOrden.PorPresupuesto, Rol.Finanzas);

            Assert.Equal(TipoError.Invalido, (await servicio.AutorizarAsync(NumControl, Datos(), [])).Error);
            Assert.Empty(almacen.Archivos);
        }

        [Fact]
        public async Task UnaCotizacionDeMasDe5MbSeRechaza()
        {
            var (servicio, _, almacen) = Preparar(AutorizacionOrden.PorPresupuesto, Rol.Finanzas);

            var resultado = await servicio.AutorizarAsync(NumControl, Datos(), new byte[CotizacionOrden.MaximoBytes + 1]);

            Assert.Equal(TipoError.Invalido, resultado.Error);
            Assert.Empty(almacen.Archivos);
        }

        [Fact]
        public async Task UnHtmlConExtensionPdfSeRechazaPorSuContenido()
        {
            var (servicio, contexto, almacen) = Preparar(AutorizacionOrden.PorPresupuesto, Rol.Finanzas);

            var resultado = await servicio.AutorizarAsync(NumControl, Datos(), ArchivosDePrueba.Html());

            Assert.Equal(TipoError.Invalido, resultado.Error);
            Assert.Empty(almacen.Archivos);
            Assert.Empty(contexto.CotizacionesOrden);
            Assert.Equal(AutorizacionOrden.PorPresupuesto, Orden(contexto).Autorizacion);
        }

        [Fact]
        public async Task LaCotizacionPuedeSerJpgOPng()
        {
            var (servicioJpg, contextoJpg, _) = Preparar(AutorizacionOrden.PorPresupuesto, Rol.Finanzas);
            var (servicioPng, contextoPng, _) = Preparar(AutorizacionOrden.PorPresupuesto, Rol.Finanzas);

            Assert.True((await servicioJpg.AutorizarAsync(NumControl, Datos(), ArchivosDePrueba.Jpg())).Exito);
            Assert.True((await servicioPng.AutorizarAsync(NumControl, Datos(), ArchivosDePrueba.Png())).Exito);

            Assert.Equal("image/jpeg", contextoJpg.CotizacionesOrden.AsNoTracking().Single().TipoContenido);
            Assert.Equal("image/png", contextoPng.CotizacionesOrden.AsNoTracking().Single().TipoContenido);
        }

        [Theory]
        [InlineData(Rol.JefeEjecutor)]
        [InlineData(Rol.SubdirAdmin)]
        [InlineData(Rol.Tecnico)]
        [InlineData(Rol.Solicitante)]
        public async Task AutorizarEsDeFinanzasYNadaMas(string rol)
        {
            var (servicio, contexto, almacen) = Preparar(AutorizacionOrden.PorPresupuesto, rol);

            Assert.Equal(TipoError.Prohibido, (await servicio.AutorizarAsync(NumControl, Datos(), ArchivosDePrueba.Pdf())).Error);
            Assert.Empty(almacen.Archivos);
            Assert.Equal(AutorizacionOrden.PorPresupuesto, Orden(contexto).Autorizacion);
        }

        [Fact]
        public async Task SuperAdminTambienPuedeAutorizar()
        {
            var (servicio, contexto, _) = Preparar(AutorizacionOrden.PorPresupuesto, Rol.SuperAdmin);

            Assert.True((await servicio.AutorizarAsync(NumControl, Datos(), ArchivosDePrueba.Pdf())).Exito);
            Assert.Equal(AdminId, Assert.Single(Decisiones(contexto)).UsuarioId);
        }

        [Fact]
        public async Task FinanzasNoVeUnaOrdenQueTodaviaNoLlegaASuPaso()
        {
            var (servicio, _, almacen) = Preparar(AutorizacionOrden.PorVoBo, Rol.Finanzas);

            Assert.Equal(TipoError.NoEncontrado, (await servicio.AutorizarAsync(NumControl, Datos(), ArchivosDePrueba.Pdf())).Error);
            Assert.Empty(almacen.Archivos);
        }

        [Theory]
        [InlineData(AutorizacionOrden.PorValidar)]
        [InlineData(AutorizacionOrden.PorVoBo)]
        [InlineData(AutorizacionOrden.Rechazada)]
        [InlineData(AutorizacionOrden.Autorizada)]
        public async Task AutorizarFueraDeSuPasoEsConflictoYNoSubeArchivo(AutorizacionOrden actual)
        {
            var (servicio, contexto, almacen) = Preparar(actual, Rol.SuperAdmin);

            Assert.Equal(TipoError.Conflicto, (await servicio.AutorizarAsync(NumControl, Datos(), ArchivosDePrueba.Pdf())).Error);
            Assert.Empty(almacen.Archivos);
            Assert.Equal(actual, Orden(contexto).Autorizacion);
        }

        [Fact]
        public async Task UnaOrdenCanceladaNoSePuedeAutorizar()
        {
            var (servicio, contexto, _) = Preparar(AutorizacionOrden.PorPresupuesto, Rol.Finanzas, EstadoOrden.Cancelada);

            Assert.Equal(TipoError.Conflicto, (await servicio.AutorizarAsync(NumControl, Datos(), ArchivosDePrueba.Pdf())).Error);
            Assert.Equal(EstadoOrden.Cancelada, Orden(contexto).Estado);
        }

        [Fact]
        public async Task SiFallaLaBaseSeDescartaElArchivoYLaOrdenNoCambia()
        {
            var (servicio, contexto, almacen) = Preparar(AutorizacionOrden.PorPresupuesto, Rol.Finanzas);
            contexto.Falla = new DbUpdateException("tiempo agotado");

            var resultado = await servicio.AutorizarAsync(NumControl, Datos(), ArchivosDePrueba.Pdf());

            Assert.Equal(TipoError.Conflicto, resultado.Error);
            Assert.Empty(almacen.Archivos);
            contexto.Falla = null;
            contexto.ChangeTracker.Clear();
            Assert.Equal(AutorizacionOrden.PorPresupuesto, Orden(contexto).Autorizacion);
            Assert.Empty(contexto.CotizacionesOrden);
        }

        [Fact]
        public async Task SiOtraPersonaMovioLaOrdenEsConflictoYSeDescartaElArchivo()
        {
            var (servicio, contexto, almacen) = Preparar(AutorizacionOrden.PorPresupuesto, Rol.Finanzas);
            contexto.Falla = new DbUpdateConcurrencyException("la orden cambió");

            var resultado = await servicio.AutorizarAsync(NumControl, Datos(), ArchivosDePrueba.Pdf());

            Assert.Equal(TipoError.Conflicto, resultado.Error);
            Assert.Contains("cambió", resultado.Mensaje);
            Assert.Empty(almacen.Archivos);
        }

        [Fact]
        public async Task SiYaHayCotizacionDeEsaOrdenEsConflictoYSeDescartaElArchivo()
        {
            var (servicio, contexto, almacen) = Preparar(AutorizacionOrden.PorPresupuesto, Rol.Finanzas);
            contexto.Falla = new LlaveDuplicadaException("duplicado", new Exception());

            var resultado = await servicio.AutorizarAsync(NumControl, Datos(), ArchivosDePrueba.Pdf());

            Assert.Equal(TipoError.Conflicto, resultado.Error);
            Assert.Contains("cotización", resultado.Mensaje);
            Assert.Empty(almacen.Archivos);
        }

        [Fact]
        public async Task UnErrorInesperadoSePropagaPeroNoDejaArchivoHuerfano()
        {
            var (servicio, contexto, almacen) = Preparar(AutorizacionOrden.PorPresupuesto, Rol.Finanzas);
            contexto.Falla = new InvalidOperationException("inesperado");

            await Assert.ThrowsAsync<InvalidOperationException>(() => servicio.AutorizarAsync(NumControl, Datos(), ArchivosDePrueba.Pdf()));

            Assert.Empty(almacen.Archivos);
        }

        // ---------- PuedeAutorizar ----------

        [Fact]
        public async Task PuedeAutorizarEsOkParaFinanzasEnSuPaso()
        {
            var (servicio, _, _) = Preparar(AutorizacionOrden.PorPresupuesto, Rol.Finanzas);

            Assert.True((await servicio.PuedeAutorizarAsync(NumControl)).Exito);
        }

        [Fact]
        public async Task PuedeAutorizarRechazaUnRolAjenoSinConsultarLaOrden()
        {
            var (servicio, _, _) = Preparar(AutorizacionOrden.PorPresupuesto, Rol.JefeEjecutor);

            Assert.Equal(TipoError.Prohibido, (await servicio.PuedeAutorizarAsync(NumControl)).Error);
            // Aunque la orden no exista, un rol sin permiso no se entera: sigue siendo Prohibido
            Assert.Equal(TipoError.Prohibido, (await servicio.PuedeAutorizarAsync(99)).Error);
        }

        [Fact]
        public async Task PuedeAutorizarFueraDeSuPasoEsConflicto()
        {
            var (servicio, _, _) = Preparar(AutorizacionOrden.PorVoBo, Rol.SuperAdmin);

            Assert.Equal(TipoError.Conflicto, (await servicio.PuedeAutorizarAsync(NumControl)).Error);
        }

        [Fact]
        public async Task PuedeAutorizarUnaOrdenQueNoExisteEsNoEncontrado()
        {
            var (servicio, _, _) = Preparar(AutorizacionOrden.PorPresupuesto, Rol.Finanzas);

            Assert.Equal(TipoError.NoEncontrado, (await servicio.PuedeAutorizarAsync(99)).Error);
        }

        // ---------- Consultas ----------

        private static async Task<(AutorizacionService Servicio, ContextoQueFalla Contexto, AlmacenDePrueba Almacen, string Archivo)> PrepararAutorizada(string rol)
        {
            var (servicio, contexto, almacen) = Preparar(AutorizacionOrden.Autorizada, rol, EstadoOrden.EnProceso);
            var archivo = new string('b', 32) + ".pdf";
            almacen.Archivos[archivo] = ArchivosDePrueba.Pdf();

            var orden = await contexto.OrdenesDeTrabajo.SingleAsync();
            OrdenDePrueba.Fijar(orden, nameof(OrdenDeTrabajo.Partida), "35101");
            OrdenDePrueba.Fijar(orden, nameof(OrdenDeTrabajo.MontoAutorizado), 2000m);
            contexto.DecisionesAutorizacion.AddRange(
                DecisionAutorizacion.Crear(NumControl, AutorizacionOrden.PorValidar, ResolucionAutorizacion.Aprobada, JefeId, Ahora),
                DecisionAutorizacion.Crear(NumControl, AutorizacionOrden.PorVoBo, ResolucionAutorizacion.Aprobada, SubdirId, Ahora),
                DecisionAutorizacion.Crear(NumControl, AutorizacionOrden.PorPresupuesto, ResolucionAutorizacion.Aprobada, FinanzasId, Ahora,
                    "Cotización real", "35101", 2000m));
            contexto.CotizacionesOrden.Add(CotizacionOrden.Crear(NumControl, FinanzasId, archivo, "application/pdf",
                ArchivosDePrueba.Pdf().Length, new string('c', 64), Ahora));
            await contexto.SaveChangesAsync();
            return (servicio, contexto, almacen, archivo);
        }

        [Fact]
        public async Task ObtenerDevuelveElEstadoElCostoEstimadoLaCotizacionYElHistorialEnOrden()
        {
            var (servicio, _, _, _) = await PrepararAutorizada(Rol.JefeEjecutor);

            var resultado = await servicio.ObtenerAsync(NumControl);

            Assert.True(resultado.Exito);
            var dto = resultado.Valor!;
            Assert.Equal(NumControl, dto.NumControl);
            Assert.Equal("Autorizada", dto.Autorizacion);
            Assert.Equal("35101", dto.Partida);
            Assert.Equal(2000m, dto.MontoAutorizado);
            Assert.Equal(1500.50m, dto.CostoEstimado);
            Assert.Equal("application/pdf", dto.Cotizacion!.TipoContenido);
            Assert.Equal(["PorValidar", "PorVoBo", "PorPresupuesto"], dto.Decisiones.Select(d => d.Paso).ToArray());
            Assert.Equal(["Jefe Prueba", "Subdir Prueba", "Finanzas Prueba"], dto.Decisiones.Select(d => d.Usuario).ToArray());
            Assert.Equal("Cotización real", dto.Decisiones[2].Motivo);
            Assert.Equal(2000m, dto.Decisiones[2].MontoAutorizado);
        }

        [Fact]
        public async Task ObtenerUnaOrdenSinCotizacionNiDecisionesDevuelveListasVacias()
        {
            var (servicio, _, _) = Preparar(AutorizacionOrden.PorValidar);

            var dto = (await servicio.ObtenerAsync(NumControl)).Valor!;

            Assert.Equal("PorValidar", dto.Autorizacion);
            Assert.Null(dto.Cotizacion);
            Assert.Empty(dto.Decisiones);
            Assert.Null(dto.Partida);
        }

        [Fact]
        public async Task ObtenerDeUnaExternaNoTieneCostoEstimado()
        {
            var (servicio, _, _) = Preparar(AutorizacionOrden.PorVoBo, estado: EstadoOrden.Asignada,
                ejecucion: TipoEjecucion.Externo, costoEstimado: null);

            Assert.Null((await servicio.ObtenerAsync(NumControl)).Valor!.CostoEstimado);
        }

        [Fact]
        public async Task ObtenerUnaOrdenQueElUsuarioNoVeEsNoEncontrado()
        {
            var (servicio, _, _) = Preparar(AutorizacionOrden.PorValidar, Rol.SubdirAdmin);

            Assert.Equal(TipoError.NoEncontrado, (await servicio.ObtenerAsync(NumControl)).Error);
        }

        [Fact]
        public async Task ObtenerNoLaMuestraAUnSolicitante()
        {
            var (servicio, _, _) = Preparar(AutorizacionOrden.PorValidar, Rol.Solicitante);

            Assert.Equal(TipoError.NoEncontrado, (await servicio.ObtenerAsync(NumControl)).Error);
        }

        [Fact]
        public async Task ElSubdirectorYFinanzasVenLaOrdenQueYaDecidieronAunqueSigaAdelante()
        {
            var (subdir, _, _, _) = await PrepararAutorizada(Rol.SubdirAdmin);
            var (finanzas, _, _, _) = await PrepararAutorizada(Rol.Finanzas);

            Assert.True((await subdir.ObtenerAsync(NumControl)).Exito);
            Assert.True((await finanzas.ObtenerAsync(NumControl)).Exito);
        }

        [Fact]
        public async Task AbrirCotizacionDevuelveElArchivoConSuTipo()
        {
            var (servicio, _, _, _) = await PrepararAutorizada(Rol.Finanzas);

            var resultado = await servicio.AbrirCotizacionAsync(NumControl);

            Assert.True(resultado.Exito);
            Assert.Equal("application/pdf", resultado.Valor!.TipoContenido);
            using var memoria = new MemoryStream();
            await resultado.Valor.Contenido.CopyToAsync(memoria);
            Assert.Equal(ArchivosDePrueba.Pdf(), memoria.ToArray());
        }

        [Fact]
        public async Task AbrirCotizacionDeUnaOrdenSinCotizacionEsNoEncontrado()
        {
            var (servicio, _, _) = Preparar(AutorizacionOrden.PorValidar);

            Assert.Equal(TipoError.NoEncontrado, (await servicio.AbrirCotizacionAsync(NumControl)).Error);
        }

        [Fact]
        public async Task AbrirCotizacionSiFaltaElArchivoEnElAlmacenEsNoEncontrado()
        {
            var (servicio, _, almacen, archivo) = await PrepararAutorizada(Rol.JefeEjecutor);
            almacen.Archivos.Remove(archivo);

            var resultado = await servicio.AbrirCotizacionAsync(NumControl);

            Assert.Equal(TipoError.NoEncontrado, resultado.Error);
        }

        [Fact]
        public async Task AbrirCotizacionDeUnaOrdenQueNoVeEsNoEncontrado()
        {
            var (servicio, _, _) = Preparar(AutorizacionOrden.PorValidar, Rol.SubdirAdmin);

            Assert.Equal(TipoError.NoEncontrado, (await servicio.AbrirCotizacionAsync(NumControl)).Error);
        }

        // ---------- La cuenta se revisa en la base, no solo en el token ----------

        [Theory]
        [InlineData(AutorizacionOrden.PorValidar, Rol.JefeEjecutor)]
        [InlineData(AutorizacionOrden.PorVoBo, Rol.SubdirAdmin)]
        [InlineData(AutorizacionOrden.PorPresupuesto, Rol.Finanzas)]
        public async Task UnaCuentaDadaDeBajaNoPuedeDarSuPasoConUnTokenVigente(AutorizacionOrden paso, string rol)
        {
            var (servicio, contexto, _) = Preparar(paso, rol, cuentaActiva: false);

            var resultado = paso switch
            {
                AutorizacionOrden.PorValidar => await servicio.ValidarAsync(NumControl),
                AutorizacionOrden.PorVoBo => await servicio.DarVistoBuenoAsync(NumControl),
                _ => await servicio.AutorizarAsync(NumControl, Datos(), ArchivosDePrueba.Pdf())
            };

            Assert.Equal(TipoError.NoAutorizado, resultado.Error);
            Assert.Equal(paso, Orden(contexto).Autorizacion);
            Assert.Empty(Decisiones(contexto));
            Assert.Empty(contexto.Bitacora);
        }

        [Theory]
        [InlineData(AutorizacionOrden.PorValidar, Rol.JefeEjecutor)]
        [InlineData(AutorizacionOrden.PorVoBo, Rol.SubdirAdmin)]
        [InlineData(AutorizacionOrden.PorPresupuesto, Rol.Finanzas)]
        public async Task SiLeCambiaronElRolEnLaBaseSuTokenViejoNoSirve(AutorizacionOrden paso, string rol)
        {
            var (servicio, contexto, _) = Preparar(paso, rol, rolEnLaBase: Rol.Solicitante);

            var resultado = paso switch
            {
                AutorizacionOrden.PorValidar => await servicio.ValidarAsync(NumControl),
                AutorizacionOrden.PorVoBo => await servicio.DarVistoBuenoAsync(NumControl),
                _ => await servicio.AutorizarAsync(NumControl, Datos(), ArchivosDePrueba.Pdf())
            };

            Assert.Equal(TipoError.NoAutorizado, resultado.Error);
            Assert.Equal(paso, Orden(contexto).Autorizacion);
            Assert.Empty(Decisiones(contexto));
        }

        [Fact]
        public async Task RechazarReabrirYCancelarTambienRevisanLaCuentaEnLaBase()
        {
            var (rechazo, contextoRechazo, _) = Preparar(AutorizacionOrden.PorValidar, Rol.JefeEjecutor, cuentaActiva: false);
            Assert.Equal(TipoError.NoAutorizado, (await rechazo.RechazarAsync(NumControl, "No")).Error);
            Assert.Equal(AutorizacionOrden.PorValidar, Orden(contextoRechazo).Autorizacion);

            var (reabre, contextoReabre, _) = Preparar(AutorizacionOrden.Rechazada, Rol.JefeEjecutor, cuentaActiva: false);
            Assert.Equal(TipoError.NoAutorizado, (await reabre.ReabrirAsync(NumControl, "Nota")).Error);
            Assert.Equal(AutorizacionOrden.Rechazada, Orden(contextoReabre).Autorizacion);

            var (cancela, contextoCancela, _) = Preparar(AutorizacionOrden.Rechazada, Rol.JefeEjecutor, cuentaActiva: false);
            Assert.Equal(TipoError.NoAutorizado, (await cancela.CancelarAsync(NumControl, "Ya no")).Error);
            Assert.NotEqual(EstadoOrden.Cancelada, Orden(contextoCancela).Estado);
        }

        [Fact]
        public async Task PuedeAutorizarTambienRechazaUnaCuentaDadaDeBaja()
        {
            var (servicio, _, _) = Preparar(AutorizacionOrden.PorPresupuesto, Rol.Finanzas, cuentaActiva: false);

            Assert.Equal(TipoError.NoAutorizado, (await servicio.PuedeAutorizarAsync(NumControl)).Error);
        }
    }
}
