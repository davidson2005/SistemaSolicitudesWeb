using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SistemaSolicitudesCore.Entidades.Auditoria;

namespace SistemaSolicitudesInfrastructure.Data.Configuraciones.Auditoria
{
    public class ProgresoDeAvisosConfiguracion : IEntityTypeConfiguration<ProgresoDeAvisos>
    {
        public void Configure(EntityTypeBuilder<ProgresoDeAvisos> e)
        {
            e.ToTable("ProgresoAvisos", t => t.HasCheckConstraint("CK_ProgresoAvisos_UnaFila", "[Id] = 1"));
            // Una sola fila (Id = 1); la fija el código, no la base
            e.Property(p => p.Id).ValueGeneratedNever();
        }
    }
}
