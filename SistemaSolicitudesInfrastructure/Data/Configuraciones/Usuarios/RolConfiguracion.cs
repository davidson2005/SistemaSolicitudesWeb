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
                // Los Id 1 a 4 conservan a los usuarios que ya existían: Administrador pasó a SUPER_ADMIN,
                // Tecnico a TECNICO, Encargado a JEFE_EJECUTOR y Solicitante a SOLICITANTE
                new Rol { Id = 1, RolNombre = Rol.SuperAdmin },
                new Rol { Id = 2, RolNombre = Rol.Tecnico },
                new Rol { Id = 3, RolNombre = Rol.JefeEjecutor },
                new Rol { Id = 4, RolNombre = Rol.Solicitante },
                new Rol { Id = 5, RolNombre = Rol.JefeAreaSolicitante },
                new Rol { Id = 6, RolNombre = Rol.JefeOficina },
                new Rol { Id = 7, RolNombre = Rol.SubdirAdmin },
                new Rol { Id = 8, RolNombre = Rol.Finanzas }
            );
        }
    }
}
