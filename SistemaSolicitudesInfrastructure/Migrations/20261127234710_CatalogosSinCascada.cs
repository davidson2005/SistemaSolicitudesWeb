using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SistemaSolicitudesInfrastructure.Migrations
{
    /// <inheritdoc />
    public partial class CatalogosSinCascada : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Herramientas_CondicionesHerramienta_CondicionId",
                table: "Herramientas");

            migrationBuilder.DropForeignKey(
                name: "FK_Herramientas_EstadosHerramienta_EstadoActualId",
                table: "Herramientas");

            migrationBuilder.DropForeignKey(
                name: "FK_OrdenesDeTrabajo_TiposDeServicio_TipoServicioId",
                table: "OrdenesDeTrabajo");

            migrationBuilder.AddForeignKey(
                name: "FK_Herramientas_CondicionesHerramienta_CondicionId",
                table: "Herramientas",
                column: "CondicionId",
                principalTable: "CondicionesHerramienta",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Herramientas_EstadosHerramienta_EstadoActualId",
                table: "Herramientas",
                column: "EstadoActualId",
                principalTable: "EstadosHerramienta",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_OrdenesDeTrabajo_TiposDeServicio_TipoServicioId",
                table: "OrdenesDeTrabajo",
                column: "TipoServicioId",
                principalTable: "TiposDeServicio",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Herramientas_CondicionesHerramienta_CondicionId",
                table: "Herramientas");

            migrationBuilder.DropForeignKey(
                name: "FK_Herramientas_EstadosHerramienta_EstadoActualId",
                table: "Herramientas");

            migrationBuilder.DropForeignKey(
                name: "FK_OrdenesDeTrabajo_TiposDeServicio_TipoServicioId",
                table: "OrdenesDeTrabajo");

            migrationBuilder.AddForeignKey(
                name: "FK_Herramientas_CondicionesHerramienta_CondicionId",
                table: "Herramientas",
                column: "CondicionId",
                principalTable: "CondicionesHerramienta",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_Herramientas_EstadosHerramienta_EstadoActualId",
                table: "Herramientas",
                column: "EstadoActualId",
                principalTable: "EstadosHerramienta",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_OrdenesDeTrabajo_TiposDeServicio_TipoServicioId",
                table: "OrdenesDeTrabajo",
                column: "TipoServicioId",
                principalTable: "TiposDeServicio",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }
    }
}
