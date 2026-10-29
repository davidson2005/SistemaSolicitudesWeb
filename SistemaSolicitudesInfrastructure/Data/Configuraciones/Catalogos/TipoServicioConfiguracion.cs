using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SistemaSolicitudesCore.Entidades;

namespace SistemaSolicitudesInfrastructure.Data.Configuraciones
{
    public class TipoServicioConfiguracion : IEntityTypeConfiguration<TipoServicio>
    {
        public void Configure(EntityTypeBuilder<TipoServicio> e)
        {
            e.Property(t => t.Nombre).HasColumnType("varchar(50)");
        }
    }
}
