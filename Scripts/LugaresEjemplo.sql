/* ==================================================================
   LUGARES DE EJEMPLO - SistemaSolicitudes
   Aulas, laboratorios y talleres de los tres edificios de Scripts\DatosPrueba.sql, para la lista
   "Aula, laboratorio o lugar" de "Nueva solicitud". Son ejemplos: los reales se dan de alta en
   api/CatalogosAdmin/lugares.
   Requisitos: la migración "LugaresPorEdificio" aplicada.
   Se puede correr varias veces: solo agrega los que falten. Un edificio que no se encuentre se salta.
   Guardar con BOM UTF-8: sin él, sqlcmd lee los acentos como ANSI.
   ===================================================================== */
USE [SistemaSolicitudes]; -- Reemplaza por el nombre de tu BD
GO

SET XACT_ABORT ON;
SET NOCOUNT ON;

BEGIN TRANSACTION;

DECLARE @EdificioAId INT = (SELECT TOP 1 Id FROM [dbo].[Edificios] WHERE Nombre LIKE N'%Dirección%' ORDER BY Id);
DECLARE @EdificioBId INT = (SELECT TOP 1 Id FROM [dbo].[Edificios] WHERE Nombre LIKE N'%Cómputo%' ORDER BY Id);
DECLARE @EdificioCId INT = (SELECT TOP 1 Id FROM [dbo].[Edificios] WHERE Nombre LIKE N'%Talleres%' ORDER BY Id);

DECLARE @Lugares TABLE (EdificioId INT NULL, Nombre NVARCHAR(100) NOT NULL);
INSERT INTO @Lugares (EdificioId, Nombre)
VALUES
    (@EdificioAId, N'Dirección'),
    (@EdificioAId, N'Sala de juntas'),
    (@EdificioAId, N'Recursos Humanos'),
    (@EdificioAId, N'Servicios Escolares'),
    (@EdificioBId, N'Laboratorio de Redes'),
    (@EdificioBId, N'Centro de Cómputo 1'),
    (@EdificioBId, N'Centro de Cómputo 2'),
    (@EdificioBId, N'Aula B-101'),
    (@EdificioBId, N'Aula B-102'),
    (@EdificioCId, N'Taller de Electrónica'),
    (@EdificioCId, N'Taller de Máquinas y Herramientas'),
    (@EdificioCId, N'Almacén de talleres'),
    (@EdificioCId, N'Aula C-101');

INSERT INTO [dbo].[Lugares] ([Nombre], [EdificioId], [Activo])
SELECT l.Nombre, l.EdificioId, 1
FROM @Lugares l
WHERE l.EdificioId IS NOT NULL
  AND NOT EXISTS (SELECT 1 FROM [dbo].[Lugares] x WHERE x.EdificioId = l.EdificioId AND x.Nombre = l.Nombre);

PRINT CONCAT(N'Lugares agregados: ', @@ROWCOUNT);

COMMIT TRANSACTION;
GO
