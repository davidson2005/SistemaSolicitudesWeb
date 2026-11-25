using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SistemaSolicitudesInfrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AutorizacionDeGastos : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "MontoAutorizado",
                table: "OrdenesDeTrabajo",
                type: "decimal(18,2)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Partida",
                table: "OrdenesDeTrabajo",
                type: "nvarchar(5)",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "CotizacionesOrden",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Num_Control = table.Column<int>(type: "int", nullable: false),
                    UsuarioId = table.Column<int>(type: "int", nullable: false),
                    NombreArchivo = table.Column<string>(type: "varchar(40)", nullable: false),
                    TipoContenido = table.Column<string>(type: "varchar(20)", nullable: false),
                    Tamano = table.Column<int>(type: "int", nullable: false),
                    HashSha256 = table.Column<string>(type: "char(64)", nullable: false),
                    Fecha = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CotizacionesOrden", x => x.Id);
                    table.CheckConstraint("CK_Cotizacion_Tamano", "[Tamano] BETWEEN 1 AND 5242880");
                    table.CheckConstraint("CK_Cotizacion_Tipo", "[TipoContenido] IN ('application/pdf', 'image/jpeg', 'image/png')");
                    table.ForeignKey(
                        name: "FK_CotizacionesOrden_OrdenesDeTrabajo_Num_Control",
                        column: x => x.Num_Control,
                        principalTable: "OrdenesDeTrabajo",
                        principalColumn: "Num_control",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CotizacionesOrden_Usuarios_UsuarioId",
                        column: x => x.UsuarioId,
                        principalTable: "Usuarios",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "DecisionesAutorizacion",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Num_Control = table.Column<int>(type: "int", nullable: false),
                    Paso = table.Column<string>(type: "nvarchar(20)", nullable: false),
                    Resolucion = table.Column<string>(type: "nvarchar(20)", nullable: false),
                    UsuarioId = table.Column<int>(type: "int", nullable: false),
                    Fecha = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Motivo = table.Column<string>(type: "nvarchar(500)", nullable: true),
                    Partida = table.Column<string>(type: "nvarchar(5)", nullable: true),
                    MontoAutorizado = table.Column<decimal>(type: "decimal(18,2)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DecisionesAutorizacion", x => x.Id);
                    table.CheckConstraint("CK_Decision_Monto", "[MontoAutorizado] IS NULL OR [MontoAutorizado] > 0");
                    table.CheckConstraint("CK_Decision_Partida", "[Partida] IS NULL OR [Partida] LIKE '[0-9][0-9][0-9][0-9][0-9]'");
                    table.ForeignKey(
                        name: "FK_DecisionesAutorizacion_OrdenesDeTrabajo_Num_Control",
                        column: x => x.Num_Control,
                        principalTable: "OrdenesDeTrabajo",
                        principalColumn: "Num_control",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DecisionesAutorizacion_Usuarios_UsuarioId",
                        column: x => x.UsuarioId,
                        principalTable: "Usuarios",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.AddCheckConstraint(
                name: "CK_Orden_MontoAutorizado",
                table: "OrdenesDeTrabajo",
                sql: "[MontoAutorizado] IS NULL OR [MontoAutorizado] > 0");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Orden_Partida",
                table: "OrdenesDeTrabajo",
                sql: "[Partida] IS NULL OR [Partida] LIKE '[0-9][0-9][0-9][0-9][0-9]'");

            migrationBuilder.CreateIndex(
                name: "IX_CotizacionesOrden_NombreArchivo",
                table: "CotizacionesOrden",
                column: "NombreArchivo",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CotizacionesOrden_Num_Control",
                table: "CotizacionesOrden",
                column: "Num_Control",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CotizacionesOrden_UsuarioId",
                table: "CotizacionesOrden",
                column: "UsuarioId");

            migrationBuilder.CreateIndex(
                name: "IX_DecisionesAutorizacion_Num_Control",
                table: "DecisionesAutorizacion",
                column: "Num_Control");

            migrationBuilder.CreateIndex(
                name: "IX_DecisionesAutorizacion_UsuarioId",
                table: "DecisionesAutorizacion",
                column: "UsuarioId");

            // Evidencia de auditoría del gasto: solo se inserta. La purga de la bitácora no toca estas tablas
            migrationBuilder.Sql(@"EXEC(N'CREATE TRIGGER TR_DecisionesAutorizacion_Inmutable ON DecisionesAutorizacion INSTEAD OF UPDATE, DELETE AS
BEGIN
    THROW 50020, N''Las decisiones de autorización son evidencia de auditoría: no se pueden modificar ni borrar.'', 1;
END')");
            migrationBuilder.Sql(@"EXEC(N'CREATE TRIGGER TR_CotizacionesOrden_Inmutable ON CotizacionesOrden INSTEAD OF UPDATE, DELETE AS
BEGIN
    THROW 50021, N''Las cotizaciones son evidencia de auditoría: no se pueden reemplazar ni borrar.'', 1;
END')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Revertir borraría evidencia de auditoría del gasto: no se permite si ya hay decisiones o cotizaciones
            migrationBuilder.Sql("IF EXISTS (SELECT 1 FROM DecisionesAutorizacion) OR EXISTS (SELECT 1 FROM CotizacionesOrden) THROW 50022, N'No se puede revertir: ya hay decisiones de autorización o cotizaciones con evidencia de auditoría.', 1;");
            migrationBuilder.Sql("DROP TRIGGER IF EXISTS TR_CotizacionesOrden_Inmutable");
            migrationBuilder.Sql("DROP TRIGGER IF EXISTS TR_DecisionesAutorizacion_Inmutable");

            migrationBuilder.DropTable(
                name: "CotizacionesOrden");

            migrationBuilder.DropTable(
                name: "DecisionesAutorizacion");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Orden_MontoAutorizado",
                table: "OrdenesDeTrabajo");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Orden_Partida",
                table: "OrdenesDeTrabajo");

            migrationBuilder.DropColumn(
                name: "MontoAutorizado",
                table: "OrdenesDeTrabajo");

            migrationBuilder.DropColumn(
                name: "Partida",
                table: "OrdenesDeTrabajo");
        }
    }
}
