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

            // Datos semilla. RolNombre debe coincidir con el valor que manda el login (Web: Constantes/Roles.cs)
            e.HasData(
                new Rol { Id = 1, RolNombre = Rol.Administrador },
                new Rol { Id = 2, RolNombre = Rol.Tecnico },
                new Rol { Id = 3, RolNombre = Rol.Encargado },
                new Rol { Id = 4, RolNombre = Rol.Solicitante }
            );
        }
    }
}
