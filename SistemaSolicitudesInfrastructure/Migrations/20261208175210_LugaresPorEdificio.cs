using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SistemaSolicitudesInfrastructure.Migrations
{
    /// <inheritdoc />
    public partial class LugaresPorEdificio : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "LugarId",
                table: "Solicitudes",
                type: "int",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "Lugares",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Nombre = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    EdificioId = table.Column<int>(type: "int", nullable: false),
                    Activo = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Lugares", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Lugares_Edificios_EdificioId",
                        column: x => x.EdificioId,
                        principalTable: "Edificios",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Solicitudes_LugarId",
                table: "Solicitudes",
                column: "LugarId");

            migrationBuilder.CreateIndex(
                name: "IX_Lugares_EdificioId_Nombre",
                table: "Lugares",
                columns: new[] { "EdificioId", "Nombre" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_Solicitudes_Lugares_LugarId",
                table: "Solicitudes",
                column: "LugarId",
                principalTable: "Lugares",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Solicitudes_Lugares_LugarId",
                table: "Solicitudes");

            migrationBuilder.DropTable(
                name: "Lugares");

            migrationBuilder.DropIndex(
                name: "IX_Solicitudes_LugarId",
                table: "Solicitudes");

            migrationBuilder.DropColumn(
                name: "LugarId",
                table: "Solicitudes");
        }
    }
}
