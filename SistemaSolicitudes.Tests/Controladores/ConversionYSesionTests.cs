using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using SistemaSolicitudesApplication.Common;
using SistemaSolicitudesCore.Entidades.Usuarios;
using SolicitudesApiWeb;
using SolicitudesApiWeb.Services;
using System.Security.Claims;

namespace SistemaSolicitudes.Tests.Controladores
{
    public class ResultadoServicioExtensionsTests
    {
        private static string? Mensaje(object? cuerpo) =>
            (string?)cuerpo!.GetType().GetProperty("mensaje")!.GetValue(cuerpo);

        [Fact]
        public void UnExitoConValorEs200ConElValor()
        {
            var respuesta = ResultadoServicio<string>.Ok("hola").ComoRespuesta();

            var ok = Assert.IsType<OkObjectResult>(respuesta);
            Assert.Equal("hola", ok.Value);
        }

        [Fact]
        public void UnExitoSinValorEs204()
        {
            Assert.IsType<NoContentResult>(ResultadoServicio.Ok().ComoRespuesta());
        }

        [Fact]
        public void UnExitoConValorNuloSigueSiendo200()
        {
            Assert.IsType<OkObjectResult>(ResultadoServicio<string?>.Ok(null).ComoRespuesta());
        }

        [Theory]
        [InlineData(TipoError.NoEncontrado, 404)]
        [InlineData(TipoError.Conflicto, 409)]
        [InlineData(TipoError.Invalido, 400)]
        [InlineData(TipoError.NoAutorizado, 401)]
        [InlineData(TipoError.DemasiadosIntentos, 429)]
        [InlineData(TipoError.Prohibido, 403)]
        public void CadaErrorTieneSuCodigoYLlevaElMensaje(TipoError error, int codigo)
        {
            var resultado = error switch
            {
                TipoError.NoEncontrado => ResultadoServicio.NoEncontrado("m"),
                TipoError.Conflicto => ResultadoServicio.Conflicto("m"),
                TipoError.Invalido => ResultadoServicio.Invalido("m"),
                TipoError.NoAutorizado => ResultadoServicio.NoAutorizado("m"),
                TipoError.DemasiadosIntentos => ResultadoServicio.DemasiadosIntentos("m"),
                _ => ResultadoServicio.Prohibido("m")
            };

            var respuesta = Assert.IsAssignableFrom<ObjectResult>(resultado.ComoRespuesta());

            Assert.Equal(codigo, respuesta.StatusCode);
            Assert.Equal("m", Mensaje(respuesta.Value));
        }

        [Fact]
        public void UnErrorConValorTipadoNoFiltraElValor()
        {
            var respuesta = Assert.IsAssignableFrom<ObjectResult>(ResultadoServicio<string>.Conflicto("choque").ComoRespuesta());

            Assert.Equal(409, respuesta.StatusCode);
            Assert.Equal("choque", Mensaje(respuesta.Value));
        }
    }

    public class UsuarioActualTests
    {
        private static IHttpContextAccessor Accesor(params Claim[] claims) =>
            new HttpContextAccessor { HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity(claims, "prueba")) } };

        [Fact]
        public void LeeElIdYElRolDelToken()
        {
            var actual = new UsuarioActual(Accesor(new Claim(ClaimTypes.NameIdentifier, "42"), new Claim(ClaimTypes.Role, Rol.Finanzas)));

            Assert.Equal(42, actual.Id);
            Assert.Equal(Rol.Finanzas, actual.Rol);
        }

        [Fact]
        public void UnTokenAnteriorSinIdDaIdNuloPeroConservaElRol()
        {
            var actual = new UsuarioActual(Accesor(new Claim(ClaimTypes.Role, Rol.Tecnico)));

            Assert.Null(actual.Id);
            Assert.Equal(Rol.Tecnico, actual.Rol);
        }

        [Theory]
        [InlineData("abc")]
        [InlineData("")]
        [InlineData("1.5")]
        [InlineData("99999999999")]
        public void UnIdQueNoEsUnEnteroDaIdNulo(string valor)
        {
            Assert.Null(new UsuarioActual(Accesor(new Claim(ClaimTypes.NameIdentifier, valor))).Id);
        }

        [Fact]
        public void UnaPeticionAnonimaNoTieneIdNiRol()
        {
            var actual = new UsuarioActual(new HttpContextAccessor { HttpContext = new DefaultHttpContext() });

            Assert.Null(actual.Id);
            Assert.Null(actual.Rol);
        }

        [Fact]
        public void SinContextoHttpNoTieneIdNiRol()
        {
            var actual = new UsuarioActual(new HttpContextAccessor());

            Assert.Null(actual.Id);
            Assert.Null(actual.Rol);
        }

        [Fact]
        public void LeeElUsuarioEnCadaUsoYNoAlConstruirse()
        {
            var accesor = new HttpContextAccessor();
            var actual = new UsuarioActual(accesor);
            Assert.Null(actual.Id);

            accesor.HttpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, "7")], "prueba"))
            };

            Assert.Equal(7, actual.Id);
        }
    }
}
