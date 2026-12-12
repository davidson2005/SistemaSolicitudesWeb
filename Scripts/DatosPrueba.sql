/* ==================================================================
   DATOS DE PRUEBA - SistemaSolicitudes
   Requisitos: haber aplicado TODAS las migraciones (dotnet ef database update): crean las tablas,
   los roles semilla (SUPER_ADMIN, TECNICO, JEFE_EJECUTOR, SOLICITANTE y los 4 de la migración de roles)
   y la tabla Lugares de la migración "LugaresPorEdificio", que este script también llena.
   Los enums se guardan como texto, con el nombre exacto del valor.
   ===================================================================== */
USE [SistemaSolicitudes]; -- Reemplaza por el nombre de tu BD
GO

SET XACT_ABORT ON;
SET NOCOUNT ON;

BEGIN TRANSACTION;

BEGIN TRY

    -- 1. ROLES (ya existen por HasData, solo se buscan)
    DECLARE @RolAdminId       INT = (SELECT Id FROM [dbo].[Roles] WHERE RolNombre = 'SUPER_ADMIN');
    DECLARE @RolTecnicoId     INT = (SELECT Id FROM [dbo].[Roles] WHERE RolNombre = 'TECNICO');
    DECLARE @RolEncargadoId   INT = (SELECT Id FROM [dbo].[Roles] WHERE RolNombre = 'JEFE_EJECUTOR');
    DECLARE @RolSolicitanteId INT = (SELECT Id FROM [dbo].[Roles] WHERE RolNombre = 'SOLICITANTE');

    IF @RolAdminId IS NULL OR @RolTecnicoId IS NULL OR @RolEncargadoId IS NULL OR @RolSolicitanteId IS NULL
        THROW 50001, 'Faltan los roles semilla. Aplica la migración antes de correr este script.', 1;

    IF EXISTS (SELECT 1 FROM [dbo].[Usuarios] WHERE Correo = 'admin@sistemas.edu.mx')
        THROW 50002, 'Los datos de prueba ya fueron insertados.', 1;

    -- 2. EDIFICIOS
    INSERT INTO [dbo].[Edificios] ([Nombre], [Ubicacion], [Descripcion])
    VALUES 
        (N'Edificio A - Dirección', N'Campus Central Norte', N'Oficinas administrativas'),
        (N'Edificio B - Cómputo',   N'Campus Central Este',  N'Laboratorios y centro de cómputo'),
        (N'Edificio C - Talleres',  N'Campus Sur',           N'Talleres de electrónica');

    DECLARE @EdificioAId INT = (SELECT Id FROM [dbo].[Edificios] WHERE Nombre LIKE N'%Dirección%');
    DECLARE @EdificioBId INT = (SELECT Id FROM [dbo].[Edificios] WHERE Nombre LIKE N'%Cómputo%');
    DECLARE @EdificioCId INT = (SELECT Id FROM [dbo].[Edificios] WHERE Nombre LIKE N'%Talleres%');

    -- 2b. LUGARES de cada edificio (la lista "Aula, laboratorio o lugar" de Nueva solicitud; los mismos de Scripts\LugaresEjemplo.sql)
    INSERT INTO [dbo].[Lugares] ([Nombre], [EdificioId], [Activo])
    VALUES
        (N'Dirección', @EdificioAId, 1),
        (N'Sala de juntas', @EdificioAId, 1),
        (N'Recursos Humanos', @EdificioAId, 1),
        (N'Servicios Escolares', @EdificioAId, 1),
        (N'Laboratorio de Redes', @EdificioBId, 1),
        (N'Centro de Cómputo 1', @EdificioBId, 1),
        (N'Centro de Cómputo 2', @EdificioBId, 1),
        (N'Aula B-101', @EdificioBId, 1),
        (N'Aula B-102', @EdificioBId, 1),
        (N'Taller de Electrónica', @EdificioCId, 1),
        (N'Taller de Máquinas y Herramientas', @EdificioCId, 1),
        (N'Almacén de talleres', @EdificioCId, 1),
        (N'Aula C-101', @EdificioCId, 1);

    -- 3. ÁREAS
    INSERT INTO [dbo].[Areas] ([Nombre], [EdificioId])
    VALUES 
        ('Dirección General', @EdificioAId),
        ('Laboratorio de Redes', @EdificioBId),
        ('Centro de Cómputo Principal', @EdificioBId),
        ('Taller de Electrónica', @EdificioCId);

    DECLARE @AreaDireccionId INT = (SELECT Id FROM [dbo].[Areas] WHERE Nombre = 'Dirección General');
    DECLARE @AreaRedesId     INT = (SELECT Id FROM [dbo].[Areas] WHERE Nombre = 'Laboratorio de Redes');
    DECLARE @AreaComputoId   INT = (SELECT Id FROM [dbo].[Areas] WHERE Nombre = 'Centro de Cómputo Principal');
    DECLARE @AreaTallerId    INT = (SELECT Id FROM [dbo].[Areas] WHERE Nombre = 'Taller de Electrónica');

    -- 4. TIPOS DE SERVICIO
    INSERT INTO [dbo].[TiposDeServicio] ([Nombre], [Activo])
    VALUES 
        ('Mantenimiento Correctivo', 1),
        ('Mantenimiento Preventivo', 1),
        ('Instalación de Red / Hardware', 1);

    DECLARE @TipoCorrectivoId  INT = (SELECT Id FROM [dbo].[TiposDeServicio] WHERE Nombre = 'Mantenimiento Correctivo');
    DECLARE @TipoPreventivoId  INT = (SELECT Id FROM [dbo].[TiposDeServicio] WHERE Nombre = 'Mantenimiento Preventivo');
    DECLARE @TipoInstalacionId INT = (SELECT Id FROM [dbo].[TiposDeServicio] WHERE Nombre LIKE 'Instalación%');

    -- 5. CATÁLOGOS DE HERRAMIENTA
    -- Los valores del SRS (RF-005). La migración InventarioPrestamosYContrasenaTemporal ya los crea; aquí solo se agrega lo que falte
    INSERT INTO [dbo].[CondicionesHerramienta] ([Nombre])
    SELECT v.Nombre FROM (VALUES ('Buena'), ('Regular'), (N'Dañada')) AS v (Nombre)
    WHERE NOT EXISTS (SELECT 1 FROM [dbo].[CondicionesHerramienta] c WHERE c.Nombre = v.Nombre);

    INSERT INTO [dbo].[EstadosHerramienta] ([Nombre])
    SELECT v.Nombre FROM (VALUES ('Activa'), (N'En reparación'), ('Dada de baja')) AS v (Nombre)
    WHERE NOT EXISTS (SELECT 1 FROM [dbo].[EstadosHerramienta] e WHERE e.Nombre = v.Nombre);

    DECLARE @CondExcelenteId    INT = (SELECT Id FROM [dbo].[CondicionesHerramienta] WHERE Nombre = 'Buena');
    DECLARE @CondBuenaId        INT = (SELECT Id FROM [dbo].[CondicionesHerramienta] WHERE Nombre = 'Buena');
    DECLARE @CondRegularId      INT = (SELECT Id FROM [dbo].[CondicionesHerramienta] WHERE Nombre = 'Regular');
    DECLARE @EstadoDisponibleId INT = (SELECT Id FROM [dbo].[EstadosHerramienta] WHERE Nombre = 'Activa');

    -- 6. USUARIOS (contraseñas de prueba en texto plano: la API las convierte a hash al arrancar)
    INSERT INTO [dbo].[Usuarios] ([Nombre], [Apellido], [Correo], [Contrasena], [activo], [FechaCreacion], [RolId], [AreaId])
    VALUES 
        (N'Carlos',  N'Mendoza',   'admin@sistemas.edu.mx',          'Admin123*', 1, GETDATE(), @RolAdminId,       @AreaDireccionId),
        (N'Laura',   N'Ríos',      'encargado@sistemas.edu.mx',      'Enc123*',   1, GETDATE(), @RolEncargadoId,   @AreaComputoId),
        (N'Roberto', N'Pérez',     'tecnico.perez@sistemas.edu.mx',  'Tec123*',   1, GETDATE(), @RolTecnicoId,     @AreaTallerId),
        (N'Miguel',  N'Torres',    'tecnico.torres@sistemas.edu.mx', 'Tec123*',   1, GETDATE(), @RolTecnicoId,     @AreaTallerId),
        (N'Ana',     N'García',    'agarcia@sistemas.edu.mx',        'User123*',  1, GETDATE(), @RolSolicitanteId, @AreaRedesId),
        (N'Luis',    N'Hernández', 'lhernandez@sistemas.edu.mx',     'User123*',  1, GETDATE(), @RolSolicitanteId, @AreaComputoId);

    DECLARE @UsuarioAdminId     INT = (SELECT Id FROM [dbo].[Usuarios] WHERE Correo = 'admin@sistemas.edu.mx');
    DECLARE @UsuarioEncargadoId INT = (SELECT Id FROM [dbo].[Usuarios] WHERE Correo = 'encargado@sistemas.edu.mx');
    DECLARE @TecnicoPerezId     INT = (SELECT Id FROM [dbo].[Usuarios] WHERE Correo = 'tecnico.perez@sistemas.edu.mx');
    DECLARE @TecnicoTorresId    INT = (SELECT Id FROM [dbo].[Usuarios] WHERE Correo = 'tecnico.torres@sistemas.edu.mx');
    DECLARE @SolicitanteAnaId   INT = (SELECT Id FROM [dbo].[Usuarios] WHERE Correo = 'agarcia@sistemas.edu.mx');
    DECLARE @SolicitanteLuisId  INT = (SELECT Id FROM [dbo].[Usuarios] WHERE Correo = 'lhernandez@sistemas.edu.mx');

    -- 7. HERRAMIENTAS (Nombre_Herramientas es varchar(20))
    INSERT INTO [dbo].[Herramientas] 
        ([Nombre_Herramientas], [Cantidad], [Numero_Serie], [Marca], [ValorReposicion], [Fecha_Adquisicion], [CondicionId], [EstadoActualId], [AreaId])
    VALUES
        -- Numero_Serie solo se permite con Cantidad = 1 (CK_Herramienta_NumeroSerie); aquí hay varias piezas, así que va en NULL
        ('Ponchadora RJ45',    5, NULL, 'Steren', 350.00,  DATEADD(MONTH, -6, GETDATE()), @CondExcelenteId, @EstadoDisponibleId, @AreaTallerId),
        ('Multímetro Digital', 3, NULL, 'Fluke',  1800.00, DATEADD(YEAR, -1, GETDATE()),  @CondBuenaId,     @EstadoDisponibleId, @AreaTallerId),
        ('Probador de Cable',  2, NULL, 'Klein',  650.00,  DATEADD(YEAR, -2, GETDATE()),  @CondRegularId,   @EstadoDisponibleId, @AreaRedesId),
        ('Taladro Inalámbrico',2, NULL, 'DeWalt', 2500.00, DATEADD(MONTH, -8, GETDATE()), @CondBuenaId,     @EstadoDisponibleId, @AreaTallerId);

    DECLARE @HerrPonchadoraId INT = (SELECT Cod_Herramientas FROM [dbo].[Herramientas] WHERE Nombre_Herramientas = 'Ponchadora RJ45');
    DECLARE @HerrMultimetroId INT = (SELECT Cod_Herramientas FROM [dbo].[Herramientas] WHERE Nombre_Herramientas = 'Multímetro Digital');
    DECLARE @HerrProbadorId   INT = (SELECT Cod_Herramientas FROM [dbo].[Herramientas] WHERE Nombre_Herramientas = 'Probador de Cable');

    -- 8. MATERIALES (dos activan alertas de "por agotarse" y una de "agotado")
    INSERT INTO [dbo].[Materiales] ([Codigo], [Nombre], [UnidadMedida], [CantidadDisponible], [CantidadMinima])
    VALUES
        ('MAT-001', 'Cable UTP Cat6',            'Metro', 150, 50),
        ('MAT-002', 'Conector RJ45',             'Pieza',   0, 20),  -- Agotado
        ('MAT-003', 'Cinta de aislar',           'Rollo',   3,  5),  -- Por agotarse
        ('MAT-004', 'Pasta térmica',             'Tubo',    2,  2),  -- Por agotarse (igual al mínimo)
        ('MAT-005', 'Tornillos para rack',       'Pieza', 200, 50);

    DECLARE @MatCableId  INT = (SELECT Id FROM [dbo].[Materiales] WHERE Nombre = 'Cable UTP Cat6');
    DECLARE @MatCintaId  INT = (SELECT Id FROM [dbo].[Materiales] WHERE Nombre = 'Cinta de aislar');
    DECLARE @MatPastaId  INT = (SELECT Id FROM [dbo].[Materiales] WHERE Nombre = 'Pasta térmica');

    -- 9. SOLICITUDES (Folio nvarchar(10), Descripcion nvarchar(50))
    -- Estado: Pendiente | Aceptada | Rechazada | Cancelada (el avance del trabajo está en la orden)
    INSERT INTO [dbo].[Solicitudes] 
        ([Folio], [Descripcion_Servicio], [Fecha_Elaboracion], [Estado], [AreaID_Solicitante], [UsuarioId_Solicitante])
    VALUES 
        (N'SOL-26-001', N'Fallo de conexión en nodos 12 y 13 del laboratorio', DATEADD(DAY,  -2, GETDATE()), N'Aceptada',   @AreaRedesId,     @SolicitanteAnaId),
        (N'SOL-26-002', N'Proyector del aula 3 no enciende',                    DATEADD(DAY,  -5, GETDATE()), N'Pendiente',  @AreaComputoId,   @SolicitanteLuisId), -- Atrasada (> 3 días)
        (N'SOL-26-003', N'Fuente de poder dañada en banco de pruebas 4',       DATEADD(DAY,  -4, GETDATE()), N'Pendiente',  @AreaTallerId,    @SolicitanteAnaId),  -- Atrasada (> 3 días)
        (N'SOL-26-004', N'Instalar 2 nodos de red en sala de juntas',          GETDATE(),                    N'Pendiente',  @AreaDireccionId, @SolicitanteLuisId), -- Solicitud de hoy
        (N'SOL-26-005', N'Mantenimiento preventivo a equipos del centro',      DATEADD(DAY, -10, GETDATE()), N'Aceptada',   @AreaComputoId,   @SolicitanteLuisId),
        (N'SOL-26-006', N'Switch del rack principal se reinicia solo',         DATEADD(DAY, -12, GETDATE()), N'Aceptada',   @AreaRedesId,     @SolicitanteAnaId);

    -- 10. ÓRDENES DE TRABAJO
    -- Estado: Asignada | EnProceso | EnPausa | FinalizadaTecnico | Cerrada | Cancelada
    -- TipoGestion: Preventivo | Correctivo | Solicitud | Programada
    -- Ejecucion: Interno | Externo
    DECLARE @Orden1 INT, @Orden5 INT, @Orden6 INT;

    -- Orden en proceso (SOL-26-001)
    INSERT INTO [dbo].[OrdenesDeTrabajo] 
        ([Folio_Solicitud], [TipoServicioId], [TecnicoIdAsignado], [FechaRealizacion],
         [TrabajoARealizar], [Ejecucion], [AprobadoPorId], [FechaAprobacion], [TipoGestion], [Estado])
    VALUES
        (N'SOL-26-001', @TipoCorrectivoId, @TecnicoPerezId, DATEADD(DAY, -1, GETDATE()),
         N'Revisar cableado y reponchar los nodos 12 y 13.', N'Interno', @UsuarioEncargadoId, DATEADD(DAY, -1, GETDATE()), N'Correctivo', N'EnProceso');
    SET @Orden1 = SCOPE_IDENTITY();

    -- Orden cerrada y verificada (SOL-26-005)
    INSERT INTO [dbo].[OrdenesDeTrabajo] 
        ([Folio_Solicitud], [TipoServicioId], [TecnicoIdAsignado], [FechaRealizacion],
         [TrabajoARealizar], [TrabajoRealizado], [Ejecucion], [AprobadoPorId], [FechaAprobacion],
         [FechaVerificacion], [UsuarioId_Verificador], [TipoGestion], [Estado])
    VALUES
        (N'SOL-26-005', @TipoPreventivoId, @TecnicoTorresId, DATEADD(DAY, -3, GETDATE()),
         N'Limpieza interna y cambio de pasta térmica a 10 equipos.', N'Se limpiaron 10 equipos y se cambió la pasta térmica.',
         N'Interno', @UsuarioEncargadoId, DATEADD(DAY, -9, GETDATE()),
         DATEADD(DAY, -2, GETDATE()), @UsuarioAdminId, N'Preventivo', N'Cerrada');
    SET @Orden5 = SCOPE_IDENTITY();

    -- Orden en pausa (SOL-26-006), con proveedor externo
    INSERT INTO [dbo].[OrdenesDeTrabajo] 
        ([Folio_Solicitud], [TipoServicioId], [TecnicoIdAsignado], [FechaRealizacion],
         [TrabajoARealizar], [Ejecucion], [ProveedorExterno], [ContactoProveedor], [AprobadoPorId], [FechaAprobacion], [TipoGestion], [Estado])
    VALUES
        (N'SOL-26-006', @TipoInstalacionId, NULL, DATEADD(DAY, -2, GETDATE()),   -- una orden externa no lleva técnico
         N'Diagnosticar switch y gestionar garantía con el proveedor.', N'Externo', N'Redes y Soluciones SA', N'981 555 0100', @UsuarioEncargadoId, DATEADD(DAY, -11, GETDATE()), N'Solicitud', N'EnPausa');
    SET @Orden6 = SCOPE_IDENTITY();

    -- 11. PRÉSTAMOS DE HERRAMIENTA (OrdenHerramientas)
    -- Estado: Prestada | Devuelta | Perdida | Cobrada
    INSERT INTO [dbo].[OrdenHerramientas] 
        ([Num_Control], [Cod_Herramientas], [Cantidad_Utilizada], [TecnicoId], [FechaPrestamo], [FechaDevolucion], [Estado], [Observaciones])
    VALUES 
        (@Orden1, @HerrPonchadoraId, 1, @TecnicoPerezId,  DATEADD(DAY, -1, GETDATE()), NULL, N'Prestada', NULL),                                   -- Préstamo activo
        (@Orden6, @HerrProbadorId,   1, @TecnicoTorresId, DATEADD(DAY, -9, GETDATE()), NULL, N'Prestada', N'Pendiente de devolver'),                -- Activo con más de 7 días
        (@Orden5, @HerrMultimetroId, 1, @TecnicoTorresId, DATEADD(DAY, -5, GETDATE()), DATEADD(DAY, -3, GETDATE()), N'Devuelta', N'Sin novedades');

    -- 12. MATERIALES USADOS (OrdenMateriales)
    INSERT INTO [dbo].[OrdenMateriales] ([Num_Control], [MaterialId], [Cantidad_Utilizada])
    VALUES 
        (@Orden1, @MatCableId, 10),
        (@Orden1, @MatCintaId, 1),
        (@Orden5, @MatPastaId, 3);

    -- Confirmar todos los cambios si no hubo errores
    COMMIT TRANSACTION;
    PRINT '¡Datos de prueba insertados con éxito!';

END TRY
BEGIN CATCH
    -- Cancelar transacción en caso de error
    IF @@TRANCOUNT > 0
        ROLLBACK TRANSACTION;
    PRINT 'Error al insertar datos: ' + ERROR_MESSAGE();
END CATCH;
GO
