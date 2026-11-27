using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SistemaSolicitudesInfrastructure.Migrations
{
    /// <inheritdoc />
    public partial class InventarioPrestamosYContrasenaTemporal : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropPrimaryKey(
                name: "PK_OrdenHerramientas",
                table: "OrdenHerramientas");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Herramienta_NumeroSerie",
                table: "Herramientas");

            migrationBuilder.AlterColumn<string>(
                name: "Apellido",
                table: "Usuarios",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)");

            migrationBuilder.AddColumn<DateTime>(
                name: "ContrasenaCambiadaEn",
                table: "Usuarios",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "DebeCambiarContrasena",
                table: "Usuarios",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "Id",
                table: "OrdenHerramientas",
                type: "int",
                nullable: false,
                defaultValue: 0)
                .Annotation("SqlServer:Identity", "1, 1");

            migrationBuilder.AddColumn<DateTime>(
                name: "FechaCobro",
                table: "OrdenHerramientas",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "MontoCobrado",
                table: "OrdenHerramientas",
                type: "decimal(10,2)",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "ValorReposicionAlPerder",
                table: "OrdenHerramientas",
                type: "decimal(10,2)",
                nullable: true);

            migrationBuilder.AddColumn<byte[]>(
                name: "Version",
                table: "OrdenHerramientas",
                type: "rowversion",
                rowVersion: true,
                nullable: false,
                defaultValue: new byte[0]);

            migrationBuilder.AddColumn<byte[]>(
                name: "Version",
                table: "Materiales",
                type: "rowversion",
                rowVersion: true,
                nullable: false,
                defaultValue: new byte[0]);

            migrationBuilder.AddColumn<decimal>(
                name: "ValorReposicion",
                table: "Herramientas",
                type: "decimal(10,2)",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<byte[]>(
                name: "Version",
                table: "Herramientas",
                type: "rowversion",
                rowVersion: true,
                nullable: false,
                defaultValue: new byte[0]);

            migrationBuilder.AddPrimaryKey(
                name: "PK_OrdenHerramientas",
                table: "OrdenHerramientas",
                column: "Id");

            migrationBuilder.CreateIndex(
                name: "IX_OrdenHerramientas_Num_Control_Cod_Herramientas",
                table: "OrdenHerramientas",
                columns: new[] { "Num_Control", "Cod_Herramientas" });

            migrationBuilder.AddCheckConstraint(
                name: "CK_OrdenHerramienta_Cantidad",
                table: "OrdenHerramientas",
                sql: "[Cantidad_Utilizada] > 0");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Herramienta_Cantidad",
                table: "Herramientas",
                sql: "[Cantidad] >= 0");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Herramienta_NumeroSerie",
                table: "Herramientas",
                sql: "[Numero_Serie] IS NULL OR [Cantidad] <= 1");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Herramienta_ValorReposicion",
                table: "Herramientas",
                sql: "[ValorReposicion] >= 0");

            // Catálogos del SRS (RF-005): condición Buena, Regular o Dañada; estado Activa, En reparación o Dada de baja. Las bases que ya
            // tenían los nombres de los datos de ejemplo (Bueno, Dañado, Disponible, En Mantenimiento, Baja) los renombran sin perder las
            // herramientas que los usan; lo que falte se agrega. Los demás valores (Excelente, En Uso) quedan como están. Solo la herramienta
            // Activa se presta
            migrationBuilder.Sql(@"
UPDATE CondicionesHerramienta SET Nombre = 'Buena' WHERE Nombre = 'Bueno' AND NOT EXISTS (SELECT 1 FROM CondicionesHerramienta WHERE Nombre = 'Buena');
UPDATE CondicionesHerramienta SET Nombre = N'Dañada' WHERE Nombre = N'Dañado' AND NOT EXISTS (SELECT 1 FROM CondicionesHerramienta WHERE Nombre = N'Dañada');
INSERT INTO CondicionesHerramienta (Nombre) SELECT v.Nombre FROM (VALUES ('Buena'), ('Regular'), (N'Dañada')) AS v (Nombre)
    WHERE NOT EXISTS (SELECT 1 FROM CondicionesHerramienta c WHERE c.Nombre = v.Nombre);
UPDATE EstadosHerramienta SET Nombre = 'Activa' WHERE Nombre = 'Disponible' AND NOT EXISTS (SELECT 1 FROM EstadosHerramienta WHERE Nombre = 'Activa');
UPDATE EstadosHerramienta SET Nombre = N'En reparación' WHERE Nombre = 'En Mantenimiento' AND NOT EXISTS (SELECT 1 FROM EstadosHerramienta WHERE Nombre = N'En reparación');
UPDATE EstadosHerramienta SET Nombre = 'Dada de baja' WHERE Nombre = 'Baja' AND NOT EXISTS (SELECT 1 FROM EstadosHerramienta WHERE Nombre = 'Dada de baja');
INSERT INTO EstadosHerramienta (Nombre) SELECT v.Nombre FROM (VALUES ('Activa'), (N'En reparación'), ('Dada de baja')) AS v (Nombre)
    WHERE NOT EXISTS (SELECT 1 FROM EstadosHerramienta e WHERE e.Nombre = v.Nombre);");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Volver a la llave compuesta (orden, herramienta) solo funciona si no hay dos préstamos de la misma herramienta en una orden
            // (ahora se permiten, p. ej. una petición rechazada y otra nueva): hay que depurarlos antes de revertir
            migrationBuilder.DropPrimaryKey(
                name: "PK_OrdenHerramientas",
                table: "OrdenHerramientas");

            migrationBuilder.DropIndex(
                name: "IX_OrdenHerramientas_Num_Control_Cod_Herramientas",
                table: "OrdenHerramientas");

            migrationBuilder.DropCheckConstraint(
                name: "CK_OrdenHerramienta_Cantidad",
                table: "OrdenHerramientas");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Herramienta_Cantidad",
                table: "Herramientas");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Herramienta_NumeroSerie",
                table: "Herramientas");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Herramienta_ValorReposicion",
                table: "Herramientas");

            migrationBuilder.DropColumn(
                name: "ContrasenaCambiadaEn",
                table: "Usuarios");

            migrationBuilder.DropColumn(
                name: "DebeCambiarContrasena",
                table: "Usuarios");

            migrationBuilder.DropColumn(
                name: "Id",
                table: "OrdenHerramientas");

            migrationBuilder.DropColumn(
                name: "FechaCobro",
                table: "OrdenHerramientas");

            migrationBuilder.DropColumn(
                name: "MontoCobrado",
                table: "OrdenHerramientas");

            migrationBuilder.DropColumn(
                name: "ValorReposicionAlPerder",
                table: "OrdenHerramientas");

            migrationBuilder.DropColumn(
                name: "Version",
                table: "OrdenHerramientas");

            migrationBuilder.DropColumn(
                name: "Version",
                table: "Materiales");

            migrationBuilder.DropColumn(
                name: "ValorReposicion",
                table: "Herramientas");

            migrationBuilder.DropColumn(
                name: "Version",
                table: "Herramientas");

            migrationBuilder.AlterColumn<string>(
                name: "Apellido",
                table: "Usuarios",
                type: "nvarchar(max)",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(50)",
                oldMaxLength: 50);

            migrationBuilder.AddPrimaryKey(
                name: "PK_OrdenHerramientas",
                table: "OrdenHerramientas",
                columns: new[] { "Num_Control", "Cod_Herramientas" });

            migrationBuilder.AddCheckConstraint(
                name: "CK_Herramienta_NumeroSerie",
                table: "Herramientas",
                sql: "[Numero_Serie] IS NULL OR [Cantidad] = 1");
        }
    }
}
