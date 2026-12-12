using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SistemaSolicitudesCore.Entidades.Inventario;

namespace SistemaSolicitudesInfrastructure.Data.Configuraciones.Inventario
{
    public class MovimientoInventarioConfiguracion : IEntityTypeConfiguration<MovimientoInventario>
    {
        public void Configure(EntityTypeBuilder<MovimientoInventario> e)
        {
            e.ToTable("MovimientosInventario", t =>
            {
                // Los movimientos son evidencia de auditoría (RNF-010): solo se insertan. El trigger impide editarlos y borrarlos
                t.HasTrigger("TR_MovimientosInventario_Inmutable");
                // Exactamente uno: material o herramienta
                t.HasCheckConstraint("CK_MovimientoInventario_Articulo",
                    "([MaterialId] IS NULL AND [Cod_Herramientas] IS NOT NULL) OR ([MaterialId] IS NOT NULL AND [Cod_Herramientas] IS NULL)");
                t.HasCheckConstraint("CK_MovimientoInventario_Cantidad", "[Cantidad] > 0");
            });

            e.Property(m => m.Tipo).HasConversion<string>().HasColumnType("nvarchar(10)");

            // Restrict: la bitácora no se borra junto con el artículo ni con el usuario
            e.HasOne(m => m.Material)
                .WithMany(ma => ma.Movimientos)
                .HasForeignKey(m => m.MaterialId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne(m => m.Herramienta)
                .WithMany(h => h.Movimientos)
                .HasForeignKey(m => m.Cod_Herramientas)
                .OnDelete(DeleteBehavior.Restrict);
            // La compra de la que viene la entrada (Restrict: una compra tampoco se borra)
            e.HasOne(m => m.Compra)
                .WithMany(c => c.Movimientos)
                .HasForeignKey(m => m.CompraId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne(m => m.Usuario)
                .WithMany(u => u.MovimientosInventario)
                .HasForeignKey(m => m.UsuarioId)
                .OnDelete(DeleteBehavior.Restrict);
        }
    }
}
