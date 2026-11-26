using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SistemaSolicitudesCore.Entidades.Catalogos;

namespace SistemaSolicitudesInfrastructure.Data.Configuraciones.Catalogos
{
    public class EdificioConfiguracion : IEntityTypeConfiguration<Edificio>
    {
        public void Configure(EntityTypeBuilder<Edificio> e)
        {
            e.Property(x => x.Nombre).HasMaxLength(50).HasColumnType("nvarchar(50)");
            e.Property(x => x.Ubicacion).HasMaxLength(100).HasColumnType("nvarchar(100)");
            e.Property(x => x.Descripcion).HasMaxLength(100).HasColumnType("nvarchar(100)");
        }
    }
}
