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

            public int Verificaciones { get; private set; }

            public VerificacionContrasena Verificar(string hash, string contrasena)
            {
                Verificaciones++;
                return Comparar(hash, contrasena);
            }

            private static VerificacionContrasena Comparar(string hash, string contrasena) =>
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

        [Theory]
        [InlineData(null, "x")]
        [InlineData("  ", "x")]
        [InlineData(Correo, null)]
        [InlineData(Correo, "")]
        public async Task UnLoginSinCorreoOContrasenaEsInvalido(string? correo, string? contrasena)
        {
            var (servicio, _, _) = Preparar();

            var resultado = await servicio.LoginAsync(new LoginRequest { Correo = correo!, Contrasena = contrasena! });

            Assert.Equal(TipoError.Invalido, resultado.Error);
        }

        [Fact]
        public async Task ElLoginAvisaCuandoLaContrasenaEsTemporal()
        {
            var (servicio, contexto, _) = Preparar();
            Assert.False((await servicio.LoginAsync(Pide())).Valor!.DebeCambiarContrasena);

            (await contexto.Usuarios.FindAsync(5))!.RestablecerContrasena("hash:" + Contrasena, RelojDePrueba.Ahora);
            await contexto.SaveChangesAsync();

            Assert.True((await servicio.LoginAsync(Pide())).Valor!.DebeCambiarContrasena);
        }

        [Fact]
        public async Task ConUnCorreoQueNoExisteTambienSeVerificaUnHashParaQueElTiempoNoRevele()
        {
            var contexto = BaseDePrueba.Nueva();
            var hasher = new HasherDePrueba();
            var servicio = new AuthService(contexto, new TokenDePrueba(), hasher, new IntentosLoginService(new MemoryCache(new MemoryCacheOptions())), NullLogger<AuthService>.Instance);

            var resultado = await servicio.LoginAsync(Pide(correo: "nadie@t.mx"));

            Assert.Equal(TipoError.NoAutorizado, resultado.Error);
            Assert.Equal(1, hasher.Verificaciones);
        }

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

        [Fact]
        public async Task UnUsuarioDesactivadoNoEntraYRecibeLaMismaRespuestaQueUnoQueNoExiste()
        {
            var (servicio, contexto, token) = Preparar();
            contexto.Usuarios.Single().activo = false;
            contexto.SaveChanges();

            var resultado = await servicio.LoginAsync(Pide());

            Assert.Equal(TipoError.NoAutorizado, resultado.Error);
            Assert.Equal(MensajeCredenciales, resultado.Mensaje);
            Assert.Equal(0, token.Generados);
            // Con la contraseña correcta o con otra, la respuesta no distingue una cuenta desactivada de una inexistente
            var inexistente = await servicio.LoginAsync(Pide(correo: "nadie@t.mx"));
            Assert.Equal(inexistente.Mensaje, resultado.Mensaje);
        }

        [Fact]
        public async Task SiSeReactivaElUsuarioVuelveAEntrar()
        {
            var (servicio, contexto, _) = Preparar();
            var usuario = contexto.Usuarios.Single();
            usuario.activo = false;
            contexto.SaveChanges();
            Assert.False((await servicio.LoginAsync(Pide())).Exito);

            usuario.activo = true;
            contexto.SaveChanges();

            Assert.True((await servicio.LoginAsync(Pide())).Exito);
        }

        // ---------- El rol sale del usuario (RF-001) ----------

        [Fact]
        public async Task SinMandarRolEntraConElRolRegistradoDelUsuario()
        {
            var (servicio, _, token) = Preparar();

            var resultado = await servicio.LoginAsync(new LoginRequest { Correo = Correo, Contrasena = Contrasena });

            Assert.True(resultado.Exito);
            Assert.Equal(Rol.Tecnico, resultado.Valor!.User.Rol);
            Assert.Equal("token|5|Ana|ana@t.mx|TECNICO", resultado.Valor.Token);
            Assert.Equal(1, token.Generados);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        public async Task UnRolVacioSeTrataComoNoEnviado(string? rol)
        {
            var (servicio, _, _) = Preparar();

            var resultado = await servicio.LoginAsync(new LoginRequest { Correo = Correo, Contrasena = Contrasena, Rol = rol });

            Assert.True(resultado.Exito);
            Assert.Equal(Rol.Tecnico, resultado.Valor!.User.Rol);
        }

        [Fact]
        public async Task UnRolQueNoEsElRegistradoSigueRechazandoElLogin()
        {
            var (servicio, _, token) = Preparar();

            var resultado = await servicio.LoginAsync(new LoginRequest { Correo = Correo, Contrasena = Contrasena, Rol = Rol.SuperAdmin });

            Assert.Equal(TipoError.NoAutorizado, resultado.Error);
            Assert.Equal(MensajeCredenciales, resultado.Mensaje);
            Assert.Equal(0, token.Generados);
        }

        [Fact]
        public async Task SinRolUnaContrasenaIncorrectaSigueRechazandoYContandoElIntento()
        {
            var (servicio, _, token) = Preparar();

            for (var i = 1; i < IntentosLoginService.MaximoIntentos; i++)
                Assert.Equal(TipoError.NoAutorizado, (await servicio.LoginAsync(new LoginRequest { Correo = Correo, Contrasena = "mala" })).Error);
            Assert.Equal(TipoError.DemasiadosIntentos, (await servicio.LoginAsync(new LoginRequest { Correo = Correo, Contrasena = "mala" })).Error);

            Assert.Equal(0, token.Generados);
        }
    }
}
