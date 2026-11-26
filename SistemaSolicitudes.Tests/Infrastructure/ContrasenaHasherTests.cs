using Microsoft.AspNetCore.Identity;
using SistemaSolicitudesApplication.Auth;
using SistemaSolicitudesCore.Entidades.Usuarios;
using SistemaSolicitudesInfrastructure.Auth;

namespace SistemaSolicitudes.Tests.Infrastructure
{
    public class ContrasenaHasherTests
    {
        private readonly ContrasenaHasher _hasher = new();

        [Fact]
        public void VerificaLaContrasenaCorrectaYRechazaLaIncorrecta()
        {
            var hash = _hasher.Hashear("Secreta123");

            Assert.True(_hasher.EsHash(hash));
            Assert.Equal(VerificacionContrasena.Correcta, _hasher.Verificar(hash, "Secreta123"));
            Assert.Equal(VerificacionContrasena.Incorrecta, _hasher.Verificar(hash, "otra"));
        }

        [Fact]
        public void LaContrasenaEnTextoPlanoNoEsHashNiSeAcepta()
        {
            Assert.False(_hasher.EsHash("Secreta123"));
            Assert.Equal(VerificacionContrasena.Incorrecta, _hasher.Verificar("Secreta123", "Secreta123"));
        }

        [Fact]
        public void AceptaLosHashGuardadosAntesDelCambio()
        {
            // Antes se registraba PasswordHasher<Usuario>; los hash ya guardados en la base deben seguir sirviendo
            var hashAnterior = new PasswordHasher<Usuario>().HashPassword(null!, "Secreta123");

            Assert.True(_hasher.EsHash(hashAnterior));
            Assert.Equal(VerificacionContrasena.Correcta, _hasher.Verificar(hashAnterior, "Secreta123"));
        }
    }
}
