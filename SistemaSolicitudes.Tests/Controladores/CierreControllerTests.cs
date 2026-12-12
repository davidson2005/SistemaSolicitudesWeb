using Microsoft.AspNetCore.Mvc;
using SistemaSolicitudesApplication.Common;
using SistemaSolicitudesApplication.Ordenes;
using SolicitudesApiWeb.Controllers;

namespace SistemaSolicitudes.Tests.Controladores
{
    public class CierreControllerTests
    {
        [Fact]
        public async Task CerrarReenviaLaContrasenaDelCuerpoYResponde204()
        {
            var servicio = new CierreServiceDePrueba();
            var controlador = new CierreController(servicio);

            var respuesta = await controlador.Cerrar(12, new CerrarOrdenDto { Contrasena = "Secreta1" });

            Assert.IsType<NoContentResult>(respuesta);
            Assert.Equal((12, "Secreta1"), servicio.Cerrada);
        }

        [Fact]
        public async Task RechazarReenviaElMotivoDelCuerpo()
        {
            var servicio = new CierreServiceDePrueba();
            var controlador = new CierreController(servicio);

            Assert.IsType<NoContentResult>(await controlador.Rechazar(12, new MotivoDto { Motivo = "Sigue goteando" }));

            Assert.Equal((12, "Sigue goteando"), servicio.Rechazada);
        }

        [Fact]
        public async Task UnCuerpoVacioLlegaAlServicioComoNuloEnVezDeRomperse()
        {
            var servicio = new CierreServiceDePrueba();
            var controlador = new CierreController(servicio);

            await controlador.Cerrar(1, null!);
            await controlador.Rechazar(1, null!);

            Assert.Null(servicio.Cerrada!.Value.Contrasena);
            Assert.Null(servicio.Rechazada!.Value.Motivo);
        }

        [Theory]
        [InlineData(TipoError.Invalido, typeof(BadRequestObjectResult))]
        [InlineData(TipoError.Conflicto, typeof(ConflictObjectResult))]
        [InlineData(TipoError.NoEncontrado, typeof(NotFoundObjectResult))]
        [InlineData(TipoError.NoAutorizado, typeof(UnauthorizedObjectResult))]
        public async Task LosErroresDelServicioLleganConSuCodigoHttp(TipoError error, Type esperado)
        {
            var servicio = new CierreServiceDePrueba
            {
                Resultado = error switch
                {
                    TipoError.Invalido => ResultadoServicio.Invalido("x"),
                    TipoError.Conflicto => ResultadoServicio.Conflicto("x"),
                    TipoError.NoEncontrado => ResultadoServicio.NoEncontrado("x"),
                    _ => ResultadoServicio.NoAutorizado("x")
                }
            };

            Assert.IsType(esperado, await new CierreController(servicio).Cerrar(1, new CerrarOrdenDto { Contrasena = "a" }));
        }

        [Fact]
        public async Task ElBloqueoPorIntentosLlegaComo429()
        {
            var servicio = new CierreServiceDePrueba { Resultado = ResultadoServicio.DemasiadosIntentos("Espera.") };

            var respuesta = Assert.IsType<ObjectResult>(await new CierreController(servicio).Cerrar(1, new CerrarOrdenDto { Contrasena = "a" }));

            Assert.Equal(429, respuesta.StatusCode);
        }
    }
}
