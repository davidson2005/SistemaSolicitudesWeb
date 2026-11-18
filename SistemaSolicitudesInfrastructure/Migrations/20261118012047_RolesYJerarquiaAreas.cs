using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace SistemaSolicitudesInfrastructure.Migrations
{
    /// <inheritdoc />
    public partial class RolesYJerarquiaAreas : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "AreaPadreId",
                table: "Areas",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "JefeId",
                table: "Areas",
                type: "int",
                nullable: true);

            migrationBuilder.UpdateData(
                table: "Roles",
                keyColumn: "Id",
                keyValue: 1,
                column: "RolNombre",
                value: "SUPER_ADMIN");

            migrationBuilder.UpdateData(
                table: "Roles",
                keyColumn: "Id",
                keyValue: 2,
                column: "RolNombre",
                value: "TECNICO");

            migrationBuilder.UpdateData(
                table: "Roles",
                keyColumn: "Id",
                keyValue: 3,
                column: "RolNombre",
                value: "JEFE_EJECUTOR");

            migrationBuilder.UpdateData(
                table: "Roles",
                keyColumn: "Id",
                keyValue: 4,
                column: "RolNombre",
                value: "SOLICITANTE");

            migrationBuilder.InsertData(
                table: "Roles",
                columns: new[] { "Id", "RolNombre" },
                values: new object[,]
                {
                    { 5, "JEFE_AREA_SOLICITANTE" },
                    { 6, "JEFE_OFICINA" },
                    { 7, "SUBDIR_ADMIN" },
                    { 8, "FINANZAS" }
                });

            migrationBuilder.CreateIndex(
                name: "IX_Areas_AreaPadreId",
                table: "Areas",
                column: "AreaPadreId");

            migrationBuilder.CreateIndex(
                name: "IX_Areas_JefeId",
                table: "Areas",
                column: "JefeId");

            migrationBuilder.AddForeignKey(
                name: "FK_Areas_Areas_AreaPadreId",
                table: "Areas",
                column: "AreaPadreId",
                principalTable: "Areas",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Areas_Usuarios_JefeId",
                table: "Areas",
                column: "JefeId",
                principalTable: "Usuarios",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Areas_Areas_AreaPadreId",
                table: "Areas");

            migrationBuilder.DropForeignKey(
                name: "FK_Areas_Usuarios_JefeId",
                table: "Areas");

            migrationBuilder.DropIndex(
                name: "IX_Areas_AreaPadreId",
                table: "Areas");

            migrationBuilder.DropIndex(
                name: "IX_Areas_JefeId",
                table: "Areas");

            // Rol → Usuarios es cascada: sin esto, borrar los roles 5 a 8 borraría a sus usuarios.
            // Quienes los tengan pasan al rol 4 (el SOLICITANTE de antes)
            migrationBuilder.Sql("UPDATE Usuarios SET RolId = 4 WHERE RolId IN (5, 6, 7, 8)");

            migrationBuilder.DeleteData(
                table: "Roles",
                keyColumn: "Id",
                keyValue: 5);

            migrationBuilder.DeleteData(
                table: "Roles",
                keyColumn: "Id",
                keyValue: 6);

            migrationBuilder.DeleteData(
                table: "Roles",
                keyColumn: "Id",
                keyValue: 7);

            migrationBuilder.DeleteData(
                table: "Roles",
                keyColumn: "Id",
                keyValue: 8);

            migrationBuilder.DropColumn(
                name: "AreaPadreId",
                table: "Areas");

            migrationBuilder.DropColumn(
                name: "JefeId",
                table: "Areas");

            migrationBuilder.UpdateData(
                table: "Roles",
                keyColumn: "Id",
                keyValue: 1,
                column: "RolNombre",
                value: "Administrador");

            migrationBuilder.UpdateData(
                table: "Roles",
                keyColumn: "Id",
                keyValue: 2,
                column: "RolNombre",
                value: "Tecnico");

            migrationBuilder.UpdateData(
                table: "Roles",
                keyColumn: "Id",
                keyValue: 3,
                column: "RolNombre",
                value: "Encargado");

            migrationBuilder.UpdateData(
                table: "Roles",
                keyColumn: "Id",
                keyValue: 4,
                column: "RolNombre",
                value: "Solicitante");
        }
    }
}
