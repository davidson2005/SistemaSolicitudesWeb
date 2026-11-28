using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SistemaSolicitudesInfrastructure.Migrations
{
    /// <inheritdoc />
    public partial class RecuperacionPersistente : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "EnviadoEn",
                table: "RestablecimientosContrasena",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "IntentosDeEnvio",
                table: "RestablecimientosContrasena",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<byte[]>(
                name: "Nonce",
                table: "RestablecimientosContrasena",
                type: "varbinary(32)",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_RestablecimientosContrasena_EnviadoEn_VenceEn",
                table: "RestablecimientosContrasena",
                columns: new[] { "EnviadoEn", "VenceEn" });

            // Las peticiones de recuperación anteriores a esta migración no tienen Nonce (el correo ya salió por la vía anterior): se dan por enviadas
            migrationBuilder.Sql("UPDATE RestablecimientosContrasena SET EnviadoEn = CreadoEn WHERE Nonce IS NULL AND EnviadoEn IS NULL;");

            // Las pérdidas y los cobros anteriores al valor guardado en el momento de la pérdida congelan hoy el valor de reposición de su herramienta
            // (lo que se cobraría hoy), para que un cambio de precio posterior no mueva lo que se cobra. Si la herramienta aún no tiene valor (0),
            // se deja vacío y el cobro pide capturarlo
            migrationBuilder.Sql(@"UPDATE oh SET ValorReposicionAlPerder = h.ValorReposicion
FROM OrdenHerramientas oh JOIN Herramientas h ON h.Cod_Herramientas = oh.Cod_Herramientas
WHERE oh.Estado IN ('Perdida', 'Cobrada') AND oh.ValorReposicionAlPerder IS NULL AND h.ValorReposicion > 0;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_RestablecimientosContrasena_EnviadoEn_VenceEn",
                table: "RestablecimientosContrasena");

            migrationBuilder.DropColumn(
                name: "EnviadoEn",
                table: "RestablecimientosContrasena");

            migrationBuilder.DropColumn(
                name: "IntentosDeEnvio",
                table: "RestablecimientosContrasena");

            migrationBuilder.DropColumn(
                name: "Nonce",
                table: "RestablecimientosContrasena");
        }
    }
}
