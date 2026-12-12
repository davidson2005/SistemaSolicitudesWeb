/* ==================================================================
   DATOS DE PRUEBA - Jefe de área (para probar las pantallas "Por aprobar" e "Historial")
   Requisitos: haber corrido DatosPrueba.sql. Es idempotente: se puede correr más de una vez.
   Crea un jefe de área de prueba y lo pone como jefe del área de agarcia@sistemas.edu.mx, de modo que lo que ella cree
   desde "Nueva solicitud" quede "Por aprobar" y le llegue a este jefe.
   La contraseña de prueba va en texto plano: la API la convierte a hash al arrancar (igual que en DatosPrueba.sql).
   ===================================================================== */
USE [SistemaSolicitudes]; -- Reemplaza por el nombre de tu BD
GO

SET XACT_ABORT ON;
SET NOCOUNT ON;

DECLARE @RolJefeAreaId INT = (SELECT Id FROM [dbo].[Roles] WHERE RolNombre = 'JEFE_AREA_SOLICITANTE');
DECLARE @AreaId        INT = (SELECT AreaId FROM [dbo].[Usuarios] WHERE Correo = 'agarcia@sistemas.edu.mx');

IF @RolJefeAreaId IS NULL OR @AreaId IS NULL
    THROW 50001, 'Faltan el rol JEFE_AREA_SOLICITANTE o el usuario agarcia@sistemas.edu.mx. Corre DatosPrueba.sql primero.', 1;

IF NOT EXISTS (SELECT 1 FROM [dbo].[Usuarios] WHERE Correo = 'jefe.area@sistemas.edu.mx')
    INSERT INTO [dbo].[Usuarios] ([Nombre], [Apellido], [Correo], [Contrasena], [activo], [FechaCreacion], [RolId], [AreaId], [DebeCambiarContrasena])
    VALUES (N'Ricardo', N'Salas', 'jefe.area@sistemas.edu.mx', 'Jefe123*', 1, GETDATE(), @RolJefeAreaId, @AreaId, 0);

-- Jefe del área solo si todavía no tiene otro
UPDATE [dbo].[Areas]
SET JefeId = (SELECT Id FROM [dbo].[Usuarios] WHERE Correo = 'jefe.area@sistemas.edu.mx')
WHERE Id = @AreaId AND JefeId IS NULL;

SELECT a.Nombre AS Area, u.Correo AS Jefe
FROM [dbo].[Areas] a JOIN [dbo].[Usuarios] u ON u.Id = a.JefeId
WHERE a.Id = @AreaId;
GO
