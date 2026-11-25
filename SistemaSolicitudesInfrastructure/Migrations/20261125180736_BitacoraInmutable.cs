using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SistemaSolicitudesInfrastructure.Migrations
{
    /// <inheritdoc />
    public partial class BitacoraInmutable : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // La bitácora es la base del reporte de auditoría: la base de datos misma impide modificar o borrar sus filas,
            // aunque alguien lo intente fuera de la aplicación. Una cuenta con ALTER o CONTROL puede quitar el trigger y
            // TRUNCATE no lo dispara: la cuenta de la API no debe ser db_owner.
            // Va dentro de EXEC(N'...') para que funcione también en un script idempotente y para que los acentos no se pierdan.
            // (Esta migración también refleja el token de concurrencia de Material.CantidadDisponible, que no cambia la base)
            migrationBuilder.Sql(@"EXEC(N'CREATE TRIGGER TR_Bitacora_Inmutable ON Bitacora INSTEAD OF UPDATE, DELETE AS
BEGIN
    THROW 50013, N''La bitácora es evidencia de auditoría: no se puede modificar ni borrar.'', 1;
END')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP TRIGGER IF EXISTS TR_Bitacora_Inmutable");
        }
    }
}
