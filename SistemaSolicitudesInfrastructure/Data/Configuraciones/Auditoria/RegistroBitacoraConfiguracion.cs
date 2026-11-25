using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SistemaSolicitudesCore.Entidades.Auditoria;

namespace SistemaSolicitudesInfrastructure.Data.Configuraciones.Auditoria
{
    public class RegistroBitacoraConfiguracion : IEntityTypeConfiguration<RegistroBitacora>
    {
        public void Configure(EntityTypeBuilder<RegistroBitacora> e)
        {
            // La bitácora es la base de la auditoría: un trigger INSTEAD OF (ver la migración BitacoraInmutable) impide modificar
            // o borrar sus filas aunque alguien lo intente fuera de la aplicación. HasTrigger evita la cláusula OUTPUT en los INSERT,
            // que SQL Server no permite con triggers. Una cuenta con ALTER o CONTROL puede quitar el trigger y TRUNCATE no lo dispara:
            // la cuenta de la API no debe ser db_owner
            e.ToTable("Bitacora", t => t.HasTrigger("TR_Bitacora_Inmutable"));
            e.Property(r => r.Entidad).HasColumnType("varchar(20)");
            e.Property(r => r.Clave).HasColumnType("varchar(20)");
            e.Property(r => r.Accion).HasColumnType("nvarchar(40)");
            e.Property(r => r.Detalle).HasColumnType("nvarchar(500)");

            // Para sacar el historial de una solicitud u orden
            e.HasIndex(r => new { r.Entidad, r.Clave });

            // Para que la purga (que borra por fecha) no recorra toda la tabla con la tabla bloqueada
            e.HasIndex(r => r.Fecha);

            // Quien hizo la acción no se puede borrar: el historial se perdería
            e.HasOne(r => r.Usuario).WithMany().HasForeignKey(r => r.UsuarioId).OnDelete(DeleteBehavior.Restrict);
        }
    }
}
