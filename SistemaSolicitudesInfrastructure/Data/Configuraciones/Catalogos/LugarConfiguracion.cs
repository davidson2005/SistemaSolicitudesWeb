using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SistemaSolicitudesCore.Entidades.Catalogos;

namespace SistemaSolicitudesInfrastructure.Data.Configuraciones.Catalogos
{
    public class LugarConfiguracion : IEntityTypeConfiguration<Lugar>
    {
        public void Configure(EntityTypeBuilder<Lugar> e)
        {
            // Mismo largo que Solicitud.LugarFalla, que guarda una copia del nombre
            e.Property(x => x.Nombre).HasMaxLength(100).HasColumnType("nvarchar(100)");

            // El nombre no se repite dentro de un edificio (sí entre edificios: "Aula 1" puede estar en varios)
            e.HasIndex(x => new { x.EdificioId, x.Nombre }).IsUnique();

            // Un edificio con lugares no se puede borrar
            e.HasOne(x => x.Edificio).WithMany(ed => ed.Lugares).HasForeignKey(x => x.EdificioId).OnDelete(DeleteBehavior.Restrict);
        }
    }
}
