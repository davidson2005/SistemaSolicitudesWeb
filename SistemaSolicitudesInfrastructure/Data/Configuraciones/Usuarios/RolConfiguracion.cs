using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SistemaSolicitudesCore.Entidades.Usuarios;

namespace SistemaSolicitudesInfrastructure.Data.Configuraciones.Usuarios
{
    public class RolConfiguracion : IEntityTypeConfiguration<Rol>
    {
        public void Configure(EntityTypeBuilder<Rol> e)
        {
            e.Property(r => r.RolNombre).HasMaxLength(50);

            // Datos semilla. RolNombre debe coincidir con el valor que manda el login (Views/Login/Index.cshtml)
            e.HasData(
                new Rol { Id = 1, RolNombre = "Administrador" },
                new Rol { Id = 2, RolNombre = "Tecnico" },
                new Rol { Id = 3, RolNombre = "Encargado" },
                new Rol { Id = 4, RolNombre = "Solicitante" }
            );
        }
    }
}
