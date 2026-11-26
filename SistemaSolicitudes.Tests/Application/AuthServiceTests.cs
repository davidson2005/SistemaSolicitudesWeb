using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using SistemaSolicitudesApplication.Auth;
using SistemaSolicitudesApplication.Common;
using SistemaSolicitudesCore.Entidades.Usuarios;
using SistemaSolicitudesInfrastructure.Data;

namespace SistemaSolicitudes.Tests.Application
{
    public class AuthServiceTests
    {
        private const string Correo = "ana@t.mx";
        private const string Contrasena = "Secreta1";
        private static readonly string MensajeCredenciales = "Correo, contraseña o rol incorrectos.";

        // Hash de mentira reconocible: "hash:" es vigente, "viejo:" es de un algoritmo anterior y lo demás es texto plano
        private sealed class HasherDePrueba : IContrasenaHasher
        {
            public string Hashear(string contrasena) => "hash:" + contrasena;

            public VerificacionContrasena Verificar(string hash, string contrasena) =>
                hash == "hash:" + contrasena ? VerificacionContrasena.Correcta
                : hash == "viejo:" + contrasena ? VerificacionContrasena.CorrectaRequiereRehash
                : VerificacionContrasena.Incorrecta;

            public bool EsHash(string valor) => valor.StartsWith("hash:") || valor.StartsWith("viejo:");
        }

        private sealed class TokenDePrueba : ITokenService
        {
            public int Generados { get; private set; }

            public string GenerarToken(int id, string nombre, string correo, string rol)
            {
                Generados++;
                return $"token|{id}|{nombre}|{correo}|{rol}";
            }
        }

        private static (AuthService Servicio, AplicacionDbContext Contexto, TokenDePrueba Token) Preparar(string contrasenaGuardada = "hash:" + Contrasena)
        {
            var contexto = BaseDePrueba.Nueva();
            var rol = new Rol { Id = 2, RolNombre = Rol.Tecnico };
            contexto.Roles.Add(rol);
            contexto.Usuarios.Add(new Usuario
            {
                Id = 5,
                Nombre = "Ana",
                Apellido = "Prueba",
                Correo = Correo,
                Contrasena = contrasenaGuardada,
                RolId = 2,
                Rol = rol,
                FechaCreacion = RelojDePrueba.Ahora
            });
            contexto.SaveChanges();

            var token = new TokenDePrueba();
            var intentos = new IntentosLoginService(new MemoryCache(new MemoryCacheOptions()));
            return (new AuthService(contexto, token, new HasherDePrueba(), intentos, NullLogger<AuthService>.Instance), contexto, token);
        }

        private static LoginRequest Pide(string correo = Correo, string contrasena = Contrasena, string rol = Rol.Tecnico) =>
            new() { Correo = correo, Contrasena = contrasena, Rol = rol };

        [Fact]
        public async Task ConCredencialesCorrectasDevuelveElTokenYLosDatosDelUsuario()
        {
            var (servicio, _, _) = Preparar();

            var resultado = await servicio.LoginAsync(Pide());

            Assert.True(resultado.Exito);
            var respuesta = resultado.Valor!;
            Assert.True(respuesta.Exito);
            Assert.Equal("token|5|Ana|ana@t.mx|TECNICO", respuesta.Token);
            Assert.Equal(5, respuesta.User.Id);
            Assert.Equal("Ana", respuesta.User.Nombre);
            Assert.Equal(Correo, respuesta.User.Correo);
            Assert.Equal(Rol.Tecnico, respuesta.User.Rol);
        }

        [Fact]
        public async Task LaRespuestaNoIncluyeLaContrasenaNiSuHash()
        {
            var (servicio, _, _) = Preparar();

            var respuesta = (await servicio.LoginAsync(Pide())).Valor!;

            Assert.DoesNotContain(nameof(Usuario.Contrasena), respuesta.User.GetType().GetProperties().Select(p => p.Name));
            Assert.DoesNotContain("hash:", respuesta.Token);
        }

        [Fact]
        public async Task CorreoRolYContrasenaIncorrectosDanElMismoMensajeParaNoRevelarQueCuentasExisten()
        {
            var (servicio, _, token) = Preparar();

            var contrasenaMal = await servicio.LoginAsync(Pide(contrasena: "otra"));
            var correoInexistente = await servicio.LoginAsync(Pide(correo: "nadie@t.mx"));
            var rolEquivocado = await servicio.LoginAsync(Pide(rol: Rol.SuperAdmin));

            foreach (var resultado in new[] { contrasenaMal, correoInexistente, rolEquivocado })
            {
                Assert.Equal(TipoError.NoAutorizado, resultado.Error);
                Assert.Equal(MensajeCredenciales, resultado.Mensaje);
                Assert.Null(resultado.Valor);
            }
            Assert.Equal(0, token.Generados);
        }

        [Fact]
        public async Task UnaContrasenaGuardadaEnTextoPlanoNoPermiteEntrar()
        {
            var (servicio, _, _) = Preparar(contrasenaGuardada: Contrasena);

            Assert.Equal(TipoError.NoAutorizado, (await servicio.LoginAsync(Pide())).Error);
        }

        [Fact]
        public async Task AlQuintoIntentoFallidoElCorreoQuedaBloqueado()
        {
            var (servicio, _, _) = Preparar();

            for (var i = 1; i < IntentosLoginService.MaximoIntentos; i++)
                Assert.Equal(TipoError.NoAutorizado, (await servicio.LoginAsync(Pide(contrasena: "mal"))).Error);
            var quinto = await servicio.LoginAsync(Pide(contrasena: "mal"));

            Assert.Equal(TipoError.DemasiadosIntentos, quinto.Error);
            Assert.Contains("15 minutos", quinto.Mensaje);
        }

        [Fact]
        public async Task UnCorreoBloqueadoNoEntraNiConLaContrasenaCorrecta()
        {
            var (servicio, _, token) = Preparar();
            for (var i = 0; i < IntentosLoginService.MaximoIntentos; i++)
                await servicio.LoginAsync(Pide(contrasena: "mal"));

            var resultado = await servicio.LoginAsync(Pide());

            Assert.Equal(TipoError.DemasiadosIntentos, resultado.Error);
            Assert.Equal(0, token.Generados);
        }

        [Fact]
        public async Task ElBloqueoTambienCuentaLosCorreosQueNoExisten()
        {
            var (servicio, _, _) = Preparar();

            for (var i = 0; i < IntentosLoginService.MaximoIntentos; i++)
                await servicio.LoginAsync(Pide(correo: "fantasma@t.mx"));

            Assert.Equal(TipoError.DemasiadosIntentos, (await servicio.LoginAsync(Pide(correo: "fantasma@t.mx"))).Error);
        }

        [Fact]
        public async Task UnLoginCorrectoReiniciaLosIntentosFallidos()
        {
            var (servicio, _, _) = Preparar();
            for (var i = 1; i < IntentosLoginService.MaximoIntentos; i++)
                await servicio.LoginAsync(Pide(contrasena: "mal"));

            Assert.True((await servicio.LoginAsync(Pide())).Exito);

            for (var i = 1; i < IntentosLoginService.MaximoIntentos; i++)
                Assert.Equal(TipoError.NoAutorizado, (await servicio.LoginAsync(Pide(contrasena: "mal"))).Error);
        }

        [Fact]
        public async Task UnaContrasenaDeUnAlgoritmoAnteriorSeVuelveAHashearAlEntrar()
        {
            var (servicio, contexto, _) = Preparar(contrasenaGuardada: "viejo:" + Contrasena);

            Assert.True((await servicio.LoginAsync(Pide())).Exito);

            Assert.Equal("hash:" + Contrasena, contexto.Usuarios.AsEnumerable().Single().Contrasena);
        }

        [Fact]
        public async Task UnaContrasenaVigenteNoSeTocaAlEntrar()
        {
            var (servicio, contexto, _) = Preparar();

            await servicio.LoginAsync(Pide());

            Assert.Equal("hash:" + Contrasena, contexto.Usuarios.AsEnumerable().Single().Contrasena);
        }

        [Fact]
        public async Task UnaContrasenaDeOtroAlgoritmoIncorrectaNoSeRehashea()
        {
            var (servicio, contexto, _) = Preparar(contrasenaGuardada: "viejo:" + Contrasena);

            Assert.Equal(TipoError.NoAutorizado, (await servicio.LoginAsync(Pide(contrasena: "mal"))).Error);
            Assert.Equal("viejo:" + Contrasena, contexto.Usuarios.AsEnumerable().Single().Contrasena);
        }
    }
}
