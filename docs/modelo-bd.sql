-- Esquema para importar en Lucidchart (SQL Server).
-- Generado a mano desde AplicacionDbContextModelSnapshot.cs; sin CHECK ni índices para que el importador no falle.
-- Lucidchart: Archivo > Importar datos > Diagrama entidad-relación > SQL Server.

CREATE TABLE Roles (
    Id int NOT NULL PRIMARY KEY,
    RolNombre nvarchar(50) NOT NULL
);

CREATE TABLE Edificios (
    Id int NOT NULL PRIMARY KEY,
    Nombre nvarchar(50) NOT NULL,
    Descripcion nvarchar(100) NULL,
    Ubicacion nvarchar(100) NULL
);

CREATE TABLE Lugares (
    Id int NOT NULL PRIMARY KEY,
    Nombre nvarchar(100) NOT NULL,
    EdificioId int NOT NULL,
    Activo bit NOT NULL
);

CREATE TABLE Categorias (
    Id int NOT NULL PRIMARY KEY,
    Nombre varchar(50) NOT NULL,
    Activo bit NOT NULL
);

CREATE TABLE TiposDeServicio (
    Id int NOT NULL PRIMARY KEY,
    Nombre varchar(50) NOT NULL,
    Activo bit NOT NULL
);

CREATE TABLE CondicionesHerramienta (
    Id int NOT NULL PRIMARY KEY,
    Nombre varchar(20) NOT NULL
);

CREATE TABLE EstadosHerramienta (
    Id int NOT NULL PRIMARY KEY,
    Nombre varchar(20) NOT NULL
);

CREATE TABLE Areas (
    Id int NOT NULL PRIMARY KEY,
    Nombre varchar(50) NOT NULL,
    AreaPadreId int NULL,
    EdificioId int NULL,
    JefeId int NULL
);

CREATE TABLE Usuarios (
    Id int NOT NULL PRIMARY KEY,
    Nombre nvarchar(25) NOT NULL,
    Apellido nvarchar(50) NOT NULL,
    Correo nvarchar(50) NOT NULL,
    Contrasena nvarchar(255) NOT NULL,
    FechaCreacion datetime2 NOT NULL,
    activo bit NOT NULL,
    DebeCambiarContrasena bit NOT NULL,
    ContrasenaCambiadaEn datetime2 NULL,
    RolId int NOT NULL,
    AreaId int NULL
);

CREATE TABLE RestablecimientosContrasena (
    Id int NOT NULL PRIMARY KEY,
    UsuarioId int NOT NULL,
    HuellaToken char(64) NOT NULL,
    Nonce varbinary(32) NULL,
    EnviadoEn datetime2 NULL,
    IntentosDeEnvio int NOT NULL,
    Version rowversion NOT NULL,
    CreadoEn datetime2 NOT NULL,
    VenceEn datetime2 NOT NULL,
    UsadoEn datetime2 NULL
);

CREATE TABLE ProgresoAvisos (
    Id int NOT NULL PRIMARY KEY,
    UltimoRegistroId int NOT NULL
);

CREATE TABLE Bitacora (
    Id int NOT NULL PRIMARY KEY,
    Entidad varchar(20) NOT NULL,
    Clave varchar(20) NOT NULL,
    Accion nvarchar(40) NOT NULL,
    Detalle nvarchar(500) NULL,
    Fecha datetime2 NOT NULL,
    UsuarioId int NOT NULL
);

CREATE TABLE Solicitudes (
    Folio nvarchar(10) NOT NULL PRIMARY KEY,
    Fecha_Elaboracion datetime2 NOT NULL,
    Descripcion_Servicio nvarchar(500) NOT NULL,
    Estado nvarchar(20) NOT NULL,
    Ejecucion nvarchar(10) NULL,
    LugarFalla nvarchar(100) NULL,
    MotivoRechazo nvarchar(250) NULL,
    FechaRespuesta datetime2 NULL,
    AreaID_Solicitante int NOT NULL,
    UsuarioId_Solicitante int NOT NULL,
    EdificioId int NULL,
    LugarId int NULL
);

CREATE TABLE OrdenesDeTrabajo (
    Num_control int NOT NULL PRIMARY KEY,
    Folio_Solicitud nvarchar(10) NOT NULL,
    TipoServicioId int NOT NULL,
    TecnicoIdAsignado int NULL,
    AprobadoPorId int NULL,
    UsuarioId_Verificador int NULL,
    Estado nvarchar(25) NOT NULL,
    Autorizacion nvarchar(20) NOT NULL,
    Ejecucion nvarchar(10) NOT NULL,
    Prioridad nvarchar(10) NOT NULL,
    TipoGestion nvarchar(20) NOT NULL,
    Programa nvarchar(20) NULL,
    ProveedorExterno nvarchar(100) NULL,
    ContactoProveedor nvarchar(100) NULL,
    TrabajoARealizar nvarchar(200) NOT NULL,
    TrabajoRealizado nvarchar(1000) NULL,
    DiasEstimados int NULL,
    FechaRealizacion datetime2 NOT NULL,
    FechaAprobacion datetime2 NULL,
    FechaVerificacion datetime2 NULL
);

CREATE TABLE Dictamenes (
    Id int NOT NULL PRIMARY KEY,
    Num_Control int NOT NULL,
    TecnicoId int NOT NULL,
    Fecha datetime2 NOT NULL,
    Descripcion nvarchar(1000) NOT NULL,
    Refacciones nvarchar(500) NULL,
    RequiereCompra bit NOT NULL,
    CostoEstimado decimal(18,2) NULL
);

CREATE TABLE EvidenciasDictamen (
    Id int NOT NULL PRIMARY KEY,
    DictamenId int NOT NULL,
    NombreArchivo varchar(40) NOT NULL,
    TipoContenido varchar(20) NOT NULL,
    Tamano int NOT NULL,
    HashSha256 char(64) NOT NULL,
    Fecha datetime2 NOT NULL
);

CREATE TABLE Materiales (
    Id int NOT NULL PRIMARY KEY,
    Codigo varchar(20) NOT NULL,
    Nombre varchar(50) NOT NULL,
    UnidadMedida varchar(20) NOT NULL,
    CantidadDisponible int NOT NULL,
    CantidadMinima int NOT NULL,
    Version rowversion NOT NULL,
    CategoriaId int NULL
);

CREATE TABLE Herramientas (
    Cod_Herramientas int NOT NULL PRIMARY KEY,
    Nombre_Herramientas varchar(20) NOT NULL,
    Marca varchar(20) NOT NULL,
    Numero_Serie nvarchar(20) NULL,
    Cantidad int NOT NULL,
    ValorReposicion decimal(10,2) NOT NULL,
    Version rowversion NOT NULL,
    Fecha_Adquisicion datetime2 NOT NULL,
    AreaId int NULL,
    CategoriaId int NULL,
    CondicionId int NOT NULL,
    EstadoActualId int NOT NULL
);

CREATE TABLE OrdenMateriales (
    Num_Control int NOT NULL,
    MaterialId int NOT NULL,
    Cantidad_Utilizada int NOT NULL,
    PRIMARY KEY (Num_Control, MaterialId)
);

CREATE TABLE OrdenHerramientas (
    Id int NOT NULL PRIMARY KEY,
    Num_Control int NOT NULL,
    Cod_Herramientas int NOT NULL,
    TecnicoId int NOT NULL,
    Cantidad_Utilizada int NOT NULL,
    Estado nvarchar(20) NOT NULL,
    FechaPrestamo datetime2 NOT NULL,
    FechaDevolucion datetime2 NULL,
    Observaciones nvarchar(200) NULL,
    ValorReposicionAlPerder decimal(10,2) NULL,
    MontoCobrado decimal(10,2) NULL,
    FechaCobro datetime2 NULL,
    Version rowversion NOT NULL
);

CREATE TABLE MovimientosInventario (
    Id int NOT NULL PRIMARY KEY,
    Tipo nvarchar(10) NOT NULL,
    Cantidad int NOT NULL,
    Fecha datetime2 NOT NULL,
    MaterialId int NULL,
    Cod_Herramientas int NULL,
    UsuarioId int NOT NULL,
    CompraId int NULL
);

CREATE TABLE Compras (
    Id int NOT NULL PRIMARY KEY,
    FechaRecepcion date NOT NULL,
    Proveedor nvarchar(100) NOT NULL,
    NumeroFactura nvarchar(30) NOT NULL,
    NumeroOrdenCompra nvarchar(30) NULL,
    Num_Control int NULL,
    Observaciones nvarchar(300) NULL,
    UsuarioId int NOT NULL,
    FechaRegistro datetime2 NOT NULL
);

CREATE TABLE CompraPartidas (
    Id int NOT NULL PRIMARY KEY,
    CompraId int NOT NULL,
    MaterialId int NULL,
    Cod_Herramientas int NULL,
    Cantidad int NOT NULL,
    CostoUnitario decimal(12,2) NULL
);

-- Llaves foráneas
ALTER TABLE Areas ADD FOREIGN KEY (AreaPadreId) REFERENCES Areas (Id);
ALTER TABLE Areas ADD FOREIGN KEY (EdificioId) REFERENCES Edificios (Id);
ALTER TABLE Areas ADD FOREIGN KEY (JefeId) REFERENCES Usuarios (Id);

ALTER TABLE Lugares ADD FOREIGN KEY (EdificioId) REFERENCES Edificios (Id);

ALTER TABLE Usuarios ADD FOREIGN KEY (RolId) REFERENCES Roles (Id);
ALTER TABLE Usuarios ADD FOREIGN KEY (AreaId) REFERENCES Areas (Id);

ALTER TABLE Bitacora ADD FOREIGN KEY (UsuarioId) REFERENCES Usuarios (Id);

ALTER TABLE Solicitudes ADD FOREIGN KEY (AreaID_Solicitante) REFERENCES Areas (Id);
ALTER TABLE Solicitudes ADD FOREIGN KEY (UsuarioId_Solicitante) REFERENCES Usuarios (Id);
ALTER TABLE Solicitudes ADD FOREIGN KEY (EdificioId) REFERENCES Edificios (Id);
ALTER TABLE Solicitudes ADD FOREIGN KEY (LugarId) REFERENCES Lugares (Id);

ALTER TABLE OrdenesDeTrabajo ADD FOREIGN KEY (Folio_Solicitud) REFERENCES Solicitudes (Folio);
ALTER TABLE OrdenesDeTrabajo ADD FOREIGN KEY (TipoServicioId) REFERENCES TiposDeServicio (Id);
ALTER TABLE OrdenesDeTrabajo ADD FOREIGN KEY (TecnicoIdAsignado) REFERENCES Usuarios (Id);
ALTER TABLE OrdenesDeTrabajo ADD FOREIGN KEY (AprobadoPorId) REFERENCES Usuarios (Id);
ALTER TABLE OrdenesDeTrabajo ADD FOREIGN KEY (UsuarioId_Verificador) REFERENCES Usuarios (Id);

ALTER TABLE Dictamenes ADD FOREIGN KEY (Num_Control) REFERENCES OrdenesDeTrabajo (Num_control);
ALTER TABLE Dictamenes ADD FOREIGN KEY (TecnicoId) REFERENCES Usuarios (Id);

ALTER TABLE EvidenciasDictamen ADD FOREIGN KEY (DictamenId) REFERENCES Dictamenes (Id);

ALTER TABLE Materiales ADD FOREIGN KEY (CategoriaId) REFERENCES Categorias (Id);

ALTER TABLE Herramientas ADD FOREIGN KEY (AreaId) REFERENCES Areas (Id);
ALTER TABLE Herramientas ADD FOREIGN KEY (CategoriaId) REFERENCES Categorias (Id);
ALTER TABLE Herramientas ADD FOREIGN KEY (CondicionId) REFERENCES CondicionesHerramienta (Id);
ALTER TABLE Herramientas ADD FOREIGN KEY (EstadoActualId) REFERENCES EstadosHerramienta (Id);

ALTER TABLE OrdenMateriales ADD FOREIGN KEY (Num_Control) REFERENCES OrdenesDeTrabajo (Num_control);
ALTER TABLE OrdenMateriales ADD FOREIGN KEY (MaterialId) REFERENCES Materiales (Id);

ALTER TABLE OrdenHerramientas ADD FOREIGN KEY (Num_Control) REFERENCES OrdenesDeTrabajo (Num_control);
ALTER TABLE OrdenHerramientas ADD FOREIGN KEY (Cod_Herramientas) REFERENCES Herramientas (Cod_Herramientas);
ALTER TABLE OrdenHerramientas ADD FOREIGN KEY (TecnicoId) REFERENCES Usuarios (Id);

ALTER TABLE MovimientosInventario ADD FOREIGN KEY (MaterialId) REFERENCES Materiales (Id);
ALTER TABLE MovimientosInventario ADD FOREIGN KEY (Cod_Herramientas) REFERENCES Herramientas (Cod_Herramientas);
ALTER TABLE MovimientosInventario ADD FOREIGN KEY (UsuarioId) REFERENCES Usuarios (Id);
ALTER TABLE MovimientosInventario ADD FOREIGN KEY (CompraId) REFERENCES Compras (Id);

ALTER TABLE Compras ADD FOREIGN KEY (Num_Control) REFERENCES OrdenesDeTrabajo (Num_control);
ALTER TABLE Compras ADD FOREIGN KEY (UsuarioId) REFERENCES Usuarios (Id);
ALTER TABLE CompraPartidas ADD FOREIGN KEY (CompraId) REFERENCES Compras (Id);
ALTER TABLE CompraPartidas ADD FOREIGN KEY (MaterialId) REFERENCES Materiales (Id);
ALTER TABLE CompraPartidas ADD FOREIGN KEY (Cod_Herramientas) REFERENCES Herramientas (Cod_Herramientas);

-- Reglas que no entran en el diagrama (CHECK, únicos y notas del modelo)
-- Areas: CK_Area_PadreDistinto (AreaPadreId IS NULL OR AreaPadreId <> Id); jerarquía con AreaPadreId, JefeId = jefe del área.
-- Usuarios: Correo único; AreaId explícito; 8 roles (Id 1-4: SUPER_ADMIN, TECNICO, JEFE_EJECUTOR, SOLICITANTE).
-- Categorias: Nombre único (Limpieza, Jardinería, Químicos); CategoriaId nullable en Materiales y Herramientas.
-- Materiales: Codigo único; CK CantidadDisponible >= 0 y CantidadMinima >= 0.
-- Herramientas: Numero_Serie solo si Cantidad = 1 (CK_Herramienta_NumeroSerie); AreaId NULL = en almacén (Recursos Materiales).
-- MovimientosInventario: material XOR herramienta (CK_MovimientoInventario_Articulo); Cantidad > 0; Tipo Entrada/Salida.
-- OrdenesDeTrabajo: TecnicoIdAsignado NULL hasta asignarlo; Estado y TecnicoIdAsignado son tokens de concurrencia; DiasEstimados 1..365.
-- Dictamenes: relación 1:1 con la orden (Num_Control único); costo > 0 si RequiereCompra.
-- EvidenciasDictamen: NombreArchivo único; solo image/jpeg o image/png; Tamano 1..5242880 bytes.
-- Bitacora: auditoría por (Entidad, Clave).
