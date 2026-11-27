using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SistemaSolicitudesCore.Entidades.Inventario;

namespace SistemaSolicitudesInfrastructure.Data.Configuraciones.Inventario
{
    public class HerramientaConfiguracion : IEntityTypeConfiguration<Herramienta>
    {
        public void Configure(EntityTypeBuilder<Herramienta> e)
        {
            e.HasKey(h => h.Cod_Herramientas);
            e.Property(h => h.Nombre_Herramientas).HasColumnType("varchar(20)");
            e.Property(h => h.Numero_Serie).HasColumnType("nvarchar(20)");
            e.Property(h => h.Marca).HasColumnType("varchar(20)");

            e.Property(h => h.ValorReposicion).HasColumnType("decimal(10,2)");
            // rowversion: si dos peticiones cambian el total de piezas a la vez, la segunda no pisa a la primera
            e.Property(h => h.Version).IsRowVersion();

            // Una herramienta con número de serie es una sola pieza; si se pierde (0 piezas) conserva su número
            e.ToTable(t =>
            {
                t.HasCheckConstraint("CK_Herramienta_NumeroSerie", "[Numero_Serie] IS NULL OR [Cantidad] <= 1");
                t.HasCheckConstraint("CK_Herramienta_Cantidad", "[Cantidad] >= 0");
                t.HasCheckConstraint("CK_Herramienta_ValorReposicion", "[ValorReposicion] >= 0");
            });
        }
    }

    public class CondicionHerramientaConfiguracion : IEntityTypeConfiguration<CondicionHerramienta>
    {
        public void Configure(EntityTypeBuilder<CondicionHerramienta> e)
        {
            e.Property(c => c.Nombre).HasColumnType("varchar(20)");
        }
    }

    public class EstadoHerramientaConfiguracion : IEntityTypeConfiguration<EstadoHerramienta>
    {
        public void Configure(EntityTypeBuilder<EstadoHerramienta> e)
        {
            e.Property(c => c.Nombre).HasColumnType("varchar(20)");
        }
    }
}
