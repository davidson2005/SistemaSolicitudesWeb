using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SistemaSolicitudesInfrastructure.Migrations
{
    /// <inheritdoc />
    public partial class ComprasRecibidas : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "CompraId",
                table: "MovimientosInventario",
                type: "int",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "Compras",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    FechaRecepcion = table.Column<DateTime>(type: "date", nullable: false),
                    Proveedor = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    NumeroFactura = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    NumeroOrdenCompra = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: true),
                    Num_Control = table.Column<int>(type: "int", nullable: true),
                    Observaciones = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    UsuarioId = table.Column<int>(type: "int", nullable: false),
                    FechaRegistro = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Compras", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Compras_OrdenesDeTrabajo_Num_Control",
                        column: x => x.Num_Control,
                        principalTable: "OrdenesDeTrabajo",
                        principalColumn: "Num_control",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Compras_Usuarios_UsuarioId",
                        column: x => x.UsuarioId,
                        principalTable: "Usuarios",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CompraPartidas",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CompraId = table.Column<int>(type: "int", nullable: false),
                    MaterialId = table.Column<int>(type: "int", nullable: true),
                    Cod_Herramientas = table.Column<int>(type: "int", nullable: true),
                    Cantidad = table.Column<int>(type: "int", nullable: false),
                    CostoUnitario = table.Column<decimal>(type: "decimal(12,2)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CompraPartidas", x => x.Id);
                    table.CheckConstraint("CK_CompraPartida_Articulo", "([MaterialId] IS NULL AND [Cod_Herramientas] IS NOT NULL) OR ([MaterialId] IS NOT NULL AND [Cod_Herramientas] IS NULL)");
                    table.CheckConstraint("CK_CompraPartida_Cantidad", "[Cantidad] > 0");
                    table.CheckConstraint("CK_CompraPartida_Costo", "[CostoUnitario] IS NULL OR [CostoUnitario] > 0");
                    table.ForeignKey(
                        name: "FK_CompraPartidas_Compras_CompraId",
                        column: x => x.CompraId,
                        principalTable: "Compras",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CompraPartidas_Herramientas_Cod_Herramientas",
                        column: x => x.Cod_Herramientas,
                        principalTable: "Herramientas",
                        principalColumn: "Cod_Herramientas",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CompraPartidas_Materiales_MaterialId",
                        column: x => x.MaterialId,
                        principalTable: "Materiales",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_MovimientosInventario_CompraId",
                table: "MovimientosInventario",
                column: "CompraId");

            migrationBuilder.CreateIndex(
                name: "IX_CompraPartidas_Cod_Herramientas",
                table: "CompraPartidas",
                column: "Cod_Herramientas");

            migrationBuilder.CreateIndex(
                name: "IX_CompraPartidas_CompraId",
                table: "CompraPartidas",
                column: "CompraId");

            migrationBuilder.CreateIndex(
                name: "IX_CompraPartidas_MaterialId",
                table: "CompraPartidas",
                column: "MaterialId");

            migrationBuilder.CreateIndex(
                name: "IX_Compras_Num_Control",
                table: "Compras",
                column: "Num_Control");

            migrationBuilder.CreateIndex(
                name: "IX_Compras_Proveedor_NumeroFactura",
                table: "Compras",
                columns: new[] { "Proveedor", "NumeroFactura" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Compras_UsuarioId",
                table: "Compras",
                column: "UsuarioId");

            migrationBuilder.AddForeignKey(
                name: "FK_MovimientosInventario_Compras_CompraId",
                table: "MovimientosInventario",
                column: "CompraId",
                principalTable: "Compras",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            // Una compra y sus partidas son evidencia de inventario (RNF-010): no se modifican ni se borran, aunque alguien lo intente
            // fuera de la aplicación. INSTEAD OF porque ninguna de las dos tablas tiene llaves con borrado en cascada
            migrationBuilder.Sql(@"EXEC(N'CREATE TRIGGER TR_Compras_Inmutable ON Compras INSTEAD OF UPDATE, DELETE AS
BEGIN
    THROW 50034, N''Las compras recibidas son evidencia de inventario: no se pueden modificar ni borrar.'', 1;
END')");
            migrationBuilder.Sql(@"EXEC(N'CREATE TRIGGER TR_CompraPartidas_Inmutable ON CompraPartidas INSTEAD OF UPDATE, DELETE AS
BEGIN
    THROW 50035, N''Las partidas de una compra recibida son evidencia de inventario: no se pueden modificar ni borrar.'', 1;
END')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP TRIGGER IF EXISTS TR_CompraPartidas_Inmutable");
            migrationBuilder.Sql("DROP TRIGGER IF EXISTS TR_Compras_Inmutable");

            migrationBuilder.DropForeignKey(
                name: "FK_MovimientosInventario_Compras_CompraId",
                table: "MovimientosInventario");

            migrationBuilder.DropTable(
                name: "CompraPartidas");

            migrationBuilder.DropTable(
                name: "Compras");

            migrationBuilder.DropIndex(
                name: "IX_MovimientosInventario_CompraId",
                table: "MovimientosInventario");

            migrationBuilder.DropColumn(
                name: "CompraId",
                table: "MovimientosInventario");
        }
    }
}
