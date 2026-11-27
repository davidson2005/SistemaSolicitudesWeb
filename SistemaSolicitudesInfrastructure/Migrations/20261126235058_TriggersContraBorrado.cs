using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SistemaSolicitudesInfrastructure.Migrations
{
    /// <inheritdoc />
    public partial class TriggersContraBorrado : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // RNF-010: la eliminación física de solicitudes, órdenes, préstamos y movimientos de inventario la impide la propia base de datos,
            // aunque alguien lo intente fuera de la aplicación. Son triggers AFTER (no INSTEAD OF) porque las tablas tienen llaves foráneas con
            // borrado en cascada, y SQL Server no permite triggers INSTEAD OF DELETE en ese caso. Un trigger se dispara aunque la sentencia no toque filas: sin filas no hacen nada; con filas deshacen la transacción y lanzan el error
            migrationBuilder.Sql(@"EXEC(N'CREATE TRIGGER TR_Solicitudes_NoBorrar ON Solicitudes AFTER DELETE AS
BEGIN
    IF NOT EXISTS (SELECT 1 FROM deleted) RETURN;
    IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
    THROW 50030, N''Las solicitudes son evidencia de auditoría: no se pueden borrar, solo cambian de estado.'', 1;
END')");
            migrationBuilder.Sql(@"EXEC(N'CREATE TRIGGER TR_OrdenesDeTrabajo_NoBorrar ON OrdenesDeTrabajo AFTER DELETE AS
BEGIN
    IF NOT EXISTS (SELECT 1 FROM deleted) RETURN;
    IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
    THROW 50031, N''Las órdenes de trabajo son evidencia de auditoría: no se pueden borrar, solo se cancelan.'', 1;
END')");
            migrationBuilder.Sql(@"EXEC(N'CREATE TRIGGER TR_OrdenHerramientas_NoBorrar ON OrdenHerramientas AFTER DELETE AS
BEGIN
    IF NOT EXISTS (SELECT 1 FROM deleted) RETURN;
    IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
    THROW 50032, N''Los préstamos de herramienta son evidencia de auditoría: no se pueden borrar.'', 1;
END')");
            migrationBuilder.Sql(@"EXEC(N'CREATE TRIGGER TR_MovimientosInventario_Inmutable ON MovimientosInventario AFTER UPDATE, DELETE AS
BEGIN
    IF NOT EXISTS (SELECT 1 FROM deleted) RETURN;
    IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
    THROW 50033, N''Los movimientos de inventario son evidencia de auditoría: no se pueden modificar ni borrar.'', 1;
END')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP TRIGGER IF EXISTS TR_MovimientosInventario_Inmutable");
            migrationBuilder.Sql("DROP TRIGGER IF EXISTS TR_OrdenHerramientas_NoBorrar");
            migrationBuilder.Sql("DROP TRIGGER IF EXISTS TR_OrdenesDeTrabajo_NoBorrar");
            migrationBuilder.Sql("DROP TRIGGER IF EXISTS TR_Solicitudes_NoBorrar");
        }
    }
}
