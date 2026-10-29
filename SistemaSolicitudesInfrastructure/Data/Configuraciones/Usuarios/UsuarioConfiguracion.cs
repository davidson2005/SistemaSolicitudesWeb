using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SistemaSolicitudesCore.Entidades.Usuarios;

namespace SistemaSolicitudesInfrastructure.Data.Configuraciones.Usuarios
{
    public class UsuarioConfiguracion : IEntityTypeConfiguration<Usuario>
    {
        public void Configure(EntityTypeBuilder<Usuario> e)
        {
            e.Property(u => u.Nombre).HasMaxLength(25);
            e.Property(u => u.Correo).HasMaxLength(50);
            e.Property(u => u.Contrasena).HasMaxLength(255);

            e.HasIndex(u => u.Correo).IsUnique();
        }
    }
}
