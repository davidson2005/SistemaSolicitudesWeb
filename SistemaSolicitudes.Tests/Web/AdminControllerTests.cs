using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using SistemaSolicitudesWeb.Controllers.Admin;
using SistemaSolicitudesWeb.ViewModels.SolicitudViewModels;

namespace SistemaSolicitudes.Tests.Web
{
    // El modal "Nueva solicitud" del administrador arma su propio cuerpo hacia la API: lo que no pase aquí se pierde en silencio
    public class AdminControllerTests
    {
        private static (AdminController Controlador, ApiServiceDePrueba Api) Crear()
        {
            var api = new ApiServiceDePrueba();
            var controlador = new AdminController(api, new LoginServiceDePrueba())
            {
                ControllerContext = new ControllerContext { HttpContext = ContextosWeb.Con(new Claim(ClaimTypes.Name, "Admin")) }
            };
            return (controlador, api);
        }

        [Fact]
        public async Task CrearSolicitudReenviaElLugarId()
        {
            var (controlador, api) = Crear();

            await controlador.CrearSolicitud(new NuevaSolicitudPeticion
            {
                EdificioId = 1, LugarId = 7, LugarFalla = "", Descripcion = "Falla", Ejecucion = "Interno"
            });

            var (metodo, ruta, cuerpo) = Assert.Single(api.Llamadas);
            Assert.Equal(("POST", "api/Solicitudes"), (metodo, ruta));
            var json = JsonSerializer.SerializeToElement(cuerpo);
            Assert.Equal(7, json.GetProperty("lugarId").GetInt32());
            Assert.Equal(1, json.GetProperty("edificioId").GetInt32());
        }

        [Fact]
        public async Task ConOtroElLugarIdVaNuloYElTextoSePasa()
        {
            var (controlador, api) = Crear();

            await controlador.CrearSolicitud(new NuevaSolicitudPeticion
            {
                EdificioId = 1, LugarId = null, LugarFalla = "Pasillo", Descripcion = "Falla", Ejecucion = "Interno"
            });

            var json = JsonSerializer.SerializeToElement(Assert.Single(api.Llamadas).Cuerpo);
            Assert.Equal(JsonValueKind.Null, json.GetProperty("lugarId").ValueKind);
            Assert.Equal("Pasillo", json.GetProperty("lugarFalla").GetString());
        }

        [Fact]
        public async Task ObtenerLugaresPideLosDelEdificio()
        {
            var (controlador, api) = Crear();

            await controlador.ObtenerLugares(3);

            Assert.Equal(("GET", "api/Catalogos/Edificios/3/Lugares"), (Assert.Single(api.Llamadas).Metodo, api.Llamadas[0].Ruta));
        }
    }
}
