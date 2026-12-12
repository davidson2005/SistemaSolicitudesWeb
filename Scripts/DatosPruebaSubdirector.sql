/* ==================================================================
   DATOS DE PRUEBA - Subdirector administrativo (para probar "Por dar visto bueno" e "Historial")
   Requisitos: la base con sus migraciones (el rol SUBDIR_ADMIN lo siembra la migración RolesYJerarquiaAreas).
   Es idempotente: se puede correr más de una vez. Solo crea el usuario: las pantallas usan datos de ejemplo
   mientras no se conecten a la API, así que no hace falta ninguna orden.
   La contraseña de prueba va en texto plano: la API la convierte a hash al arrancar (igual que en DatosPrueba.sql).
   ===================================================================== */
USE [SistemaSolicitudes]; -- Reemplaza por el nombre de tu BD
GO

SET XACT_ABORT ON;
SET NOCOUNT ON;

DECLARE @RolSubdirId INT = (SELECT Id FROM [dbo].[Roles] WHERE RolNombre = 'SUBDIR_ADMIN');

IF @RolSubdirId IS NULL
    THROW 50001, 'Falta el rol SUBDIR_ADMIN. Aplica las migraciones de la base primero.', 1;

-- Sin área: el subdirector no pertenece a un área que pida trabajos
IF NOT EXISTS (SELECT 1 FROM [dbo].[Usuarios] WHERE Correo = 'subdirector@sistemas.edu.mx')
    INSERT INTO [dbo].[Usuarios] ([Nombre], [Apellido], [Correo], [Contrasena], [activo], [FechaCreacion], [RolId], [AreaId], [DebeCambiarContrasena])
    VALUES (N'Rosa', N'Medina', 'subdirector@sistemas.edu.mx', 'Subdir123*', 1, GETDATE(), @RolSubdirId, NULL, 0);

SELECT u.Correo, r.RolNombre AS Rol, u.AreaId
FROM [dbo].[Usuarios] u
JOIN [dbo].[Roles] r ON r.Id = u.RolId
WHERE u.Correo = 'subdirector@sistemas.edu.mx';
GO
