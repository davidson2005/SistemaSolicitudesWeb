using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SistemaSolicitudesCore.Entidades.Usuarios;

namespace SistemaSolicitudesInfrastructure.Data.Configuraciones.Usuarios
{
    public class RestablecimientoContrasenaConfiguracion : IEntityTypeConfiguration<RestablecimientoContrasena>
    {
        public void Configure(EntityTypeBuilder<RestablecimientoContrasena> e)
        {
            e.ToTable("RestablecimientosContrasena");
            // Solo se guarda la huella del token, nunca el token: quien lea la base no puede usar un enlace pendiente
            e.Property(r => r.HuellaToken).HasColumnType("char(64)");
            e.HasIndex(r => r.HuellaToken).IsUnique();
            e.Property(r => r.Version).IsRowVersion();
            // El Nonce del que se calcula el token (con una clave del servidor); no es el token
            e.Property(r => r.Nonce).HasColumnType("varbinary(32)");
            e.HasIndex(r => new { r.EnviadoEn, r.VenceEn });
            e.HasIndex(r => r.UsuarioId);
            // Si el usuario deja de existir no tiene sentido conservar sus enlaces (los usuarios no se borran, pero la FK debe ser explícita)
            e.HasOne(r => r.Usuario).WithMany().HasForeignKey(r => r.UsuarioId).OnDelete(DeleteBehavior.Cascade);
        }
    }
}
