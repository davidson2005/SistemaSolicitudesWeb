using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SistemaSolicitudesCore.Entidades.Inventario;

namespace SistemaSolicitudesInfrastructure.Data.Configuraciones.Inventario
{
    public class MaterialConfiguracion : IEntityTypeConfiguration<Material>
    {
        public void Configure(EntityTypeBuilder<Material> e)
        {
            e.Property(m => m.Codigo).HasColumnType("varchar(20)");
            e.HasIndex(m => m.Codigo).IsUnique();
            e.Property(m => m.Nombre).HasColumnType("varchar(50)");
            e.Property(m => m.UnidadMedida).HasColumnType("varchar(20)");

            // Evita cantidades negativas en el inventario desde la BD
            e.ToTable(t =>
            {
                t.HasCheckConstraint("CK_Material_CantidadDisponible", "[CantidadDisponible] >= 0");
                t.HasCheckConstraint("CK_Material_CantidadMinima", "[CantidadMinima] >= 0");
            });
        }
    }
}
