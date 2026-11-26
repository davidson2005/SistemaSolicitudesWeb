using Microsoft.AspNetCore.Mvc;
using SistemaSolicitudesApplication.Common;
using SistemaSolicitudesApplication.Ordenes;
using SolicitudesApiWeb.Controllers;

namespace SistemaSolicitudes.Tests.Controladores
{
    public class ConformidadControllerTests
    {
        [Fact]
        public async Task FirmarReenviaLaContrasenaDelCuerpoYResponde204()
        {
            var servicio = new ConformidadServiceDePrueba();
            var controlador = new ConformidadController(servicio);

            var respuesta = await controlador.Firmar(12, new FirmarConformidadDto { Contrasena = "Secreta1" });

            Assert.IsType<NoContentResult>(respuesta);
            Assert.Equal((12, "Secreta1"), servicio.Firmada);
        }

        [Fact]
        public async Task RechazarReenviaElMotivoDelCuerpo()
        {
            var servicio = new ConformidadServiceDePrueba();
            var controlador = new ConformidadController(servicio);

            Assert.IsType<NoContentResult>(await controlador.Rechazar(12, new MotivoDto { Motivo = "Sigue goteando" }));

            Assert.Equal((12, "Sigue goteando"), servicio.Rechazada);
        }

        [Fact]
        public async Task UnCuerpoVacioLlegaAlServicioComoNuloEnVezDeRomperse()
        {
            var servicio = new ConformidadServiceDePrueba();
            var controlador = new ConformidadController(servicio);

            await controlador.Firmar(1, null!);
            await controlador.Rechazar(1, null!);

            Assert.Null(servicio.Firmada!.Value.Contrasena);
            Assert.Null(servicio.Rechazada!.Value.Motivo);
        }

        [Theory]
        [InlineData(TipoError.Invalido, typeof(BadRequestObjectResult))]
        [InlineData(TipoError.Conflicto, typeof(ConflictObjectResult))]
        [InlineData(TipoError.NoEncontrado, typeof(NotFoundObjectResult))]
        [InlineData(TipoError.NoAutorizado, typeof(UnauthorizedObjectResult))]
        public async Task LosErroresDelServicioLleganConSuCodigoHttp(TipoError error, Type esperado)
        {
            var servicio = new ConformidadServiceDePrueba
            {
                Resultado = error switch
                {
                    TipoError.Invalido => ResultadoServicio.Invalido("x"),
                    TipoError.Conflicto => ResultadoServicio.Conflicto("x"),
                    TipoError.NoEncontrado => ResultadoServicio.NoEncontrado("x"),
                    _ => ResultadoServicio.NoAutorizado("x")
                }
            };

            Assert.IsType(esperado, await new ConformidadController(servicio).Firmar(1, new FirmarConformidadDto { Contrasena = "a" }));
        }

        [Fact]
        public async Task ElBloqueoPorIntentosLlegaComo429()
        {
            var servicio = new ConformidadServiceDePrueba { Resultado = ResultadoServicio.DemasiadosIntentos("Espera.") };

            var respuesta = Assert.IsType<ObjectResult>(await new ConformidadController(servicio).Firmar(1, new FirmarConformidadDto { Contrasena = "a" }));

            Assert.Equal(429, respuesta.StatusCode);
        }
    }
}
