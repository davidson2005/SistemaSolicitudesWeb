using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using SistemaSolicitudesApplication.Areas;
using SistemaSolicitudesApplication.Auditoria;
using SistemaSolicitudesApplication.Auth;
using SistemaSolicitudesApplication.Busqueda;
using SistemaSolicitudesApplication.Catalogos;
using SistemaSolicitudesApplication.Common;
using SistemaSolicitudesApplication.Dashboard;
using SistemaSolicitudesApplication.Solicitudes;
using SolicitudesApiWeb.Controllers;
using SolicitudesApiWeb.Models;
using System.Reflection;
using System.Security.Claims;

namespace SistemaSolicitudes.Tests.Controladores
{
    public class SolicitudesControllerTests
    {
        private static SolicitudesController Crear(SolicitudServiceDePrueba servicio, params Claim[] claims) =>
            new(servicio)
            {
                ControllerContext = new ControllerContext
                {
                    HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity(claims, "prueba")) }
                }
            };

        [Fact]
        public async Task CrearUsaElCorreoDelTokenNoElDelFormulario()
        {
            var servicio = new SolicitudServiceDePrueba();
            var controlador = Crear(servicio, new Claim(ClaimTypes.Email, "ana@t.mx"));
            var datos = new CrearSolicitudDto { Descripcion = "Aire", Ejecucion = "Interno" };

            var respuesta = await controlador.Crear(datos);

            var ok = Assert.IsType<OkObjectResult>(respuesta);
            Assert.Equal("SOL-26-001", Assert.IsType<SolicitudCreadaDto>(ok.Value).Folio);
            Assert.Equal("ana@t.mx", servicio.Correo);
            Assert.Same(datos, servicio.Creada);
        }

        [Fact]
        public async Task UnTokenSinCorreoEsNoAutorizadoYNoLlegaAlServicio()
        {
            var servicio = new SolicitudServiceDePrueba();
            var controlador = Crear(servicio, new Claim(ClaimTypes.NameIdentifier, "6"));

            var respuesta = await controlador.Crear(new CrearSolicitudDto());

            Assert.IsType<UnauthorizedObjectResult>(respuesta);
            Assert.Null(servicio.Creada);
        }

        [Fact]
        public async Task ListarDetalleYResumenDevuelvenLoDelServicio()
        {
            var servicio = new SolicitudServiceDePrueba();
            var controlador = Crear(servicio);
            var filtro = new FiltroSolicitudes { Estado = "Pendiente" };

            Assert.Equal(3, Assert.IsType<PaginaDto<SolicitudRecienteDto>>(Assert.IsType<OkObjectResult>(await controlador.Listar(filtro)).Value).Total);
            Assert.Same(filtro, servicio.Filtro);
            Assert.IsType<NotFoundObjectResult>(await controlador.Detalle("SOL-26-009"));
            Assert.Equal("SOL-26-009", servicio.Folio);
            var resumen = await controlador.Resumen();
            Assert.Equal(4, Assert.IsType<SolicitudesResumenDto>(Assert.IsType<OkObjectResult>(resumen.Result).Value).PorAtender);
        }

        [Fact]
        public async Task AprobarCancelarAceptarYRechazarReenvianElFolioYElMotivo()
        {
            var servicio = new SolicitudServiceDePrueba();
            var controlador = Crear(servicio);

            Assert.IsType<NoContentResult>(await controlador.Aprobar("SOL-26-001"));
            Assert.Equal("Aprobar", servicio.Accion);
            Assert.IsType<NoContentResult>(await controlador.Cancelar("SOL-26-002"));
            Assert.Equal(("Cancelar", "SOL-26-002"), (servicio.Accion, servicio.Folio));
            Assert.IsType<NoContentResult>(await controlador.Aceptar("SOL-26-003"));
            Assert.Equal(("Aceptar", "SOL-26-003"), (servicio.Accion, servicio.Folio));
            Assert.IsType<NoContentResult>(await controlador.Rechazar("SOL-26-004", new RechazarSolicitudDto { Motivo = "Fuera de alcance" }));
            Assert.Equal(("Rechazar", "SOL-26-004", "Fuera de alcance"), (servicio.Accion, servicio.Folio, servicio.Motivo));
        }
    }

    public class DashboardControllerTests
    {
        [Fact]
        public async Task ResumenDevuelveElResumenDelServicio()
        {
            var controlador = new DashboardController(new DashboardServiceDePrueba(), new SolicitudServiceDePrueba());

            var resultado = await controlador.Resumen();

            Assert.Equal(7, Assert.IsType<DashboardResumenDto>(Assert.IsType<OkObjectResult>(resultado.Result).Value).SolicitudesPendientes);
        }

        [Fact]
        public async Task LasSolicitudesRecientesSonUnaPaginaDeCincoSinFiltros()
        {
            var solicitudes = new SolicitudServiceDePrueba();
            var controlador = new DashboardController(new DashboardServiceDePrueba(), solicitudes);

            Assert.IsType<OkObjectResult>(await controlador.SolicitudesRecientes());

            Assert.Equal((1, 5), (solicitudes.Filtro!.Pagina, solicitudes.Filtro.TamanoPagina));
            Assert.Null(solicitudes.Filtro.Estado);
            Assert.Null(solicitudes.Filtro.Folio);
            Assert.Null(solicitudes.Filtro.Orden);
        }

        [Fact]
        public async Task LasSolicitudesRecientesRespetanLaPaginaPedida()
        {
            var solicitudes = new SolicitudServiceDePrueba();
            var controlador = new DashboardController(new DashboardServiceDePrueba(), solicitudes);

            await controlador.SolicitudesRecientes(3, 20);

            Assert.Equal((3, 20), (solicitudes.Filtro!.Pagina, solicitudes.Filtro.TamanoPagina));
        }
    }

    public class AreasControllerTests
    {
        [Fact]
        public async Task ListarDevuelveLaListaPlana()
        {
            var resultado = await new AreasController(new AreaServiceDePrueba()).Listar();

            Assert.Equal("Dirección", Assert.IsType<List<AreaDto>>(Assert.IsType<OkObjectResult>(resultado.Result).Value).Single().Nombre);
        }

        [Fact]
        public async Task CrearYActualizarReenvianLosDatosYTraducenLosErrores()
        {
            var servicio = new AreaServiceDePrueba();
            var controlador = new AreasController(servicio);
            var datos = new GuardarAreaDto { Nombre = "Redes", AreaPadreId = 2 };

            Assert.IsType<OkObjectResult>(await controlador.Crear(datos));
            Assert.Equal("Crear", servicio.Ultima!.Value.Accion);
            Assert.Same(datos, servicio.Ultima.Value.Datos);

            Assert.IsType<ConflictObjectResult>(await controlador.Actualizar(5, datos));
            Assert.Equal(("Actualizar", 5), (servicio.Ultima!.Value.Accion, servicio.Ultima.Value.Id));
        }

        [Theory]
        [InlineData(10)]
        [InlineData(null)]
        public async Task AsignarJefePasaElIdOQuitaAlJefe(int? jefeId)
        {
            var servicio = new AreaServiceDePrueba();

            await new AreasController(servicio).AsignarJefe(3, new AsignarJefeDto { JefeId = jefeId });

            Assert.Equal(("Jefe", 3, jefeId), (servicio.Ultima!.Value.Accion, servicio.Ultima.Value.Id, servicio.Ultima.Value.JefeId));
        }
    }

    public class AuthenthiControllerTests
    {
        private static LoginRespuestaDto Respuesta() => new() { Exito = true, Token = "token" };

        [Fact]
        public async Task UnLoginCorrectoDevuelve200ConElToken()
        {
            var servicio = new AuthServiceDePrueba(ResultadoServicio<LoginRespuestaDto>.Ok(Respuesta()));
            var peticion = new LoginRequest { Correo = "a@t.mx", Contrasena = "x", Rol = "TECNICO" };

            var respuesta = await new AuthenthiController(servicio).Login(peticion);

            Assert.Equal("token", Assert.IsType<LoginRespuestaDto>(Assert.IsType<OkObjectResult>(respuesta).Value).Token);
            Assert.Same(peticion, servicio.Recibida);
        }

        [Fact]
        public async Task LasCredencialesIncorrectasSon401()
        {
            var servicio = new AuthServiceDePrueba(ResultadoServicio<LoginRespuestaDto>.NoAutorizado("Correo, contraseña o rol incorrectos."));

            Assert.IsType<UnauthorizedObjectResult>(await new AuthenthiController(servicio).Login(new LoginRequest()));
        }

        [Fact]
        public async Task ElBloqueoPorIntentosEs429()
        {
            var servicio = new AuthServiceDePrueba(ResultadoServicio<LoginRespuestaDto>.DemasiadosIntentos("Demasiados intentos."));

            var respuesta = await new AuthenthiController(servicio).Login(new LoginRequest());

            Assert.Equal(429, Assert.IsAssignableFrom<ObjectResult>(respuesta).StatusCode);
        }

        [Fact]
        public void ElLoginTieneSuLimiteDePeticionesPorMinuto()
        {
            var atributo = typeof(AuthenthiController).GetMethod(nameof(AuthenthiController.Login))!.GetCustomAttribute<EnableRateLimitingAttribute>();

            Assert.Equal("login", atributo!.PolicyName);
        }
    }

    public class BitacoraControllerTests
    {
        [Fact]
        public async Task PurgarPasaElMotivoYDevuelveElResultado()
        {
            var servicio = new BitacoraServiceDePrueba();

            var respuesta = await new BitacoraController(servicio).Purgar(new PurgarBitacoraDto { Motivo = "Retención de 2 años" });

            Assert.IsType<OkObjectResult>(respuesta);
            Assert.Equal("Retención de 2 años", servicio.Motivo);
        }

        [Fact]
        public async Task UnCuerpoVacioLlegaComoMotivoNuloYElServicioLoRechaza()
        {
            var servicio = new BitacoraServiceDePrueba
            {
                Resultado = ResultadoServicio<PurgaBitacoraDto>.Invalido("Escribe el motivo de la purga.")
            };

            var respuesta = await new BitacoraController(servicio).Purgar(null!);

            Assert.IsType<BadRequestObjectResult>(respuesta);
            Assert.Null(servicio.Motivo);
        }

        [Fact]
        public async Task UnAdministradorInactivoRecibe403()
        {
            var servicio = new BitacoraServiceDePrueba
            {
                Resultado = ResultadoServicio<PurgaBitacoraDto>.Prohibido("Solo un administrador activo puede purgar la bitácora.")
            };

            var respuesta = await new BitacoraController(servicio).Purgar(new PurgarBitacoraDto { Motivo = "x" });

            Assert.Equal(403, Assert.IsAssignableFrom<ObjectResult>(respuesta).StatusCode);
        }
    }

    public class BusquedaYCatalogosControllersTests
    {
        [Fact]
        public async Task BuscarPasaElTerminoYDevuelveLosResultados()
        {
            var servicio = new BusquedaServiceDePrueba();

            var resultado = await new BusquedaController(servicio).Buscar("SOL-0");

            Assert.Equal("SOL-0", servicio.Termino);
            Assert.Single(Assert.IsType<List<ResultadoBusquedaDto>>(Assert.IsType<OkObjectResult>(resultado.Result).Value));
        }

        [Fact]
        public async Task BuscarSinTerminoSeLoPasaNuloAlServicio()
        {
            var servicio = new BusquedaServiceDePrueba();

            await new BusquedaController(servicio).Buscar(null);

            Assert.Null(servicio.Termino);
        }

        private static string Nombre(ActionResult<List<OpcionDto>> resultado) =>
            Assert.IsType<List<OpcionDto>>(Assert.IsType<OkObjectResult>(resultado.Result).Value).Single().Nombre;

        [Fact]
        public async Task CadaCatalogoDevuelveSuPropiaLista()
        {
            var controlador = new CatalogosController(new CatalogoServiceDePrueba());

            Assert.Equal("areas", Nombre(await controlador.Areas()));
            Assert.Equal("edificios", Nombre(await controlador.Edificios()));
            Assert.Equal("lugares de 3", Nombre(await controlador.Lugares(3)));
            Assert.Equal("tipos", Nombre(await controlador.TiposServicio()));
            Assert.Equal("categorias", Nombre(await controlador.Categorias()));
            Assert.Equal("tecnicos", Nombre(await controlador.Tecnicos()));
        }
    }
}
