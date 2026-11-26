using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SistemaSolicitudesInfrastructure.Migrations
{
    /// <inheritdoc />
    public partial class ProgramaYPrioridadOrden : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Prioridad",
                table: "OrdenesDeTrabajo",
                type: "nvarchar(10)",
                nullable: false,
                defaultValue: "Normal"); // las órdenes que ya existen quedan con prioridad normal

            migrationBuilder.AddColumn<string>(
                name: "Programa",
                table: "OrdenesDeTrabajo",
                type: "nvarchar(20)",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Prioridad",
                table: "OrdenesDeTrabajo");

            migrationBuilder.DropColumn(
                name: "Programa",
                table: "OrdenesDeTrabajo");
        }
    }
}
