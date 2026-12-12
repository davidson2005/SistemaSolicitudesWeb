using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SistemaSolicitudesCore.Entidades.Ordenes;

namespace SistemaSolicitudesInfrastructure.Data.Configuraciones.Ordenes
{
    public class OrdenDeTrabajoConfiguracion : IEntityTypeConfiguration<OrdenDeTrabajo>
    {
        public void Configure(EntityTypeBuilder<OrdenDeTrabajo> e)
        {
            e.HasKey(o => o.Num_control);
            e.Property(o => o.Folio_Solicitud).HasColumnType("nvarchar(10)");
            e.Property(o => o.TrabajoARealizar).HasColumnType("nvarchar(200)");
            e.Property(o => o.TrabajoRealizado).HasColumnType("nvarchar(1000)");
            e.Property(o => o.ContactoProveedor).HasMaxLength(100);
            e.Property(o => o.ProveedorExterno).HasMaxLength(100).HasColumnType("nvarchar(100)");

            // Enums guardados como texto
            // El técnico asignado también es token de concurrencia: cambiarlo no cambia Estado (Asignada -> Asignada), y sin
            // esto un diagnóstico iniciado por el técnico anterior podría pisar la reasignación. No cambia la base de datos
            e.Property(o => o.TecnicoIdAsignado).IsConcurrencyToken();

            // Estado es token de concurrencia (como en Solicitud): el UPDATE incluye "AND Estado = <el que se leyó>",
            // así dos cambios a la vez no se pisan. No cambia la base de datos
            e.Property(o => o.Estado).HasConversion<string>().HasColumnType("nvarchar(25)").IsConcurrencyToken();
            e.Property(o => o.TipoGestion).HasConversion<string>().HasColumnType("nvarchar(20)");
            e.Property(o => o.Ejecucion).HasConversion<string>().HasColumnType("nvarchar(10)");
            e.Property(o => o.Programa).HasConversion<string>().HasColumnType("nvarchar(20)");
            e.Property(o => o.Prioridad).HasConversion<string>().HasColumnType("nvarchar(10)");
            // Autorizacion también es token de concurrencia: dos personas que aprueban o rechazan a la vez no se pisan
            e.Property(o => o.Autorizacion).HasConversion<string>().HasColumnType("nvarchar(20)")
                .HasDefaultValue(SistemaSolicitudesCore.Entidades.Ordenes.AutorizacionOrden.NoRequiere).IsConcurrencyToken();
            e.Property(o => o.Partida).HasColumnType("nvarchar(5)");
            e.Property(o => o.MontoAutorizado).HasColumnType("decimal(18,2)");
            e.ToTable(t =>
            {
                // Una OT no se borra (RNF-010): solo se cancela. El trigger lo impide en la base
                t.HasTrigger("TR_OrdenesDeTrabajo_NoBorrar");
                t.HasCheckConstraint("CK_Orden_DiasEstimados", "[DiasEstimados] IS NULL OR [DiasEstimados] BETWEEN 1 AND 365");
                t.HasCheckConstraint("CK_Orden_Partida", "[Partida] IS NULL OR [Partida] LIKE '[0-9][0-9][0-9][0-9][0-9]'");
                t.HasCheckConstraint("CK_Orden_MontoAutorizado", "[MontoAutorizado] IS NULL OR [MontoAutorizado] > 0");
            });

            // Solicitud de origen (Restrict evita el borrado en cascada múltiple en SQL Server)
            e.HasOne(o => o.Solicitud)
                .WithMany(s => s.OrdenesDeTrabajo)
                .HasForeignKey(o => o.Folio_Solicitud)
                .OnDelete(DeleteBehavior.Restrict);

            // Un tipo de servicio en uso no se borra (antes la llave era en cascada: borrarlo habría arrastrado las órdenes)
            e.HasOne(o => o.TipoServicio)
                .WithMany(t => t.OrdenesDeTrabajo)
                .HasForeignKey(o => o.TipoServicioId)
                .OnDelete(DeleteBehavior.Restrict);

            // Usuarios relacionados con la orden
            e.HasOne(o => o.TecnicoAsignado)
                .WithMany(u => u.OrdenesComoTecnico)
                .HasForeignKey(o => o.TecnicoIdAsignado)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne(o => o.Usuario_Verificador)
                .WithMany(u => u.OrdenesComoVerificador)
                .HasForeignKey(o => o.UsuarioId_Verificador)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne(o => o.AprobadoPor)
                .WithMany(u => u.OrdenesComoAprobador)
                .HasForeignKey(o => o.AprobadoPorId)
                .OnDelete(DeleteBehavior.Restrict);
        }
    }
}
