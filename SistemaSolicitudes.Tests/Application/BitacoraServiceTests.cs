using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using SistemaSolicitudesApplication.Auditoria;
using SistemaSolicitudesApplication.Common;
using SistemaSolicitudesApplication.Common.Interfaces;
using SistemaSolicitudesCore.Entidades.Usuarios;
using SistemaSolicitudesInfrastructure.Data;

namespace SistemaSolicitudes.Tests.Application
{
    // Solo las validaciones: el borrado real es un procedimiento de SQL Server que la base en memoria no ejecuta
    // (el procedimiento se probó contra SQL Server con transacción y rollback)
    public class BitacoraServiceTests
    {
        private sealed class UsuarioFalso(int? id, string? rol) : IUsuarioActual
        {
            public int? Id { get; } = id;
            public string? Rol { get; } = rol;
        }

        private static (BitacoraService Servicio, AplicacionDbContext Contexto) Preparar(int? id, string? rol)
        {
            var contexto = new AplicacionDbContext(new DbContextOptionsBuilder<AplicacionDbContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
            return (new BitacoraService(contexto, contexto, new UsuarioFalso(id, rol), NullLogger<BitacoraService>.Instance), contexto);
        }

        private static BitacoraService Servicio(int? id, string? rol) => Preparar(id, rol).Servicio;

        [Theory]
        [InlineData(Rol.JefeEjecutor)]
        [InlineData(Rol.SubdirAdmin)]
        [InlineData(Rol.JefeOficina)]
        [InlineData(Rol.Tecnico)]
        [InlineData(Rol.Solicitante)]
        public async Task SoloElSuperAdminPuedePurgar(string rol)
        {
            var resultado = await Servicio(7, rol).PurgarAsync("Retención vencida");

            Assert.Equal(TipoError.Prohibido, resultado.Error);
        }

        [Fact]
        public async Task SinIdEnLaSesionPideIniciarSesionDeNuevo()
        {
            var resultado = await Servicio(null, Rol.SuperAdmin).PurgarAsync("Retención vencida");

            Assert.Equal(TipoError.NoAutorizado, resultado.Error);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        public async Task SinMotivoEsInvalido(string? motivo)
        {
            var resultado = await Servicio(1, Rol.SuperAdmin).PurgarAsync(motivo);

            Assert.Equal(TipoError.Invalido, resultado.Error);
        }

        [Theory]
        [InlineData(false, true)]   // el token dice SUPER_ADMIN pero la cuenta fue desactivada
        [InlineData(true, false)]   // la cuenta está activa pero ya no es SUPER_ADMIN
        public async Task UnAdministradorDesactivadoODegradadoNoPuedePurgarConUnTokenViejo(bool activo, bool esAdministrador)
        {
            var (servicio, contexto) = Preparar(1, Rol.SuperAdmin);
            contexto.Roles.Add(new Rol { Id = 1, RolNombre = esAdministrador ? Rol.SuperAdmin : Rol.Tecnico });
            contexto.Usuarios.Add(new Usuario { Id = 1, RolId = 1, activo = activo, FechaCreacion = new DateTime(2026, 1, 1) });
            await contexto.SaveChangesAsync();

            var resultado = await servicio.PurgarAsync("Retención vencida");

            Assert.Equal(TipoError.Prohibido, resultado.Error);
        }

        [Fact]
        public async Task UnUsuarioQueYaNoExisteNoPuedePurgar()
        {
            var resultado = await Servicio(99, Rol.SuperAdmin).PurgarAsync("Retención vencida");

            Assert.Equal(TipoError.Prohibido, resultado.Error);
        }

        [Fact]
        public async Task UnMotivoDe301CaracteresEsInvalido()
        {
            var resultado = await Servicio(1, Rol.SuperAdmin).PurgarAsync(new string('a', 301));

            Assert.Equal(TipoError.Invalido, resultado.Error);
        }
    }
}
