using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SistemaSolicitudesInfrastructure.Migrations
{
    /// <inheritdoc />
    public partial class InventarioMovimientosYCodigoMaterial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Codigo",
                table: "Materiales",
                type: "varchar(20)",
                nullable: false,
                defaultValue: "");

            migrationBuilder.CreateTable(
                name: "MovimientosInventario",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    MaterialId = table.Column<int>(type: "int", nullable: true),
                    Cod_Herramientas = table.Column<int>(type: "int", nullable: true),
                    Tipo = table.Column<string>(type: "nvarchar(10)", nullable: false),
                    Cantidad = table.Column<int>(type: "int", nullable: false),
                    Fecha = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UsuarioId = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MovimientosInventario", x => x.Id);
                    table.CheckConstraint("CK_MovimientoInventario_Articulo", "([MaterialId] IS NULL AND [Cod_Herramientas] IS NOT NULL) OR ([MaterialId] IS NOT NULL AND [Cod_Herramientas] IS NULL)");
                    table.CheckConstraint("CK_MovimientoInventario_Cantidad", "[Cantidad] > 0");
                    table.ForeignKey(
                        name: "FK_MovimientosInventario_Herramientas_Cod_Herramientas",
                        column: x => x.Cod_Herramientas,
                        principalTable: "Herramientas",
                        principalColumn: "Cod_Herramientas",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MovimientosInventario_Materiales_MaterialId",
                        column: x => x.MaterialId,
                        principalTable: "Materiales",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MovimientosInventario_Usuarios_UsuarioId",
                        column: x => x.UsuarioId,
                        principalTable: "Usuarios",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            // Los materiales que ya existen reciben un código provisional para no chocar con el índice único
            migrationBuilder.Sql("UPDATE Materiales SET Codigo = CONCAT('MAT-', FORMAT(Id, '000')) WHERE Codigo = ''");

            migrationBuilder.CreateIndex(
                name: "IX_Materiales_Codigo",
                table: "Materiales",
                column: "Codigo",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MovimientosInventario_Cod_Herramientas",
                table: "MovimientosInventario",
                column: "Cod_Herramientas");

            migrationBuilder.CreateIndex(
                name: "IX_MovimientosInventario_MaterialId",
                table: "MovimientosInventario",
                column: "MaterialId");

            migrationBuilder.CreateIndex(
                name: "IX_MovimientosInventario_UsuarioId",
                table: "MovimientosInventario",
                column: "UsuarioId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "MovimientosInventario");

            migrationBuilder.DropIndex(
                name: "IX_Materiales_Codigo",
                table: "Materiales");

            migrationBuilder.DropColumn(
                name: "Codigo",
                table: "Materiales");
        }
    }
}
