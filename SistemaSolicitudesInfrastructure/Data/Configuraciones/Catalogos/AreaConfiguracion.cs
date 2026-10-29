using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SistemaSolicitudesCore.Entidades;

namespace SistemaSolicitudesInfrastructure.Data.Configuraciones
{
    public class AreaConfiguracion : IEntityTypeConfiguration<Area>
    {
        public void Configure(EntityTypeBuilder<Area> e)
        {
            e.Property(a => a.Nombre).HasColumnType("varchar(50)");
        }
    }
}
