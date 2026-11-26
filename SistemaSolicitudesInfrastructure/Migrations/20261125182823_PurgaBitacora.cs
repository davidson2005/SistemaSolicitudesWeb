using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SistemaSolicitudesInfrastructure.Migrations
{
    /// <inheritdoc />
    public partial class PurgaBitacora : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // La purga borra por fecha: sin este índice recorrería toda la tabla con la tabla bloqueada.
            // Crear el índice bloquea las escrituras de Bitacora mientras se construye (sin ONLINE en Standard): con la tabla
            // pequeña es instantáneo; si ya tuviera mucho volumen, aplicarla en una ventana de mantenimiento
            migrationBuilder.CreateIndex(
                name: "IX_Bitacora_Fecha",
                table: "Bitacora",
                column: "Fecha");

            // La bitácora es inmutable (TR_Bitacora_Inmutable). La única forma de borrarla es este procedimiento, que solo
            // quita lo de más de 2 años, vuelve a activar el trigger y deja una constancia permanente en PurgasBitacora
            // (quién, cuándo, cuántos, de qué fechas y por qué; también cuando la purga corre y no había nada que borrar).
            // Un fallo (timeout, deadlock) o un rechazo de las validaciones revierte todo y NO deja constancia en la base:
            // solo queda el log de la app.
            // WITH EXECUTE AS OWNER hace que el DISABLE TRIGGER lo ejecute el dueño del esquema: la cuenta de la API solo
            // necesita GRANT EXECUTE ON dbo.usp_PurgarBitacora. El script docs/permisos-cuenta-api.sql la deja sin ALTER, UPDATE
            // ni DELETE sobre Bitacora y sin INSERT, UPDATE ni DELETE sobre PurgasBitacora (quien tenga ALTER puede quitar los
            // triggers y quien pueda insertar podría fabricar constancias).
            // El procedimiento comprueba que @UsuarioId sea un SUPER_ADMIN activo, así que no depende del rol que traiga el
            // token; pero NO verifica quién lo llama: eso lo limita el GRANT EXECUTE.
            // La primera purga puede ser grande: toma el bloqueo de la tabla hasta el COMMIT (las escrituras esperan) y guarda
            // en tempdb una fila por registro borrado. Correrla en una ventana de mantenimiento.
            // PurgasBitacora no está en el modelo de EF: la lee quien audita, con SQL.
            // Todo va dentro de EXEC(N'...') para que funcione también en un script idempotente y para que los acentos no se pierdan
            migrationBuilder.Sql(@"EXEC(N'CREATE TABLE PurgasBitacora (
    Id int IDENTITY(1,1) NOT NULL CONSTRAINT PK_PurgasBitacora PRIMARY KEY,
    Fecha datetime2 NOT NULL,
    UsuarioId int NOT NULL CONSTRAINT FK_PurgasBitacora_Usuarios FOREIGN KEY REFERENCES Usuarios(Id),
    Corte datetime2 NOT NULL,
    Desde datetime2 NULL,
    Hasta datetime2 NULL,
    Filas int NOT NULL CONSTRAINT CK_PurgasBitacora_Filas CHECK (Filas >= 0),
    Motivo nvarchar(300) NOT NULL,
    CONSTRAINT CK_PurgasBitacora_Rango CHECK (Filas = 0 OR (Desde IS NOT NULL AND Hasta IS NOT NULL))
)')");

            migrationBuilder.Sql(@"EXEC(N'CREATE TRIGGER TR_PurgasBitacora_Inmutable ON PurgasBitacora INSTEAD OF UPDATE, DELETE AS
BEGIN
    THROW 50014, N''La constancia de una purga de la bitácora no se puede modificar ni borrar.'', 1;
END')");

            // shortcut: el corte usa la hora de SQL Server y Bitacora.Fecha la fija la API con su propia hora local; si el
            // servidor de la API y el de SQL estuvieran en zonas distintas, el corte se correría unas horas. Si se separan,
            // pasar la fecha desde la API
            // @Motivo es nvarchar(4000) a propósito: con nvarchar(300) SQL Server cortaría el texto en silencio antes de poder validarlo
            migrationBuilder.Sql(@"EXEC(N'CREATE PROCEDURE dbo.usp_PurgarBitacora @UsuarioId int, @Motivo nvarchar(4000)
WITH EXECUTE AS OWNER AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    DECLARE @Texto nvarchar(4000) = TRIM(CHAR(32) + CHAR(9) + CHAR(10) + CHAR(13) FROM @Motivo);
    IF @Texto IS NULL OR LEN(@Texto) = 0
        THROW 50015, N''Escribe el motivo de la purga.'', 1;
    IF LEN(@Texto) > 300
        THROW 50018, N''El motivo no puede pasar de 300 caracteres.'', 1;
    IF NOT EXISTS (SELECT 1 FROM Usuarios u JOIN Roles r ON r.Id = u.RolId
                   WHERE u.Id = @UsuarioId AND u.activo = 1 AND r.RolNombre = N''SUPER_ADMIN'')
        THROW 50017, N''Solo un administrador activo puede purgar la bitácora.'', 1;

    DECLARE @Corte datetime2 = DATEADD(YEAR, -2, SYSDATETIME());
    DECLARE @Filas int = 0, @Desde datetime2 = NULL, @Hasta datetime2 = NULL;
    DECLARE @Borradas TABLE (Fecha datetime2 NOT NULL);

    -- El DDL es transaccional: si algo falla antes del COMMIT, el trigger vuelve a quedar activo
    BEGIN TRAN;
    IF EXISTS (SELECT 1 FROM Bitacora WHERE Fecha < @Corte)
    BEGIN
        DISABLE TRIGGER TR_Bitacora_Inmutable ON Bitacora;
        DELETE FROM Bitacora OUTPUT deleted.Fecha INTO @Borradas WHERE Fecha < @Corte;
        ENABLE TRIGGER TR_Bitacora_Inmutable ON Bitacora;
        -- Se cuenta lo realmente borrado: si otra purga se adelantó mientras esperaba el bloqueo, esto da 0
        SELECT @Filas = COUNT(*), @Desde = MIN(Fecha), @Hasta = MAX(Fecha) FROM @Borradas;
    END
    INSERT INTO PurgasBitacora (Fecha, UsuarioId, Corte, Desde, Hasta, Filas, Motivo)
    VALUES (SYSDATETIME(), @UsuarioId, @Corte, @Desde, @Hasta, @Filas, @Texto);
    COMMIT;

    SELECT @Filas AS Value;
END')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Revertir borraría las constancias de purga, que son evidencia de auditoría: no se permite si ya hay alguna
            migrationBuilder.Sql("IF EXISTS (SELECT 1 FROM PurgasBitacora) THROW 50016, N'No se puede revertir: ya hay constancias de purga de la bitácora.', 1;");
            migrationBuilder.Sql("DROP PROCEDURE IF EXISTS dbo.usp_PurgarBitacora");
            migrationBuilder.Sql("DROP TRIGGER IF EXISTS TR_PurgasBitacora_Inmutable");
            migrationBuilder.Sql("DROP TABLE IF EXISTS PurgasBitacora");

            migrationBuilder.DropIndex(
                name: "IX_Bitacora_Fecha",
                table: "Bitacora");
        }
    }
}
