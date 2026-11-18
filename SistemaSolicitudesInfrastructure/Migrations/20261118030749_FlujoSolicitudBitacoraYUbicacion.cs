using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SistemaSolicitudesInfrastructure.Migrations
{
    /// <inheritdoc />
    public partial class FlujoSolicitudBitacoraYUbicacion : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "EdificioId",
                table: "Solicitudes",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LugarFalla",
                table: "Solicitudes",
                type: "nvarchar(100)",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "Bitacora",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Entidad = table.Column<string>(type: "varchar(20)", nullable: false),
                    Clave = table.Column<string>(type: "varchar(20)", nullable: false),
                    Accion = table.Column<string>(type: "nvarchar(40)", nullable: false),
                    UsuarioId = table.Column<int>(type: "int", nullable: false),
                    Fecha = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Detalle = table.Column<string>(type: "nvarchar(500)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Bitacora", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Bitacora_Usuarios_UsuarioId",
                        column: x => x.UsuarioId,
                        principalTable: "Usuarios",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Solicitudes_EdificioId",
                table: "Solicitudes",
                column: "EdificioId");

            migrationBuilder.CreateIndex(
                name: "IX_Bitacora_Entidad_Clave",
                table: "Bitacora",
                columns: new[] { "Entidad", "Clave" });

            migrationBuilder.CreateIndex(
                name: "IX_Bitacora_UsuarioId",
                table: "Bitacora",
                column: "UsuarioId");

            migrationBuilder.AddForeignKey(
                name: "FK_Solicitudes_Edificios_EdificioId",
                table: "Solicitudes",
                column: "EdificioId",
                principalTable: "Edificios",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Solicitudes_Edificios_EdificioId",
                table: "Solicitudes");

            migrationBuilder.DropTable(
                name: "Bitacora");

            migrationBuilder.DropIndex(
                name: "IX_Solicitudes_EdificioId",
                table: "Solicitudes");

            migrationBuilder.DropColumn(
                name: "EdificioId",
                table: "Solicitudes");

            migrationBuilder.DropColumn(
                name: "LugarFalla",
                table: "Solicitudes");
        }
    }
}
