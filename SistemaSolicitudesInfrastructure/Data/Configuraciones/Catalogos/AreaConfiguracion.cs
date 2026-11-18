using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SistemaSolicitudesCore.Entidades.Catalogos;

namespace SistemaSolicitudesInfrastructure.Data.Configuraciones.Catalogos
{
    public class AreaConfiguracion : IEntityTypeConfiguration<Area>
    {
        public void Configure(EntityTypeBuilder<Area> e)
        {
            e.Property(a => a.Nombre).HasColumnType("varchar(50)");

            // Restrict: SQL Server no admite cascada ni SET NULL en la relación consigo misma ni en el ciclo Área-Usuario
            e.HasOne(a => a.AreaPadre).WithMany(a => a.Subareas)
                .HasForeignKey(a => a.AreaPadreId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(a => a.Jefe).WithMany()
                .HasForeignKey(a => a.JefeId).OnDelete(DeleteBehavior.Restrict);
        }
    }
}
