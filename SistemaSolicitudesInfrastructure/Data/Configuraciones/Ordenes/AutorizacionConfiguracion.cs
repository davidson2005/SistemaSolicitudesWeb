using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SistemaSolicitudesCore.Entidades.Ordenes;

namespace SistemaSolicitudesInfrastructure.Data.Configuraciones.Ordenes
{
    // Las tablas DecisionesAutorizacion y CotizacionesOrden no admiten UPDATE ni DELETE: lo impiden triggers INSTEAD OF creados
    // en la migración (son evidencia de auditoría del gasto). Por eso las relaciones son Restrict y el código nunca modifica
    // ni borra sus filas. HasTrigger le avisa a EF que la tabla tiene triggers, para que sus INSERT no usen la cláusula
    // OUTPUT, que SQL Server no permite con triggers.
    // Los triggers frenan a la aplicación, pero una cuenta con ALTER o CONTROL sobre la base puede quitarlos y TRUNCATE no los
    // dispara: la cuenta con la que corre la API no debe ser db_owner
    public class DecisionAutorizacionConfiguracion : IEntityTypeConfiguration<DecisionAutorizacion>
    {
        public void Configure(EntityTypeBuilder<DecisionAutorizacion> e)
        {
            e.ToTable("DecisionesAutorizacion", t =>
            {
                t.HasTrigger("TR_DecisionesAutorizacion_Inmutable");
                t.HasCheckConstraint("CK_Decision_Partida", "[Partida] IS NULL OR [Partida] LIKE '[0-9][0-9][0-9][0-9][0-9]'");
                t.HasCheckConstraint("CK_Decision_Monto", "[MontoAutorizado] IS NULL OR [MontoAutorizado] > 0");
            });
            e.Property(d => d.Paso).HasConversion<string>().HasColumnType("nvarchar(20)");
            e.Property(d => d.Resolucion).HasConversion<string>().HasColumnType("nvarchar(20)");
            e.Property(d => d.Motivo).HasColumnType("nvarchar(500)");
            e.Property(d => d.Partida).HasColumnType("nvarchar(5)");
            e.Property(d => d.MontoAutorizado).HasColumnType("decimal(18,2)");

            e.HasOne(d => d.Orden).WithMany(o => o.Decisiones)
                .HasForeignKey(d => d.Num_Control).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(d => d.Num_Control);

            e.HasOne(d => d.Usuario).WithMany().HasForeignKey(d => d.UsuarioId).OnDelete(DeleteBehavior.Restrict);
        }
    }

    public class CotizacionOrdenConfiguracion : IEntityTypeConfiguration<CotizacionOrden>
    {
        public void Configure(EntityTypeBuilder<CotizacionOrden> e)
        {
            e.ToTable("CotizacionesOrden", t =>
            {
                t.HasTrigger("TR_CotizacionesOrden_Inmutable");
                t.HasCheckConstraint("CK_Cotizacion_Tipo", "[TipoContenido] IN ('application/pdf', 'image/jpeg', 'image/png')");
                t.HasCheckConstraint("CK_Cotizacion_Tamano", "[Tamano] BETWEEN 1 AND 5242880");
            });
            e.Property(c => c.NombreArchivo).HasColumnType("varchar(40)");
            e.HasIndex(c => c.NombreArchivo).IsUnique();
            e.Property(c => c.TipoContenido).HasColumnType("varchar(20)");
            e.Property(c => c.HashSha256).HasColumnType("char(64)");

            // Una orden tiene a lo sumo una cotización
            e.HasOne(c => c.Orden).WithOne(o => o.Cotizacion)
                .HasForeignKey<CotizacionOrden>(c => c.Num_Control).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(c => c.Num_Control).IsUnique();

            e.HasOne(c => c.Usuario).WithMany().HasForeignKey(c => c.UsuarioId).OnDelete(DeleteBehavior.Restrict);
        }
    }
}
