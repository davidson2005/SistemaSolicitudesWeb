using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SistemaSolicitudesInfrastructure.Migrations
{
    /// <inheritdoc />
    public partial class NormalizarOrdenesYHerramientas : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // El área de la orden pasa a leerse por la solicitud: si alguna orden tiene otra área, se pararía aquí en vez de perderla
            migrationBuilder.Sql(@"
IF EXISTS (SELECT 1 FROM OrdenesDeTrabajo o JOIN Solicitudes s ON s.Folio = o.Folio_Solicitud WHERE o.AreaId <> s.AreaID_Solicitante)
    THROW 50001, 'Hay órdenes con un área distinta a la de su solicitud. Corrígelas antes de quitar OrdenesDeTrabajo.AreaId.', 1;");

            migrationBuilder.DropForeignKey(
                name: "FK_OrdenesDeTrabajo_Areas_AreaId",
                table: "OrdenesDeTrabajo");

            migrationBuilder.DropIndex(
                name: "IX_OrdenesDeTrabajo_AreaId",
                table: "OrdenesDeTrabajo");

            migrationBuilder.DropColumn(
                name: "AreaId",
                table: "OrdenesDeTrabajo");

            migrationBuilder.AlterColumn<string>(
                name: "Numero_Serie",
                table: "Herramientas",
                type: "nvarchar(20)",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(20)");

            // Los vacíos eran el "sin serie" de antes. Si queda una herramienta con serie y Cantidad distinta de 1,
            // el CHECK falla a propósito: se corrige a mano en vez de borrar el serie en silencio
            migrationBuilder.Sql("UPDATE Herramientas SET Numero_Serie = NULL WHERE LTRIM(RTRIM(Numero_Serie)) = ''");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Herramienta_NumeroSerie",
                table: "Herramientas",
                sql: "[Numero_Serie] IS NULL OR [Cantidad] = 1");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Herramienta_NumeroSerie",
                table: "Herramientas");

            // Se crea nullable, se rellena con el área de la solicitud y luego se vuelve obligatoria
            migrationBuilder.AddColumn<int>(
                name: "AreaId",
                table: "OrdenesDeTrabajo",
                type: "int",
                nullable: true);

            migrationBuilder.Sql(@"
UPDATE o SET o.AreaId = s.AreaID_Solicitante
FROM OrdenesDeTrabajo o JOIN Solicitudes s ON s.Folio = o.Folio_Solicitud");

            migrationBuilder.AlterColumn<int>(
                name: "AreaId",
                table: "OrdenesDeTrabajo",
                type: "int",
                nullable: false,
                oldClrType: typeof(int),
                oldType: "int",
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "Numero_Serie",
                table: "Herramientas",
                type: "nvarchar(20)",
                nullable: false,
                defaultValue: "",
                oldClrType: typeof(string),
                oldType: "nvarchar(20)",
                oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_OrdenesDeTrabajo_AreaId",
                table: "OrdenesDeTrabajo",
                column: "AreaId");

            migrationBuilder.AddForeignKey(
                name: "FK_OrdenesDeTrabajo_Areas_AreaId",
                table: "OrdenesDeTrabajo",
                column: "AreaId",
                principalTable: "Areas",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }
    }
}
