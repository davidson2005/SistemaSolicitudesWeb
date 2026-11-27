using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SistemaSolicitudesCore.Entidades.Ordenes;

namespace SistemaSolicitudesInfrastructure.Data.Configuraciones.Ordenes
{
    // Entidad puente Orden - Herramienta (N:M)
    public class OrdenHerramientaConfiguracion : IEntityTypeConfiguration<OrdenHerramienta>
    {
        public void Configure(EntityTypeBuilder<OrdenHerramienta> e)
        {
            // Un préstamo no se borra (RNF-010): se devuelve, se pierde o se cobra. El trigger lo impide en la base
            e.HasKey(oh => oh.Id);
            e.HasIndex(oh => new { oh.Num_Control, oh.Cod_Herramientas });
            e.Property(oh => oh.MontoCobrado).HasColumnType("decimal(10,2)");
            e.Property(oh => oh.ValorReposicionAlPerder).HasColumnType("decimal(10,2)");
            e.Property(oh => oh.Version).IsRowVersion();
            e.ToTable(t =>
            {
                t.HasTrigger("TR_OrdenHerramientas_NoBorrar");
                t.HasCheckConstraint("CK_OrdenHerramienta_Cantidad", "[Cantidad_Utilizada] > 0");
            });
            e.Property(oh => oh.Observaciones).HasMaxLength(200).HasColumnType("nvarchar(200)");
            e.Property(oh => oh.Estado).HasConversion<string>().HasColumnType("nvarchar(20)");

            e.HasOne(oh => oh.OrdenDeTrabajo)
                .WithMany(o => o.OrdenHerramientas)
                .HasForeignKey(oh => oh.Num_Control)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasOne(oh => oh.Herramienta)
                .WithMany(h => h.OrdenHerramientas)
                .HasForeignKey(oh => oh.Cod_Herramientas)
                .OnDelete(DeleteBehavior.Restrict);

            // Técnico que tiene la herramienta prestada
            e.HasOne(oh => oh.Tecnico)
                .WithMany(u => u.HerramientasPrestadas)
                .HasForeignKey(oh => oh.TecnicoId)
                .OnDelete(DeleteBehavior.Restrict);
        }
    }
}
