using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SistemaSolicitudesCore.Entidades.Solicitudes;

namespace SistemaSolicitudesInfrastructure.Data.Configuraciones.Solicitudes
{
    public class SolicitudConfiguracion : IEntityTypeConfiguration<Solicitud>
    {
        public void Configure(EntityTypeBuilder<Solicitud> e)
        {
            // Una solicitud no se borra (RNF-010): solo cambia de estado. TR_Solicitudes_NoBorrar lo impide en la base; HasTrigger le avisa
            // a EF que la tabla tiene triggers, para que no use la cláusula OUTPUT en sus INSERT y UPDATE
            e.ToTable(t => t.HasTrigger("TR_Solicitudes_NoBorrar"));
            e.HasKey(s => s.Folio);
            e.Property(s => s.Folio).HasColumnType("nvarchar(10)");
            e.Property(s => s.Descripcion_Servicio).HasColumnType("nvarchar(500)");
            e.Property(s => s.MotivoRechazo).HasColumnType("nvarchar(250)");
            e.Property(s => s.LugarFalla).HasColumnType("nvarchar(100)");

            // Edificio donde está la falla (un edificio con solicitudes no se puede borrar)
            e.HasOne(s => s.Edificio).WithMany().HasForeignKey(s => s.EdificioId).OnDelete(DeleteBehavior.Restrict);

            // Lugar del catálogo, si se eligió de la lista (un lugar con solicitudes no se puede borrar: se desactiva)
            e.HasOne(s => s.Lugar).WithMany().HasForeignKey(s => s.LugarId).OnDelete(DeleteBehavior.Restrict);

            // Enums guardados como texto
            e.Property(s => s.Estado)
                .HasConversion<string>()
                .HasColumnType("nvarchar(20)")
                // El UPDATE incluye "AND Estado = <el que se leyó>": dos respuestas a la vez no se pisan
                .IsConcurrencyToken();
            e.Property(s => s.Ejecucion)
                .HasConversion<string>()
                .HasColumnType("nvarchar(10)");

            // La solicitud apunta a su área, pero Area no tiene la lista de solicitudes
            e.HasOne(s => s.Area).WithMany().HasForeignKey(s => s.AreaID_Solicitante);

            // Usuario que creó la solicitud
            e.HasOne(s => s.Usuario_Solicitante)
                .WithMany(u => u.SolicitudesCreadas)
                .HasForeignKey(s => s.UsuarioId_Solicitante)
                .OnDelete(DeleteBehavior.Restrict);
        }
    }
}
