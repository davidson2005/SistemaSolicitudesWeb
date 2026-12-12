using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SistemaSolicitudesCore.Entidades.Inventario;

namespace SistemaSolicitudesInfrastructure.Data.Configuraciones.Inventario
{
    // Compras recibidas: evidencia de inventario (RNF-010). Los triggers INSTEAD OF impiden editarlas o borrarlas, por eso
    // todas sus llaves foráneas son Restrict: SQL Server no admite un INSTEAD OF DELETE en una tabla con borrado en cascada
    public class CompraConfiguracion : IEntityTypeConfiguration<Compra>
    {
        public void Configure(EntityTypeBuilder<Compra> e)
        {
            e.ToTable("Compras", t => t.HasTrigger("TR_Compras_Inmutable"));

            e.Property(c => c.FechaRecepcion).HasColumnType("date");
            e.Property(c => c.Proveedor).HasMaxLength(100).HasColumnType("nvarchar(100)");
            e.Property(c => c.NumeroFactura).HasMaxLength(30).HasColumnType("nvarchar(30)");
            e.Property(c => c.NumeroOrdenCompra).HasMaxLength(30).HasColumnType("nvarchar(30)");
            e.Property(c => c.Observaciones).HasMaxLength(300).HasColumnType("nvarchar(300)");

            // La misma factura del mismo proveedor no se registra dos veces (SQL Server compara sin distinguir mayúsculas)
            e.HasIndex(c => new { c.Proveedor, c.NumeroFactura }).IsUnique();

            e.HasOne(c => c.Orden).WithMany().HasForeignKey(c => c.Num_Control).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(c => c.Usuario).WithMany().HasForeignKey(c => c.UsuarioId).OnDelete(DeleteBehavior.Restrict);

            e.HasMany(c => c.Partidas).WithOne(p => p.Compra).HasForeignKey(p => p.CompraId).OnDelete(DeleteBehavior.Restrict);
        }
    }

    public class CompraPartidaConfiguracion : IEntityTypeConfiguration<CompraPartida>
    {
        public void Configure(EntityTypeBuilder<CompraPartida> e)
        {
            e.ToTable("CompraPartidas", t =>
            {
                t.HasTrigger("TR_CompraPartidas_Inmutable");
                // Exactamente uno: material o herramienta (igual que en MovimientosInventario)
                t.HasCheckConstraint("CK_CompraPartida_Articulo",
                    "([MaterialId] IS NULL AND [Cod_Herramientas] IS NOT NULL) OR ([MaterialId] IS NOT NULL AND [Cod_Herramientas] IS NULL)");
                t.HasCheckConstraint("CK_CompraPartida_Cantidad", "[Cantidad] > 0");
                t.HasCheckConstraint("CK_CompraPartida_Costo", "[CostoUnitario] IS NULL OR [CostoUnitario] > 0");
            });

            e.Property(p => p.CostoUnitario).HasColumnType("decimal(12,2)");

            e.HasOne(p => p.Material).WithMany().HasForeignKey(p => p.MaterialId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(p => p.Herramienta).WithMany().HasForeignKey(p => p.Cod_Herramientas).OnDelete(DeleteBehavior.Restrict);
        }
    }
}
