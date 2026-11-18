using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SistemaSolicitudesCore.Entidades.Auditoria;

namespace SistemaSolicitudesInfrastructure.Data.Configuraciones.Auditoria
{
    public class RegistroBitacoraConfiguracion : IEntityTypeConfiguration<RegistroBitacora>
    {
        public void Configure(EntityTypeBuilder<RegistroBitacora> e)
        {
            e.ToTable("Bitacora");
            e.Property(r => r.Entidad).HasColumnType("varchar(20)");
            e.Property(r => r.Clave).HasColumnType("varchar(20)");
            e.Property(r => r.Accion).HasColumnType("nvarchar(40)");
            e.Property(r => r.Detalle).HasColumnType("nvarchar(500)");

            // Para sacar el historial de una solicitud u orden
            e.HasIndex(r => new { r.Entidad, r.Clave });

            // Quien hizo la acción no se puede borrar: el historial se perdería
            e.HasOne(r => r.Usuario).WithMany().HasForeignKey(r => r.UsuarioId).OnDelete(DeleteBehavior.Restrict);
        }
    }
}
