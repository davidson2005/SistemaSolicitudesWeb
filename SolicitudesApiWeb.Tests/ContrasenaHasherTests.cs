using Microsoft.AspNetCore.Identity;
using SistemaSolicitudesApplication.Auth;
using SistemaSolicitudesCore.Entidades;
using SistemaSolicitudesInfrastructure.Auth;

namespace SolicitudesApiWeb.Tests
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
            var hashAnterior = new PasswordHasher<Usuario>().HashPassword(new Usuario(), "Secreta123");

            Assert.True(_hasher.EsHash(hashAnterior));
            Assert.Equal(VerificacionContrasena.Correcta, _hasher.Verificar(hashAnterior, "Secreta123"));
        }
    }
}
