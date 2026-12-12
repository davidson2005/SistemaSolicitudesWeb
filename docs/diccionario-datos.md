# Diccionario de datos: Sistema de Solicitudes

Base de datos `SistemaSolicitudes` (SQL Server, EF Core). Este documento explica cada tabla: para qué sirve, sus columnas, sus relaciones y las reglas que la base de datos hace cumplir.

Fuente: entidades en `SistemaSolicitudesCore/Entidades` y el snapshot de migraciones. El diagrama está en `docs/modelo-bd.sql` (importable en Lucidchart).

Nota: las tablas `DecisionesAutorizacion` y `CotizacionesOrden` y las columnas `Partida` y `MontoAutorizado` pertenecen a la migración `AutorizacionDeGastos`, que existe en el código pero puede no estar aplicada en tu base local.

## Resumen del flujo

1. Una persona crea una **Solicitud** de mantenimiento (`PorAprobar`). El jefe de su área la aprueba y pasa a `Pendiente`.
2. El departamento ejecutor la acepta (`Aceptada`) y se genera una **Orden de trabajo** (`PorAsignar`).
3. Se asigna un técnico, que revisa en sitio y emite un **Dictamen** con fotos como **Evidencia**.
4. Si hay que comprar, la orden pasa por la cadena de autorización (jefe ejecutor, subdirector, finanzas). Si no, se repara con material del almacén.
5. La orden consume **Materiales** y presta **Herramientas**; cada entrada o salida del almacén queda en **MovimientosInventario**.
6. Cada acción importante se registra en la **Bitácora**.

## Mapa de tablas

| Grupo | Tablas |
|---|---|
| Usuarios y organización | `Roles`, `Usuarios`, `Areas`, `Edificios`, `Lugares` |
| Solicitudes y órdenes | `Solicitudes`, `OrdenesDeTrabajo`, `Dictamenes`, `EvidenciasDictamen`, `DecisionesAutorizacion`, `CotizacionesOrden`, `TiposDeServicio` |
| Inventario | `Categorias`, `Materiales`, `Herramientas`, `CondicionesHerramienta`, `EstadosHerramienta`, `OrdenMateriales`, `OrdenHerramientas`, `MovimientosInventario`, `Compras`, `CompraPartidas` |
| Auditoría | `Bitacora` |

---

## Usuarios y organización

### Roles
Catálogo de roles del sistema. Define qué puede hacer cada usuario.

| Columna | Tipo | Descripción |
|---|---|---|
| `Id` | int, PK | Identificador. |
| `RolNombre` | nvarchar(50) | Nombre del rol. |

Valores actuales: 1 `SUPER_ADMIN`, 2 `TECNICO`, 3 `JEFE_EJECUTOR`, 4 `SOLICITANTE`, 5 `JEFE_AREA_SOLICITANTE`, 6 `JEFE_OFICINA`, 7 `SUBDIR_ADMIN`, 8 `FINANZAS`.

### Usuarios
Personas que entran al sistema: solicitantes, técnicos, jefes y administradores.

| Columna | Tipo | Descripción |
|---|---|---|
| `Id` | int, PK | Identificador. |
| `Nombre` | nvarchar(25) | Nombre. |
| `Apellido` | nvarchar(50) | Apellido. |
| `Correo` | nvarchar(50), único | Correo; se usa para iniciar sesión. |
| `Contrasena` | nvarchar(255) | Hash de la contraseña, nunca el texto plano. |
| `FechaCreacion` | datetime2 | Alta del usuario. |
| `activo` | bit | Si puede iniciar sesión. Un usuario nunca se borra (tiene historial): se desactiva. |
| `DebeCambiarContrasena` | bit | La contraseña es temporal (alta o restablecida por el administrador): hasta que la cambie, la API solo le deja cambiarla (RF-025). |
| `ContrasenaCambiadaEn` | datetime2 (UTC), opcional | Cuándo se fijó la contraseña actual. Los tokens emitidos antes de esa fecha dejan de servir. |
| `RolId` | int, FK | Rol (`Roles`). |
| `AreaId` | int, FK, opcional | Área a la que pertenece (`Areas`). Decide qué jefe aprueba sus solicitudes. |

### RestablecimientosContrasena
Peticiones de "olvidé mi contraseña" (RF-025). La fila es también la cola de envío del correo: guarda la huella del token y un `Nonce` del que el servidor calcula el token (HMAC con una clave derivada de `Jwt:Key`) en el momento de mandarlo. Quien lea la base no puede usar un enlace pendiente (le falta la clave), y la petición sobrevive a un reinicio de la API.

| Columna | Tipo | Descripción |
|---|---|---|
| `Id` | int, PK | Identificador. |
| `UsuarioId` | int, FK | Usuario que la pidió (`Usuarios`). |
| `HuellaToken` | char(64), único | SHA-256 en hexadecimal del token. |
| `Nonce` | varbinary(32), opcional | Al azar; con él y la clave del servidor se calcula el token. Vacío en las peticiones anteriores (ya se enviaron). |
| `EnviadoEn` | datetime2 (UTC), opcional | Cuándo salió el correo, o cuándo se dio por perdido tras 5 intentos. Vacío = todavía hay que mandarlo. |
| `IntentosDeEnvio` | int | Intentos de envío que fallaron. |
| `CreadoEn` | datetime2 (UTC) | Cuándo se pidió. |
| `VenceEn` | datetime2 (UTC) | 30 minutos después de pedirla. |
| `UsadoEn` | datetime2 (UTC), opcional | Cuándo se usó, o cuándo la dejó sin efecto una petición más nueva o un cambio de contraseña. Vacío = todavía sirve si no ha vencido. |
| `Version` | rowversion | Si dos peticiones usan el mismo enlace a la vez, la segunda falla. |

### ProgresoAvisos
Una sola fila (`CK_ProgresoAvisos_UnaFila`: `Id = 1`): hasta qué registro de la bitácora ya se mandaron o descartaron los correos de RF-018. La bitácora es la cola de avisos: si la API se reinicia o el servidor SMTP estaba caído, retoma desde aquí y no pierde nada. La primera vez solo marca dónde empieza (no manda el pasado).

| Columna | Tipo | Descripción |
|---|---|---|
| `Id` | int, PK | Siempre 1. |
| `UltimoRegistroId` | int | Id del último registro de `Bitacora` ya atendido. |

### Areas
Departamentos y oficinas de la institución, organizados en árbol.

| Columna | Tipo | Descripción |
|---|---|---|
| `Id` | int, PK | Identificador. |
| `Nombre` | varchar(50) | Nombre del área. |
| `AreaPadreId` | int, FK, opcional | Área superior (`Areas`). Vacío en la raíz. |
| `EdificioId` | int, FK, opcional | Edificio donde está (`Edificios`). |
| `JefeId` | int, FK, opcional | Usuario que es jefe del área (`Usuarios`). |

Regla: `CK_Area_PadreDistinto`, un área no puede ser su propio padre. Los ciclos más largos se validan en `AreaService` con un tope de 20 niveles.

### Edificios
Catálogo de edificios del plantel.

| Columna | Tipo | Descripción |
|---|---|---|
| `Id` | int, PK | Identificador. |
| `Nombre` | nvarchar(50) | Nombre. |
| `Descripcion` | nvarchar(100), opcional | Descripción. |
| `Ubicacion` | nvarchar(100), opcional | Dónde está. |

### Lugares
Aulas, laboratorios, talleres y demás espacios de cada edificio. Es la lista "Aula, laboratorio o lugar" de "Nueva solicitud": al elegir el edificio solo se ofrecen sus lugares activos, más "Otro" para escribir uno que no esté. Se administra en `api/CatalogosAdmin/lugares` (SUPER_ADMIN).

| Columna | Tipo | Descripción |
|---|---|---|
| `Id` | int, PK | Identificador. |
| `Nombre` | nvarchar(100) | Nombre del lugar (mismo largo que `Solicitudes.LugarFalla`). |
| `EdificioId` | int, FK | Edificio donde está (`Edificios`, `Restrict`: un edificio con lugares no se borra). |
| `Activo` | bit | Si se ofrece en la lista. Un lugar que ya usa alguna solicitud no se borra: se desactiva. |

Regla: índice único `IX_Lugares_EdificioId_Nombre`, el nombre no se repite dentro del mismo edificio (sí entre edificios). Un lugar en uso no cambia de edificio.

---

## Solicitudes y órdenes

### Solicitudes
Reporte de una falla o necesidad de mantenimiento. Es el punto de entrada del proceso.

| Columna | Tipo | Descripción |
|---|---|---|
| `Folio` | nvarchar(10), PK | Identificador legible: prefijo `SOL-AA-` (año a dos dígitos) más un consecutivo. |
| `Fecha_Elaboracion` | datetime2 | Cuándo se creó. |
| `Descripcion_Servicio` | nvarchar(500) | Qué falla o servicio se pide. |
| `Estado` | nvarchar(20) | Ver estados abajo. También es token de concurrencia. |
| `Ejecucion` | nvarchar(10), opcional | `Interno` o `Externo`. |
| `LugarFalla` | nvarchar(100), opcional | Aula, laboratorio, pasillo. Es el texto que se muestra: el nombre del lugar del catálogo cuando se eligió de la lista (copiado al crear; renombrar el lugar después no lo cambia) o lo escrito en "Otro". |
| `MotivoRechazo` | nvarchar(250), opcional | Obligatorio al rechazar. |
| `FechaRespuesta` | datetime2, opcional | Cuándo se aceptó o rechazó. |
| `AreaID_Solicitante` | int, FK | Área de quien reporta (`Areas`). |
| `UsuarioId_Solicitante` | int, FK | Quien reporta (`Usuarios`). |
| `EdificioId` | int, FK, opcional | Edificio de la falla (`Edificios`). |
| `LugarId` | int, FK, opcional | Lugar del catálogo (`Lugares`, `Restrict`), si se eligió de la lista; vacío con "Otro" y en las solicitudes anteriores al catálogo. La API exige que sea de `EdificioId` y esté activo. |

Estados: `PorAprobar` (espera al jefe del área; se salta si quien reporta es jefe o SUPER_ADMIN), `Pendiente` (espera al departamento ejecutor), `Aceptada`, `Rechazada`, `Cancelada` (solo antes de `Aceptada`).

### OrdenesDeTrabajo
El trabajo concreto que se hace para atender una solicitud. Una solicitud puede tener varias órdenes.

| Columna | Tipo | Descripción |
|---|---|---|
| `Num_control` | int, PK | Número de control. |
| `Folio_Solicitud` | nvarchar(10), FK | Solicitud que la origina (`Solicitudes`). |
| `TipoServicioId` | int, FK | Tipo de servicio (`TiposDeServicio`). |
| `TecnicoIdAsignado` | int, FK, opcional | Técnico asignado. Vacío mientras está `PorAsignar`. Token de concurrencia. |
| `AprobadoPorId` | int, FK, opcional | Quien aprobó. |
| `UsuarioId_Verificador` | int, FK, opcional | Quien verificó y cerró el trabajo. |
| `Estado` | nvarchar(25) | Avance físico del trabajo (abajo). Token de concurrencia. |
| `Autorizacion` | nvarchar(20) | Estado del permiso de gasto (abajo). Por defecto `NoRequiere`. Token de concurrencia. |
| `Partida` | nvarchar(5), opcional | Partida presupuestal de 5 dígitos (`CK_Orden_Partida`). La fija Finanzas al autorizar. |
| `MontoAutorizado` | decimal(18,2), opcional | Monto que autorizó Finanzas, mayor que 0 (`CK_Orden_MontoAutorizado`). |
| `Ejecucion` | nvarchar(10) | `Interno` o `Externo`. |
| `ProveedorExterno` | nvarchar(100), opcional | Proveedor, si es externo. |
| `ContactoProveedor` | nvarchar(100), opcional | Teléfono o correo del proveedor; obligatorio al crear una orden externa (las anteriores a esta columna quedan en NULL). |
| `Prioridad` | nvarchar(10) | `Normal` o `Urgente`. |
| `TipoGestion` | nvarchar(20) | `Preventivo`, `Correctivo`, `Solicitud` o `Programada`. |
| `Programa` | nvarchar(20), opcional | `Anual`, `Trimestral`, `Extraordinario` o `Infraestructura`. Solo si `TipoGestion = Programada`. |
| `TrabajoARealizar` | nvarchar(200) | Qué se debe hacer. |
| `TrabajoRealizado` | nvarchar(1000), opcional | Qué se hizo. |
| `DiasEstimados` | int, opcional | Entre 1 y 365 (`CK_Orden_DiasEstimados`). |
| `FechaRealizacion` | datetime2 | Fecha del trabajo. |
| `FechaAprobacion` | datetime2, opcional | Cuándo se aprobó. |
| `FechaVerificacion` | datetime2, opcional | Cuándo se verificó. |

Estados de la orden: `PorAsignar`, `Asignada`, `EnDiagnostico`, `EnProceso`, `FinalizadaTecnico`, `Cerrada`, más `EnPausa` y `Cancelada`.

Autorización (el dinero va aparte del avance del trabajo): `NoRequiere` (hay material en almacén), `PorValidar` (jefe ejecutor), `PorVoBo` (subdirector), `PorPresupuesto` (finanzas), `Autorizada`, `Rechazada`. La orden no pasa de `EnDiagnostico` a `EnProceso` hasta estar en `NoRequiere` o `Autorizada`; una orden externa nace `Asignada` con `PorVoBo` y pasa a `EnProceso` al autorizarse. Si alguien rechaza, la autorización queda `Rechazada` y el `Estado` no cambia: el jefe ejecutor reabre (interna a `PorValidar`, externa a `PorVoBo`) o cancela la orden.

### Dictamenes
Diagnóstico técnico que emite el técnico al revisar en sitio. Define si la reparación necesita compra.

| Columna | Tipo | Descripción |
|---|---|---|
| `Id` | int, PK | Identificador. |
| `Num_Control` | int, FK, único | Orden dictaminada (`OrdenesDeTrabajo`). Relación 1 a 1: una orden tiene un solo dictamen. |
| `TecnicoId` | int, FK | Técnico que lo emite (`Usuarios`). |
| `Fecha` | datetime2 | Cuándo se emitió. |
| `Descripcion` | nvarchar(1000) | Diagnóstico. |
| `Refacciones` | nvarchar(500), opcional | Piezas necesarias. |
| `RequiereCompra` | bit | Si hace falta comprar algo o contratar proveedor. |
| `CostoEstimado` | decimal(18,2), opcional | Costo estimado. |

Regla: `CK_Dictamen_Costo`, si `RequiereCompra` es verdadero, `CostoEstimado` debe ser mayor que 0.

### EvidenciasDictamen
Fotos que respaldan un dictamen. Los archivos viven en disco; aquí solo se guarda su registro.

| Columna | Tipo | Descripción |
|---|---|---|
| `Id` | int, PK | Identificador. |
| `DictamenId` | int, FK | Dictamen al que pertenece (`Dictamenes`). |
| `NombreArchivo` | varchar(40), único | Nombre del archivo guardado. |
| `TipoContenido` | varchar(20) | Solo `image/jpeg` o `image/png` (`CK_Evidencia_Tipo`). |
| `Tamano` | int | Bytes, entre 1 y 5,242,880 (5 MB) (`CK_Evidencia_Tamano`). |
| `HashSha256` | char(64) | Huella del archivo para detectar alteraciones. |
| `Fecha` | datetime2 | Cuándo se subió. |

### DecisionesAutorizacion
Historial de cada decisión sobre el gasto de una orden: validar, dar visto bueno, autorizar, rechazar, reabrir y cancelar. Es evidencia de auditoría: solo se inserta (el trigger `TR_DecisionesAutorizacion_Inmutable` bloquea `UPDATE` y `DELETE`) y la purga de la bitácora no la toca.

| Columna | Tipo | Descripción |
|---|---|---|
| `Id` | int, PK | Identificador. |
| `Num_Control` | int, FK | Orden (`OrdenesDeTrabajo`). Una orden tiene varias decisiones, una por ronda. |
| `Paso` | nvarchar(20) | El valor de `Autorizacion` en que estaba la orden: `PorValidar`, `PorVoBo`, `PorPresupuesto` o `Rechazada`. |
| `Resolucion` | nvarchar(20) | `Aprobada`, `Rechazada`, `Reabierta` o `Cancelada`. |
| `UsuarioId` | int, FK | Quien decidió (`Usuarios`). |
| `Fecha` | datetime2 | Cuándo. |
| `Motivo` | nvarchar(500), opcional | Motivo del rechazo, nota de reapertura o razón del cambio de monto. |
| `Partida` | nvarchar(5), opcional | Solo en la aprobación de Finanzas (`CK_Decision_Partida`). |
| `MontoAutorizado` | decimal(18,2), opcional | Solo en la aprobación de Finanzas (`CK_Decision_Monto`). |

En una orden externa, quien la crea (el jefe ejecutor) deja una decisión `PorValidar` / `Aprobada` al nacer: su validación implícita.

### CotizacionesOrden
La cotización que Finanzas sube al autorizar. Una por orden; el archivo vive en disco y aquí solo se guarda su registro. Trigger `TR_CotizacionesOrden_Inmutable`: no se reemplaza ni se borra.

| Columna | Tipo | Descripción |
|---|---|---|
| `Id` | int, PK | Identificador. |
| `Num_Control` | int, FK, único | Orden (`OrdenesDeTrabajo`). Relación 1 a 1. |
| `UsuarioId` | int, FK | Quien la subió (`Usuarios`). |
| `NombreArchivo` | varchar(40), único | Nombre del archivo guardado. |
| `TipoContenido` | varchar(20) | `application/pdf`, `image/jpeg` o `image/png` (`CK_Cotizacion_Tipo`). |
| `Tamano` | int | Bytes, entre 1 y 5,242,880 (5 MB) (`CK_Cotizacion_Tamano`). |
| `HashSha256` | char(64) | Huella del archivo para detectar alteraciones. |
| `Fecha` | datetime2 | Cuándo se subió. |

### TiposDeServicio
Catálogo de clases de servicio de una orden.

| Columna | Tipo | Descripción |
|---|---|---|
| `Id` | int, PK | Identificador. |
| `Nombre` | varchar(50) | Nombre. |
| `Activo` | bit | Si se puede elegir al crear órdenes. |

Valores actuales: Mantenimiento Correctivo, Mantenimiento Preventivo, Instalación de Red / Hardware.

---

## Inventario

### Categorias
Clasificación compartida por materiales y herramientas (Limpieza, Jardinería, Químicos).

| Columna | Tipo | Descripción |
|---|---|---|
| `Id` | int, PK | Identificador. |
| `Nombre` | varchar(50), único | Nombre. |
| `Activo` | bit | Si se puede asignar. |

### Materiales
Insumos consumibles del almacén. Se gastan al usarse.

| Columna | Tipo | Descripción |
|---|---|---|
| `Id` | int, PK | Identificador. |
| `Codigo` | varchar(20), único | Código del artículo. |
| `Nombre` | varchar(50) | Nombre. |
| `UnidadMedida` | varchar(20) | Pieza, litro, metro, etc. |
| `CantidadDisponible` | int | Existencia actual. No puede ser negativa. |
| `CantidadMinima` | int | Umbral para alertar de bajo inventario. No puede ser negativa. |
| `Version` | rowversion | Token de concurrencia: si dos peticiones cambian la existencia a la vez, la segunda falla. La existencia solo sube con una entrada (`Material.Recibir`) y solo baja con el consumo de una orden (`Material.Descontar`); cada cambio deja su movimiento. |
| `CategoriaId` | int, FK, opcional | Categoría (`Categorias`). |

### Herramientas
Equipo reutilizable que se presta a los técnicos y debe volver.

| Columna | Tipo | Descripción |
|---|---|---|
| `Cod_Herramientas` | int, PK | Código. |
| `Nombre_Herramientas` | varchar(20) | Nombre. |
| `Marca` | varchar(20) | Marca. |
| `Numero_Serie` | nvarchar(20), opcional | Solo se permite con una pieza o ninguna, si se perdieron todas (`CK_Herramienta_NumeroSerie`: `Cantidad <= 1`). |
| `Cantidad` | int | Piezas totales de este registro (las prestadas cuentan; las perdidas y dadas de baja ya no). No puede ser negativa (`CK_Herramienta_Cantidad`). Una herramienta sin número de serie puede darse de alta con 0 piezas: es el catálogo, y las piezas llegan con una compra. |
| `ValorReposicion` | decimal(10,2) | Cuánto cuesta reponer una pieza; con él se cobran las que se pierden (RF-013). |
| `Version` | rowversion | Token de concurrencia del total de piezas. |
| `Fecha_Adquisicion` | datetime2 | Cuándo se compró. |
| `AreaId` | int, FK, opcional | Área que la tiene. Vacío significa que está en el almacén (Recursos Materiales). |
| `CategoriaId` | int, FK, opcional | Categoría (`Categorias`). |
| `CondicionId` | int, FK | Condición física (`CondicionesHerramienta`). |
| `EstadoActualId` | int, FK | Disponibilidad (`EstadosHerramienta`). |

### CondicionesHerramienta
Catálogo del estado físico de una herramienta. Valores del SRS (RF-005): Buena, Regular, Dañada. Las bases creadas con los datos de ejemplo antiguos conservan además Excelente.

| Columna | Tipo | Descripción |
|---|---|---|
| `Id` | int, PK | Identificador. |
| `Nombre` | varchar(20) | Nombre. |

### EstadosHerramienta
Catálogo de disponibilidad de una herramienta. Valores del SRS (RF-005): Activa, En reparación, Dada de baja. Solo una herramienta `Activa` se presta (RF-012). Las bases antiguas conservan además En Uso.

| Columna | Tipo | Descripción |
|---|---|---|
| `Id` | int, PK | Identificador. |
| `Nombre` | varchar(20) | Nombre. |

### OrdenMateriales
Materiales que gastó una orden. Tabla puente entre órdenes y materiales.

| Columna | Tipo | Descripción |
|---|---|---|
| `Num_Control` | int, PK y FK | Orden (`OrdenesDeTrabajo`). Se borra en cascada con la orden. |
| `MaterialId` | int, PK y FK | Material (`Materiales`). |
| `Cantidad_Utilizada` | int | Cuánto se usó. |

### OrdenHerramientas
Préstamo de una herramienta a un técnico para una orden. Tabla puente con datos propios.

| Columna | Tipo | Descripción |
|---|---|---|
| `Id` | int, PK | Identificador. Una misma orden puede pedir la misma herramienta más de una vez (cada petición es una fila). |
| `Num_Control` | int, FK | Orden (`OrdenesDeTrabajo`). Se borra en cascada con la orden, pero el trigger `TR_OrdenHerramientas_NoBorrar` impide borrar préstamos. |
| `Cod_Herramientas` | int, FK | Herramienta (`Herramientas`). |
| `TecnicoId` | int, FK | Técnico responsable (el de la orden) (`Usuarios`). |
| `Cantidad_Utilizada` | int | Piezas pedidas o prestadas. Mayor que 0. |
| `Estado` | nvarchar(20) | `Solicitada` (el técnico la pidió) → `Prestada` (el Encargado la entregó) → `Devuelta`, o `Perdida` → `Cobrada`; una petición también puede quedar `Rechazada` (también cuando la orden se cierra o cancela antes de la entrega). |
| `FechaPrestamo` | datetime2 | Cuándo se pidió; al entregarse, cuándo salió del almacén. |
| `FechaDevolucion` | datetime2, opcional | Cuándo regresó. |
| `Observaciones` | nvarchar(200), opcional | Notas o motivo del rechazo, de la pérdida o del cobro. |
| `ValorReposicionAlPerder` | decimal(10,2), opcional | Valor de reposición de la pieza cuando se reportó la pérdida: el cobro usa este valor aunque el precio cambie después. La migración `RecuperacionPersistente` lo llenó en las pérdidas anteriores con el valor actual de su herramienta (si era mayor que 0). No se reporta una pérdida ni se cobra si la herramienta no tiene valor de reposición. |
| `MontoCobrado` | decimal(10,2), opcional | Valor de reposición × piezas perdidas (RF-013). |
| `FechaCobro` | datetime2, opcional | Cuándo se cobró. |
| `Version` | rowversion | Token de concurrencia: entregar y rechazar, o devolver y perder, no se pisan. |

### MovimientosInventario
Historial de entradas y salidas del almacén. Sirve de rastro de quién movió qué.

| Columna | Tipo | Descripción |
|---|---|---|
| `Id` | int, PK | Identificador. |
| `Tipo` | nvarchar(10) | `Entrada` o `Salida`. |
| `Cantidad` | int | Mayor que 0 (`CK_MovimientoInventario_Cantidad`). |
| `Fecha` | datetime2 | Cuándo ocurrió. |
| `MaterialId` | int, FK, opcional | Material movido (`Materiales`). |
| `Cod_Herramientas` | int, FK, opcional | Herramienta movida (`Herramientas`). |
| `UsuarioId` | int, FK | Quien hizo el movimiento (`Usuarios`). |
| `CompraId` | int, FK, opcional | Compra recibida de la que viene la entrada (`Compras`, `Restrict`); vacío en los demás movimientos. |

Regla: `CK_MovimientoInventario_Articulo`, el movimiento es de un material o de una herramienta, nunca de ambos ni de ninguno.

### Compras
Compras recibidas en el almacén de Mantenimiento. El proceso de compra (requisición, orden de compra y pago) lo hacen Recursos Materiales y Financieros fuera del sistema; aquí se registra lo que llegó, y cada partida sube la existencia o las piezas en el mismo acto. La registran y consultan el jefe ejecutor y el SUPER_ADMIN (`api/Compras`).

| Columna | Tipo | Descripción |
|---|---|---|
| `Id` | int, PK | Identificador. |
| `FechaRecepcion` | date | Cuándo llegó (no futura, de hasta un año atrás). |
| `Proveedor` | nvarchar(100) | Quién la vendió. |
| `NumeroFactura` | nvarchar(30) | Factura o remisión. |
| `NumeroOrdenCompra` | nvarchar(30), opcional | Orden de compra de Recursos Materiales. |
| `Num_Control` | int, FK, opcional | Orden de trabajo para la que se compró (`OrdenesDeTrabajo`, no cancelada). |
| `Observaciones` | nvarchar(300), opcional | Notas de la recepción. |
| `UsuarioId` | int, FK | Quién la registró (`Usuarios`). |
| `FechaRegistro` | datetime2 | Cuándo se registró. |

Reglas: índice único `IX_Compras_Proveedor_NumeroFactura` (la misma factura del mismo proveedor no se registra dos veces); el trigger `TR_Compras_Inmutable` impide modificarla o borrarla (error 50034). Todas sus llaves son `Restrict`.

### CompraPartidas
Lo que trajo cada compra: un material o una herramienta del catálogo con su cantidad.

| Columna | Tipo | Descripción |
|---|---|---|
| `Id` | int, PK | Identificador. |
| `CompraId` | int, FK | Compra a la que pertenece (`Compras`, `Restrict`). |
| `MaterialId` | int, FK, opcional | Material recibido (`Materiales`). |
| `Cod_Herramientas` | int, FK, opcional | Herramienta que recibe piezas (`Herramientas`; sin número de serie ni dada de baja). |
| `Cantidad` | int | Mayor que 0 (`CK_CompraPartida_Cantidad`). |
| `CostoUnitario` | decimal(12,2), opcional | Si se indica, mayor que 0 (`CK_CompraPartida_Costo`). |

Reglas: `CK_CompraPartida_Articulo`, la partida es de un material o de una herramienta, nunca de ambos ni de ninguno; de 1 a 50 partidas por compra y sin repetir artículo (lo revisa la API); el trigger `TR_CompraPartidas_Inmutable` impide modificarlas o borrarlas (error 50035).

---

## Auditoría

### Bitacora
Registro de quién hizo qué y cuándo con una solicitud u orden. Solo se agregan registros; nunca se editan ni se borran. Es la base del reporte de auditoría.

| Columna | Tipo | Descripción |
|---|---|---|
| `Id` | int, PK | Identificador. |
| `Entidad` | varchar(20) | `Solicitud`, `Orden`, `Usuario`, `Herramienta`, `Material` o `Catalogo`. |
| `Clave` | varchar(20) | Folio de la solicitud o número de control de la orden. No es FK: apunta a una u otra según `Entidad`. |
| `Accion` | nvarchar(40) | Creada, Aprobada por el jefe de área, Aceptada, Rechazada, Cancelada, Técnico asignado, Diagnóstico iniciado, Dictamen emitido, Reparación pausada, Reparación reanudada, Trabajo finalizado, Autorización validada, Visto bueno dado, Orden autorizada, Autorización rechazada, Autorización reabierta, Orden cancelada por rechazo. |
| `Detalle` | nvarchar(500), opcional | Motivo del rechazo u otra nota. |
| `Fecha` | datetime2 | Cuándo ocurrió. |
| `UsuarioId` | int, FK | Quien lo hizo (`Usuarios`). |

Índice en (`Entidad`, `Clave`) para consultar el historial de un folio.

---

## Relaciones principales

- `Usuarios` es el centro del modelo: aparece como solicitante, jefe de área, técnico, aprobador, verificador, autor de dictámenes, de movimientos y de bitácora.
- La mayoría de las llaves foráneas usan `Restrict`: no se puede borrar un registro que otros usan. Borran en cascada: `OrdenMateriales` y `OrdenHerramientas` (con su orden), `Usuarios.RolId`, `Solicitudes.AreaID_Solicitante`, `OrdenesDeTrabajo.TipoServicioId` y `Herramientas.CondicionId` y `EstadoActualId`. Las FK opcionales sin regla explícita (`Usuarios.AreaId`, `Areas.EdificioId`, `Herramientas.AreaId`) quedan con el comportamiento por defecto de EF.
- `OrdenesDeTrabajo.TecnicoIdAsignado`, `Solicitudes.EdificioId` y `Solicitudes.LugarId` son opcionales a propósito: la orden se crea antes de asignar técnico, las solicitudes anteriores no indican edificio y con "Otro" el lugar se escribe en vez de elegirse.
