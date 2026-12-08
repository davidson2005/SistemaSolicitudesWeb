-- Permisos de la cuenta SQL con la que corre la API (plantilla: cámbiala por el usuario real de la base y revísala antes
-- de correrla en producción). Objetivo: que la API pueda trabajar, pero que el trigger de la bitácora no se pueda quitar
-- ni saltar desde ella, y que la única forma de borrar bitácora sea el procedimiento de purga.
--
-- Lo que NO resuelve: quien sea db_owner o sysadmin puede quitar los triggers o hacer TRUNCATE. Esta cuenta NO debe serlo.
-- Los DENY ganan a los permisos que le dé un rol, así que sirven aunque la cuenta pertenezca a db_datawriter.

DECLARE @Cuenta sysname = N'CUENTA_DE_LA_API';   -- <- cambiar: usuario de la base de datos SistemaSolicitudes
DECLARE @q nvarchar(300) = QUOTENAME(@Cuenta);   -- EXEC() no admite llamar funciones dentro de la expresión

-- 1. Lo único que puede hacer con la purga: ejecutarla. El procedimiento corre con permisos del dueño (EXECUTE AS OWNER).
EXEC(N'GRANT EXECUTE ON OBJECT::dbo.usp_PurgarBitacora TO ' + @q);

-- 2. La bitácora solo se inserta: ni modificar, ni borrar, ni quitar sus triggers.
EXEC(N'DENY UPDATE, DELETE, ALTER ON OBJECT::dbo.Bitacora TO ' + @q);

-- 3. Las constancias de purga las escribe solo el procedimiento: la API puede leerlas, no crearlas ni tocarlas.
EXEC(N'DENY INSERT, UPDATE, DELETE, ALTER ON OBJECT::dbo.PurgasBitacora TO ' + @q);

-- 4. Dictámenes, fotos de evidencia, decisiones de autorización y cotizaciones: solo se insertan (sus triggers ya impiden UPDATE y DELETE; esto impide quitarlos).
EXEC(N'DENY UPDATE, DELETE, ALTER ON OBJECT::dbo.Dictamenes TO ' + @q);
EXEC(N'DENY UPDATE, DELETE, ALTER ON OBJECT::dbo.EvidenciasDictamen TO ' + @q);
-- Decisiones de autorización del gasto y cotizaciones: lo mismo (evidencia de auditoría; la purga de la bitácora no las toca).
EXEC(N'DENY UPDATE, DELETE, ALTER ON OBJECT::dbo.DecisionesAutorizacion TO ' + @q);
EXEC(N'DENY UPDATE, DELETE, ALTER ON OBJECT::dbo.CotizacionesOrden TO ' + @q);
-- Compras recibidas y sus partidas: evidencia de inventario (sus triggers ya impiden UPDATE y DELETE; esto impide quitarlos).
EXEC(N'DENY UPDATE, DELETE, ALTER ON OBJECT::dbo.Compras TO ' + @q);
EXEC(N'DENY UPDATE, DELETE, ALTER ON OBJECT::dbo.CompraPartidas TO ' + @q);

-- Verificación: debe dar 1 en las dos primeras columnas (ejecutar la purga e insertar bitácora) y 0 en el resto.
DECLARE @literal nvarchar(300) = N'''' + REPLACE(@Cuenta, N'''', N'''''') + N'''';
EXEC(N'EXECUTE AS USER = ' + @literal + N';
SELECT
    HAS_PERMS_BY_NAME(N''dbo.usp_PurgarBitacora'', N''OBJECT'', N''EXECUTE'') AS PuedeEjecutarLaPurga,
    HAS_PERMS_BY_NAME(N''dbo.Bitacora'', N''OBJECT'', N''INSERT'')           AS PuedeInsertarBitacora_debeSer1,
    HAS_PERMS_BY_NAME(N''dbo.Bitacora'', N''OBJECT'', N''DELETE'')           AS PuedeBorrarBitacora,
    HAS_PERMS_BY_NAME(N''dbo.Bitacora'', N''OBJECT'', N''ALTER'')            AS PuedeAlterarBitacora,
    HAS_PERMS_BY_NAME(N''dbo.PurgasBitacora'', N''OBJECT'', N''INSERT'')     AS PuedeInsertarConstancias,
    HAS_PERMS_BY_NAME(N''dbo.PurgasBitacora'', N''OBJECT'', N''DELETE'')     AS PuedeBorrarConstancias;
REVERT;');
