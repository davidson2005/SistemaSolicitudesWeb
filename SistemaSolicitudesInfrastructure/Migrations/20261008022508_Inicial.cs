using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace SistemaSolicitudesInfrastructure.Migrations
{
    /// <inheritdoc />
    public partial class Inicial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "CondicionesHerramienta",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Nombre = table.Column<string>(type: "varchar(20)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CondicionesHerramienta", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Edificios",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Nombre = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    Ubicacion = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Descripcion = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Edificios", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "EstadosHerramienta",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Nombre = table.Column<string>(type: "varchar(20)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EstadosHerramienta", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Materiales",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Nombre = table.Column<string>(type: "varchar(50)", nullable: false),
                    UnidadMedida = table.Column<string>(type: "varchar(20)", nullable: false),
                    CantidadDisponible = table.Column<int>(type: "int", nullable: false),
                    CantidadMinima = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Materiales", x => x.Id);
                    table.CheckConstraint("CK_Material_CantidadDisponible", "[CantidadDisponible] >= 0");
                    table.CheckConstraint("CK_Material_CantidadMinima", "[CantidadMinima] >= 0");
                });

            migrationBuilder.CreateTable(
                name: "Roles",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    RolNombre = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Roles", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "TiposDeServicio",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Nombre = table.Column<string>(type: "varchar(50)", nullable: false),
                    Activo = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TiposDeServicio", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Areas",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Nombre = table.Column<string>(type: "varchar(50)", nullable: false),
                    EdificioId = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Areas", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Areas_Edificios_EdificioId",
                        column: x => x.EdificioId,
                        principalTable: "Edificios",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "Herramientas",
                columns: table => new
                {
                    Cod_Herramientas = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Nombre_Herramientas = table.Column<string>(type: "varchar(20)", nullable: false),
                    Cantidad = table.Column<int>(type: "int", nullable: false),
                    CondicionId = table.Column<int>(type: "int", nullable: false),
                    EstadoActualId = table.Column<int>(type: "int", nullable: false),
                    AreaId = table.Column<int>(type: "int", nullable: true),
                    Numero_Serie = table.Column<string>(type: "nvarchar(20)", nullable: false),
                    Fecha_Adquisicion = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Marca = table.Column<string>(type: "varchar(20)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Herramientas", x => x.Cod_Herramientas);
                    table.ForeignKey(
                        name: "FK_Herramientas_Areas_AreaId",
                        column: x => x.AreaId,
                        principalTable: "Areas",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_Herramientas_CondicionesHerramienta_CondicionId",
                        column: x => x.CondicionId,
                        principalTable: "CondicionesHerramienta",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_Herramientas_EstadosHerramienta_EstadoActualId",
                        column: x => x.EstadoActualId,
                        principalTable: "EstadosHerramienta",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Usuarios",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Nombre = table.Column<string>(type: "nvarchar(25)", maxLength: 25, nullable: false),
                    Apellido = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Correo = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    Contrasena = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: false),
                    activo = table.Column<bool>(type: "bit", nullable: false),
                    FechaCreacion = table.Column<DateTime>(type: "datetime2", nullable: false),
                    RolId = table.Column<int>(type: "int", nullable: false),
                    AreaId = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Usuarios", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Usuarios_Areas_AreaId",
                        column: x => x.AreaId,
                        principalTable: "Areas",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_Usuarios_Roles_RolId",
                        column: x => x.RolId,
                        principalTable: "Roles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Solicitudes",
                columns: table => new
                {
                    Folio = table.Column<string>(type: "nvarchar(10)", nullable: false),
                    Descripcion_Servicio = table.Column<string>(type: "nvarchar(50)", nullable: false),
                    AreaID_Solicitante = table.Column<int>(type: "int", nullable: false),
                    UsuarioId_Solicitante = table.Column<int>(type: "int", nullable: false),
                    Fecha_Elaboracion = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Estado = table.Column<string>(type: "nvarchar(20)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Solicitudes", x => x.Folio);
                    table.ForeignKey(
                        name: "FK_Solicitudes_Areas_AreaID_Solicitante",
                        column: x => x.AreaID_Solicitante,
                        principalTable: "Areas",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_Solicitudes_Usuarios_UsuarioId_Solicitante",
                        column: x => x.UsuarioId_Solicitante,
                        principalTable: "Usuarios",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "OrdenesDeTrabajo",
                columns: table => new
                {
                    Num_control = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Folio_Solicitud = table.Column<string>(type: "nvarchar(10)", nullable: false),
                    TipoServicioId = table.Column<int>(type: "int", nullable: false),
                    AreaId = table.Column<int>(type: "int", nullable: false),
                    TecnicoIdAsignado = table.Column<int>(type: "int", nullable: true),
                    FechaRealizacion = table.Column<DateTime>(type: "datetime2", nullable: false),
                    TrabajoARealizar = table.Column<string>(type: "nvarchar(200)", nullable: false),
                    TrabajoRealizado = table.Column<string>(type: "nvarchar(200)", nullable: true),
                    Ejecucion = table.Column<string>(type: "nvarchar(10)", nullable: false),
                    ProveedorExterno = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    AprobadoPorId = table.Column<int>(type: "int", nullable: true),
                    FechaAprobacion = table.Column<DateTime>(type: "datetime2", nullable: true),
                    FechaVerificacion = table.Column<DateTime>(type: "datetime2", nullable: true),
                    UsuarioId_Verificador = table.Column<int>(type: "int", nullable: true),
                    TipoGestion = table.Column<string>(type: "nvarchar(20)", nullable: false),
                    Estado = table.Column<string>(type: "nvarchar(25)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OrdenesDeTrabajo", x => x.Num_control);
                    table.ForeignKey(
                        name: "FK_OrdenesDeTrabajo_Areas_AreaId",
                        column: x => x.AreaId,
                        principalTable: "Areas",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_OrdenesDeTrabajo_Solicitudes_Folio_Solicitud",
                        column: x => x.Folio_Solicitud,
                        principalTable: "Solicitudes",
                        principalColumn: "Folio",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_OrdenesDeTrabajo_TiposDeServicio_TipoServicioId",
                        column: x => x.TipoServicioId,
                        principalTable: "TiposDeServicio",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_OrdenesDeTrabajo_Usuarios_AprobadoPorId",
                        column: x => x.AprobadoPorId,
                        principalTable: "Usuarios",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_OrdenesDeTrabajo_Usuarios_TecnicoIdAsignado",
                        column: x => x.TecnicoIdAsignado,
                        principalTable: "Usuarios",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_OrdenesDeTrabajo_Usuarios_UsuarioId_Verificador",
                        column: x => x.UsuarioId_Verificador,
                        principalTable: "Usuarios",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "OrdenHerramientas",
                columns: table => new
                {
                    Num_Control = table.Column<int>(type: "int", nullable: false),
                    Cod_Herramientas = table.Column<int>(type: "int", nullable: false),
                    Cantidad_Utilizada = table.Column<int>(type: "int", nullable: false),
                    TecnicoId = table.Column<int>(type: "int", nullable: false),
                    FechaPrestamo = table.Column<DateTime>(type: "datetime2", nullable: false),
                    FechaDevolucion = table.Column<DateTime>(type: "datetime2", nullable: true),
                    Estado = table.Column<string>(type: "nvarchar(20)", nullable: false),
                    Observaciones = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OrdenHerramientas", x => new { x.Num_Control, x.Cod_Herramientas });
                    table.ForeignKey(
                        name: "FK_OrdenHerramientas_Herramientas_Cod_Herramientas",
                        column: x => x.Cod_Herramientas,
                        principalTable: "Herramientas",
                        principalColumn: "Cod_Herramientas",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_OrdenHerramientas_OrdenesDeTrabajo_Num_Control",
                        column: x => x.Num_Control,
                        principalTable: "OrdenesDeTrabajo",
                        principalColumn: "Num_control",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_OrdenHerramientas_Usuarios_TecnicoId",
                        column: x => x.TecnicoId,
                        principalTable: "Usuarios",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "OrdenMateriales",
                columns: table => new
                {
                    Num_Control = table.Column<int>(type: "int", nullable: false),
                    MaterialId = table.Column<int>(type: "int", nullable: false),
                    Cantidad_Utilizada = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OrdenMateriales", x => new { x.Num_Control, x.MaterialId });
                    table.ForeignKey(
                        name: "FK_OrdenMateriales_Materiales_MaterialId",
                        column: x => x.MaterialId,
                        principalTable: "Materiales",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_OrdenMateriales_OrdenesDeTrabajo_Num_Control",
                        column: x => x.Num_Control,
                        principalTable: "OrdenesDeTrabajo",
                        principalColumn: "Num_control",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.InsertData(
                table: "Roles",
                columns: new[] { "Id", "RolNombre" },
                values: new object[,]
                {
                    { 1, "Administrador" },
                    { 2, "Tecnico" },
                    { 3, "Encargado" },
                    { 4, "Solicitante" }
                });

            migrationBuilder.CreateIndex(
                name: "IX_Areas_EdificioId",
                table: "Areas",
                column: "EdificioId");

            migrationBuilder.CreateIndex(
                name: "IX_Herramientas_AreaId",
                table: "Herramientas",
                column: "AreaId");

            migrationBuilder.CreateIndex(
                name: "IX_Herramientas_CondicionId",
                table: "Herramientas",
                column: "CondicionId");

            migrationBuilder.CreateIndex(
                name: "IX_Herramientas_EstadoActualId",
                table: "Herramientas",
                column: "EstadoActualId");

            migrationBuilder.CreateIndex(
                name: "IX_OrdenesDeTrabajo_AprobadoPorId",
                table: "OrdenesDeTrabajo",
                column: "AprobadoPorId");

            migrationBuilder.CreateIndex(
                name: "IX_OrdenesDeTrabajo_AreaId",
                table: "OrdenesDeTrabajo",
                column: "AreaId");

            migrationBuilder.CreateIndex(
                name: "IX_OrdenesDeTrabajo_Folio_Solicitud",
                table: "OrdenesDeTrabajo",
                column: "Folio_Solicitud");

            migrationBuilder.CreateIndex(
                name: "IX_OrdenesDeTrabajo_TecnicoIdAsignado",
                table: "OrdenesDeTrabajo",
                column: "TecnicoIdAsignado");

            migrationBuilder.CreateIndex(
                name: "IX_OrdenesDeTrabajo_TipoServicioId",
                table: "OrdenesDeTrabajo",
                column: "TipoServicioId");

            migrationBuilder.CreateIndex(
                name: "IX_OrdenesDeTrabajo_UsuarioId_Verificador",
                table: "OrdenesDeTrabajo",
                column: "UsuarioId_Verificador");

            migrationBuilder.CreateIndex(
                name: "IX_OrdenHerramientas_Cod_Herramientas",
                table: "OrdenHerramientas",
                column: "Cod_Herramientas");

            migrationBuilder.CreateIndex(
                name: "IX_OrdenHerramientas_TecnicoId",
                table: "OrdenHerramientas",
                column: "TecnicoId");

            migrationBuilder.CreateIndex(
                name: "IX_OrdenMateriales_MaterialId",
                table: "OrdenMateriales",
                column: "MaterialId");

            migrationBuilder.CreateIndex(
                name: "IX_Solicitudes_AreaID_Solicitante",
                table: "Solicitudes",
                column: "AreaID_Solicitante");

            migrationBuilder.CreateIndex(
                name: "IX_Solicitudes_UsuarioId_Solicitante",
                table: "Solicitudes",
                column: "UsuarioId_Solicitante");

            migrationBuilder.CreateIndex(
                name: "IX_Usuarios_AreaId",
                table: "Usuarios",
                column: "AreaId");

            migrationBuilder.CreateIndex(
                name: "IX_Usuarios_Correo",
                table: "Usuarios",
                column: "Correo",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Usuarios_RolId",
                table: "Usuarios",
                column: "RolId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "OrdenHerramientas");

            migrationBuilder.DropTable(
                name: "OrdenMateriales");

            migrationBuilder.DropTable(
                name: "Herramientas");

            migrationBuilder.DropTable(
                name: "Materiales");

            migrationBuilder.DropTable(
                name: "OrdenesDeTrabajo");

            migrationBuilder.DropTable(
                name: "CondicionesHerramienta");

            migrationBuilder.DropTable(
                name: "EstadosHerramienta");

            migrationBuilder.DropTable(
                name: "Solicitudes");

            migrationBuilder.DropTable(
                name: "TiposDeServicio");

            migrationBuilder.DropTable(
                name: "Usuarios");

            migrationBuilder.DropTable(
                name: "Areas");

            migrationBuilder.DropTable(
                name: "Roles");

            migrationBuilder.DropTable(
                name: "Edificios");
        }
    }
}
