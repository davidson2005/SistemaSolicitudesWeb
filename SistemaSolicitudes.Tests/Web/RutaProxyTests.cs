using SistemaSolicitudesWeb.Services.Api;

namespace SistemaSolicitudes.Tests.Web
{
    // El proxy solo reenvía a los controladores de las pantallas, y nunca a rutas con trucos
    public class RutaProxyTests
    {
        [Theory]
        [InlineData("Solicitudes", "api/Solicitudes")]
        [InlineData("Ordenes/12/Dictamen", "api/Ordenes/12/Dictamen")]
        [InlineData("ordenes/12", "api/Ordenes/12")]
        [InlineData("CATALOGOSADMIN/Edificios/3", "api/CatalogosAdmin/Edificios/3")]
        [InlineData("Reportes/Ordenes", "api/Reportes/Ordenes")]
        [InlineData("Catalogos/Edificios/3/Lugares", "api/Catalogos/Edificios/3/Lugares")]
        [InlineData("Compras/3", "api/Compras/3")]
        public void AceptaLoPermitidoConLaCapitalizacionOficial(string ruta, string esperada)
        {
            Assert.True(RutaProxy.TryNormalizar(ruta, out var rutaApi));
            Assert.Equal(esperada, rutaApi);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("Authenthi/Login")]
        [InlineData("Cuenta/Contrasena")]
        [InlineData("Recuperacion/Solicitud")]
        [InlineData("Desconocido/1")]
        [InlineData("Ordenes/../Usuarios")]
        [InlineData("Ordenes/%2e%2e/x")]
        [InlineData("Ordenes\\x")]
        [InlineData("Ordenes/12:x")]
        [InlineData("Ordenes//12")]
        [InlineData("Ordenes/12/")]
        [InlineData("Ordenes/12\n")]
        [InlineData("/Ordenes")]
        [InlineData("Ordenes/a b")]
        [InlineData("http://otro.com/x")]
        public void RechazaLoQueNoSeaUnaRutaDeLasPantallas(string? ruta)
        {
            Assert.False(RutaProxy.TryNormalizar(ruta, out var rutaApi));
            Assert.Equal(string.Empty, rutaApi);
        }
    }
}
