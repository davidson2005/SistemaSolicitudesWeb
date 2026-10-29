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
        }
    }
}
