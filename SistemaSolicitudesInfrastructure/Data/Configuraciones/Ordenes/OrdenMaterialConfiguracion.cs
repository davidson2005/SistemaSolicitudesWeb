using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SistemaSolicitudesCore.Entidades.Ordenes;

namespace SistemaSolicitudesInfrastructure.Data.Configuraciones.Ordenes
{
    // Entidad puente Orden - Material (N:M)
    public class OrdenMaterialConfiguracion : IEntityTypeConfiguration<OrdenMaterial>
    {
        public void Configure(EntityTypeBuilder<OrdenMaterial> e)
        {
            e.HasKey(om => new { om.Num_Control, om.MaterialId });

            e.HasOne(om => om.OrdenDeTrabajo)
                .WithMany(o => o.OrdenMateriales)
                .HasForeignKey(om => om.Num_Control)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasOne(om => om.Material)
                .WithMany(m => m.OrdenMateriales)
                .HasForeignKey(om => om.MaterialId)
                .OnDelete(DeleteBehavior.Restrict);
        }
    }
}
