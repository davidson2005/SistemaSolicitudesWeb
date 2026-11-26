using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SistemaSolicitudesInfrastructure.Migrations
{
    /// <inheritdoc />
    public partial class QuitarFechaTerminoSolicitud : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("UPDATE Solicitudes SET Estado = 'Aceptada' WHERE Estado IN ('EnProceso', 'Completada')");
            migrationBuilder.DropColumn(
                name: "FechaCompletado",
                table: "Solicitudes");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "FechaCompletado",
                table: "Solicitudes",
                type: "datetime2",
                nullable: true);
        }
    }
}
