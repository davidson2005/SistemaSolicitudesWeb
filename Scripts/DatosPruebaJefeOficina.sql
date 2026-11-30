/* ==================================================================
   DATOS DE PRUEBA - Jefe de oficina (para probar "Asignar técnico", "Mi equipo" y "Terminadas")
   Requisitos: haber corrido DatosPrueba.sql. Es idempotente: se puede correr más de una vez.
   Crea un jefe de oficina de prueba en el área de los técnicos de prueba. Las órdenes por asignar se crean con la API (aceptar una
   solicitud y generar su orden interna sin técnico).
   La contraseña de prueba va en texto plano: la API la convierte a hash al arrancar (igual que en DatosPrueba.sql).
   ===================================================================== */
USE [SistemaSolicitudes]; -- Reemplaza por el nombre de tu BD
GO

SET XACT_ABORT ON;
SET NOCOUNT ON;

DECLARE @RolJefeOficinaId INT = (SELECT Id FROM [dbo].[Roles] WHERE RolNombre = 'JEFE_OFICINA');
DECLARE @AreaId           INT = (SELECT AreaId FROM [dbo].[Usuarios] WHERE Correo = 'tecnico.perez@sistemas.edu.mx');

IF @RolJefeOficinaId IS NULL OR @AreaId IS NULL
    THROW 50001, 'Faltan el rol JEFE_OFICINA o el usuario tecnico.perez@sistemas.edu.mx. Corre DatosPrueba.sql primero.', 1;

IF NOT EXISTS (SELECT 1 FROM [dbo].[Usuarios] WHERE Correo = 'jefe.oficina@sistemas.edu.mx')
    INSERT INTO [dbo].[Usuarios] ([Nombre], [Apellido], [Correo], [Contrasena], [activo], [FechaCreacion], [RolId], [AreaId], [DebeCambiarContrasena])
    VALUES (N'Hugo', N'Rangel', 'jefe.oficina@sistemas.edu.mx', 'Oficina123*', 1, GETDATE(), @RolJefeOficinaId, @AreaId, 0);

SELECT u.Correo, r.RolNombre AS Rol, a.Nombre AS Area
FROM [dbo].[Usuarios] u
JOIN [dbo].[Roles] r ON r.Id = u.RolId
LEFT JOIN [dbo].[Areas] a ON a.Id = u.AreaId
WHERE u.Correo = 'jefe.oficina@sistemas.edu.mx';
GO
