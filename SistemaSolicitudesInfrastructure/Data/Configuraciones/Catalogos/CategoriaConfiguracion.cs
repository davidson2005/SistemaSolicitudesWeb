using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SistemaSolicitudesCore.Entidades.Catalogos;

namespace SistemaSolicitudesInfrastructure.Data.Configuraciones.Catalogos
{
    public class CategoriaConfiguracion : IEntityTypeConfiguration<Categoria>
    {
        public void Configure(EntityTypeBuilder<Categoria> e)
        {
            e.Property(c => c.Nombre).HasColumnType("varchar(50)");
            e.HasIndex(c => c.Nombre).IsUnique();

            // Una categoría en uso no se puede borrar
            e.HasMany(c => c.Materiales).WithOne(m => m.Categoria)
                .HasForeignKey(m => m.CategoriaId).OnDelete(DeleteBehavior.Restrict);
            e.HasMany(c => c.Herramientas).WithOne(h => h.Categoria)
                .HasForeignKey(h => h.CategoriaId).OnDelete(DeleteBehavior.Restrict);

            e.HasData(
                new Categoria { Id = 1, Nombre = "Limpieza" },
                new Categoria { Id = 2, Nombre = "Jardinería" },
                new Categoria { Id = 3, Nombre = "Químicos" }
            );
        }
    }
}
