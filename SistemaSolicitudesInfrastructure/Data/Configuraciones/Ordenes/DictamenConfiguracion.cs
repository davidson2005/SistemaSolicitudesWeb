using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SistemaSolicitudesCore.Entidades.Ordenes;

namespace SistemaSolicitudesInfrastructure.Data.Configuraciones.Ordenes
{
    // Las tablas Dictamenes y EvidenciasDictamen no admiten UPDATE ni DELETE: lo impiden triggers INSTEAD OF creados en la
    // migración (son evidencia de auditoría). Por eso las relaciones son Restrict y el código nunca modifica ni borra sus filas.
    // HasTrigger le avisa a EF que la tabla tiene triggers, para que sus INSERT no usen la cláusula OUTPUT, que SQL Server
    // no permite con triggers.
    // Los triggers frenan a la aplicación y a quien intente un UPDATE o DELETE directo, pero una cuenta con ALTER o CONTROL
    // sobre la base puede quitarlos, y TRUNCATE no los dispara: la cuenta con la que corre la API no debe ser db_owner
    public class DictamenConfiguracion : IEntityTypeConfiguration<Dictamen>
    {
        public void Configure(EntityTypeBuilder<Dictamen> e)
        {
            e.ToTable("Dictamenes", t =>
            {
                t.HasTrigger("TR_Dictamenes_Inmutable");
                t.HasCheckConstraint("CK_Dictamen_Costo", "[RequiereCompra] = 0 OR [CostoEstimado] > 0");
            });
            e.Property(d => d.Descripcion).HasColumnType("nvarchar(1000)");
            e.Property(d => d.Refacciones).HasColumnType("nvarchar(500)");
            e.Property(d => d.CostoEstimado).HasColumnType("decimal(18,2)");

            // Una orden tiene a lo sumo un dictamen
            e.HasOne(d => d.Orden).WithOne(o => o.Dictamen)
                .HasForeignKey<Dictamen>(d => d.Num_Control).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(d => d.Num_Control).IsUnique();

            e.HasOne(d => d.Tecnico).WithMany().HasForeignKey(d => d.TecnicoId).OnDelete(DeleteBehavior.Restrict);
        }
    }

    public class EvidenciaDictamenConfiguracion : IEntityTypeConfiguration<EvidenciaDictamen>
    {
        public void Configure(EntityTypeBuilder<EvidenciaDictamen> e)
        {
            e.ToTable("EvidenciasDictamen", t =>
            {
                t.HasTrigger("TR_EvidenciasDictamen_Inmutable");
                t.HasCheckConstraint("CK_Evidencia_Tipo", "[TipoContenido] IN ('image/jpeg', 'image/png')");
                t.HasCheckConstraint("CK_Evidencia_Tamano", "[Tamano] BETWEEN 1 AND 5242880");
            });
            e.Property(x => x.NombreArchivo).HasColumnType("varchar(40)");
            e.HasIndex(x => x.NombreArchivo).IsUnique();
            e.Property(x => x.TipoContenido).HasColumnType("varchar(20)");
            e.Property(x => x.HashSha256).HasColumnType("char(64)");

            e.HasOne(x => x.Dictamen).WithMany(d => d.Evidencias)
                .HasForeignKey(x => x.DictamenId).OnDelete(DeleteBehavior.Restrict);
        }
    }
}
