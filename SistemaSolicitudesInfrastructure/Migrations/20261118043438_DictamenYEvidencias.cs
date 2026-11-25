using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SistemaSolicitudesInfrastructure.Migrations
{
    /// <inheritdoc />
    public partial class DictamenYEvidencias : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Autorizacion",
                table: "OrdenesDeTrabajo",
                type: "nvarchar(20)",
                nullable: false,
                defaultValue: "NoRequiere");

            migrationBuilder.AddColumn<int>(
                name: "DiasEstimados",
                table: "OrdenesDeTrabajo",
                type: "int",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "Dictamenes",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Num_Control = table.Column<int>(type: "int", nullable: false),
                    TecnicoId = table.Column<int>(type: "int", nullable: false),
                    Fecha = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Descripcion = table.Column<string>(type: "nvarchar(1000)", nullable: false),
                    RequiereCompra = table.Column<bool>(type: "bit", nullable: false),
                    CostoEstimado = table.Column<decimal>(type: "decimal(18,2)", nullable: true),
                    Refacciones = table.Column<string>(type: "nvarchar(500)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Dictamenes", x => x.Id);
                    table.CheckConstraint("CK_Dictamen_Costo", "[RequiereCompra] = 0 OR [CostoEstimado] > 0");
                    table.ForeignKey(
                        name: "FK_Dictamenes_OrdenesDeTrabajo_Num_Control",
                        column: x => x.Num_Control,
                        principalTable: "OrdenesDeTrabajo",
                        principalColumn: "Num_control",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Dictamenes_Usuarios_TecnicoId",
                        column: x => x.TecnicoId,
                        principalTable: "Usuarios",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "EvidenciasDictamen",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    DictamenId = table.Column<int>(type: "int", nullable: false),
                    NombreArchivo = table.Column<string>(type: "varchar(40)", nullable: false),
                    TipoContenido = table.Column<string>(type: "varchar(20)", nullable: false),
                    Tamano = table.Column<int>(type: "int", nullable: false),
                    HashSha256 = table.Column<string>(type: "char(64)", nullable: false),
                    Fecha = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EvidenciasDictamen", x => x.Id);
                    table.CheckConstraint("CK_Evidencia_Tamano", "[Tamano] BETWEEN 1 AND 5242880");
                    table.CheckConstraint("CK_Evidencia_Tipo", "[TipoContenido] IN ('image/jpeg', 'image/png')");
                    table.ForeignKey(
                        name: "FK_EvidenciasDictamen_Dictamenes_DictamenId",
                        column: x => x.DictamenId,
                        principalTable: "Dictamenes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            // Los dictámenes y sus fotos son evidencia de auditoría: la base de datos misma impide modificarlos o borrarlos,
            // aunque alguien con acceso a las tablas lo intente fuera de la aplicación. Una cuenta con ALTER o CONTROL puede
            // quitar los triggers y TRUNCATE no los dispara: la cuenta de la API no debe ser db_owner.
            // Cada CREATE TRIGGER va dentro de EXEC(N'...') para que funcione también en un script idempotente (donde EF lo
            // envuelve en un IF) y para que los acentos del mensaje no se pierdan
            migrationBuilder.Sql(@"EXEC(N'CREATE TRIGGER TR_Dictamenes_Inmutable ON Dictamenes INSTEAD OF UPDATE, DELETE AS
BEGIN
    THROW 50010, N''Los dictámenes son evidencia de auditoría: no se pueden modificar ni borrar.'', 1;
END')");
            migrationBuilder.Sql(@"EXEC(N'CREATE TRIGGER TR_EvidenciasDictamen_Inmutable ON EvidenciasDictamen INSTEAD OF UPDATE, DELETE AS
BEGIN
    THROW 50011, N''Las fotos de evidencia no se pueden reemplazar ni borrar.'', 1;
END')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Orden_DiasEstimados",
                table: "OrdenesDeTrabajo",
                sql: "[DiasEstimados] IS NULL OR [DiasEstimados] BETWEEN 1 AND 365");

            migrationBuilder.CreateIndex(
                name: "IX_Dictamenes_Num_Control",
                table: "Dictamenes",
                column: "Num_Control",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Dictamenes_TecnicoId",
                table: "Dictamenes",
                column: "TecnicoId");

            migrationBuilder.CreateIndex(
                name: "IX_EvidenciasDictamen_DictamenId",
                table: "EvidenciasDictamen",
                column: "DictamenId");

            migrationBuilder.CreateIndex(
                name: "IX_EvidenciasDictamen_NombreArchivo",
                table: "EvidenciasDictamen",
                column: "NombreArchivo",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Revertir borraría las tablas con toda la evidencia de auditoría: no se permite si ya hay dictámenes
            migrationBuilder.Sql("IF EXISTS (SELECT 1 FROM Dictamenes) THROW 50012, N'No se puede revertir: ya hay dictámenes con evidencia de auditoría.', 1;");
            migrationBuilder.Sql("DROP TRIGGER IF EXISTS TR_EvidenciasDictamen_Inmutable");
            migrationBuilder.Sql("DROP TRIGGER IF EXISTS TR_Dictamenes_Inmutable");

            migrationBuilder.DropTable(
                name: "EvidenciasDictamen");

            migrationBuilder.DropTable(
                name: "Dictamenes");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Orden_DiasEstimados",
                table: "OrdenesDeTrabajo");

            migrationBuilder.DropColumn(
                name: "Autorizacion",
                table: "OrdenesDeTrabajo");

            migrationBuilder.DropColumn(
                name: "DiasEstimados",
                table: "OrdenesDeTrabajo");
        }
    }
}
