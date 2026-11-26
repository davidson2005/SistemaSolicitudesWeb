# Autorización de gastos (tramo 4) Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking. David eligió ejecución nativa (la hace Claude en la sesión), con revisor al final.

**Goal:** Que una orden con compra (o una orden externa) pase por validación del jefe ejecutor, visto bueno del subdirector y autorización de Finanzas (partida, monto y cotización) antes de entrar a `EnProceso`, con historial inmutable de cada decisión.

**Architecture:** Servicio nuevo `AutorizacionService` en la capa Application, como `DictamenService` y `EjecucionService`. Dos tablas nuevas de solo inserción (`DecisionesAutorizacion`, `CotizacionesOrden`) protegidas por triggers `INSTEAD OF`; la orden guarda solo la partida y el monto vigentes. `OrdenesVisibles` y los grupos de `Rol` se amplían para `SUBDIR_ADMIN` y `FINANZAS`.

**Tech Stack:** .NET (ASP.NET Core, EF Core con SQL Server), proyectos `SistemaSolicitudesCore`, `SistemaSolicitudesApplication`, `SistemaSolicitudesInfrastructure`, `SolicitudesApiWeb`.

**Spec:** `C:\Users\chich\source\proyectos\SistemaSolicitudesWeb\docs\superpowers\specs\2026-11-25-autorizacion-gastos-design.md`

Raíz del repo (`R`): `C:\Users\chich\source\proyectos\SistemaSolicitudesWeb`. Todas las rutas de abajo son completas.

## Global Constraints

- Partida: exactamente 5 dígitos (`35101`, `35301`); texto, sin catálogo.
- Monto autorizado: mayor a cero, máximo 2 decimales, tope `99,999,999.99`, `decimal(18,2)`; el controlador lo convierte con cultura invariante (punto decimal), igual que `CostoEstimado`.
- Cotización: PDF, JPG o PNG, de 1 byte a 5 MB (`5 * 1024 * 1024`), una por orden, no se borra ni se reemplaza. El tipo se reconoce por el contenido real, nunca por la extensión.
- Motivo: máximo 500 caracteres. Obligatorio al rechazar, reabrir, cancelar y cuando el monto autorizado difiere del `CostoEstimado` del dictamen. `Detalle` de la bitácora mide 500: se recorta.
- Orden externa: nace `Asignada` con `Autorizacion = PorVoBo`; su monto es obligatorio y no pide motivo (no hay costo estimado).
- Tablas: `DecisionesAutorizacion` y `CotizacionesOrden`; triggers `TR_DecisionesAutorizacion_Inmutable` y `TR_CotizacionesOrden_Inmutable`; migración `AutorizacionDeGastos`.
- Roles por paso: `PorValidar` → `JEFE_EJECUTOR`; `PorVoBo` → `SUBDIR_ADMIN`; `PorPresupuesto` → `FINANZAS`; `SUPER_ADMIN` en los tres. Reabrir y Cancelar: `JEFE_EJECUTOR` y `SUPER_ADMIN`.
- Una orden con `Autorizacion` distinta de `NoRequiere` o `Autorizada` jamás llega a `EnProceso`.
- Acuerdos de trabajo de David: las pruebas xUnit se escriben solo cuando él las pida (este plan no las incluye; la verificación es compilar más una comprobación contra SQL Server real); el commit solo cuando él lo pida; revisor al terminar el bloque y una re-revisión; dar siempre rutas completas.
- Migraciones: `dotnet ef migrations add <Nombre> -p SistemaSolicitudesInfrastructure -s SolicitudesApiWeb`. Git en este equipo: `git -c safe.directory=* ...`.

## Review Focus

1. Dos personas actúan a la vez sobre la misma orden (aprobar y rechazar, o aprobar dos veces): gana una, la otra recibe conflicto y solo queda una fila de decisión.
2. Finanzas sube un archivo que no es PDF, JPG ni PNG (HTML con extensión `.pdf`), uno vacío o uno de más de 5 MB: se rechaza con 400 y no queda archivo ni fila.
3. Falla la grabación en la base después de guardar la cotización en disco: el archivo no queda huérfano si está comprobado que no se registró, y la orden no cambia.
4. Partida o monto mal escritos: `3510`, `3510A`, `351011`, monto `0`, `-5`, `1500.505`, `1,500.50`, `100000000` → 400 con mensaje claro.
5. Roles y alcance: un rol sin permiso recibe 403 antes de saber si la orden existe; `SUBDIR_ADMIN` y `FINANZAS` piden una orden fuera de su paso y reciben 404; nadie (ni `TECNICO` ni `JEFE_EJECUTOR`) pausa, finaliza o diagnostica una orden con autorización pendiente o rechazada.

## Mapa de archivos

| Archivo | Responsabilidad |
|---|---|
| `R\SistemaSolicitudesCore\Entidades\Ordenes\DecisionAutorizacion.cs` (nuevo) | Entidad inmutable de una decisión y su enum de resolución |
| `R\SistemaSolicitudesCore\Entidades\Ordenes\CotizacionOrden.cs` (nuevo) | Entidad inmutable de la cotización |
| `R\SistemaSolicitudesCore\Entidades\Ordenes\OrdenDeTrabajo.cs` | `Partida`, `MontoAutorizado`, navegaciones |
| `R\SistemaSolicitudesCore\Entidades\Auditoria\RegistroBitacora.cs` | Acciones nuevas de bitácora |
| `R\SistemaSolicitudesCore\Entidades\Usuarios\Rol.cs` | Grupos de roles nuevos |
| `R\SistemaSolicitudesInfrastructure\Data\Configuraciones\Ordenes\AutorizacionConfiguracion.cs` (nuevo) | Mapeo y checks de las dos tablas nuevas |
| `R\SistemaSolicitudesInfrastructure\Data\Configuraciones\Ordenes\OrdenDeTrabajoConfiguracion.cs` | Token de concurrencia, columnas nuevas |
| `R\SistemaSolicitudesInfrastructure\Data\AplicacionDbContext.cs` y `R\SistemaSolicitudesApplication\Common\Interfaces\IAplicacionDbContext.cs` | `DbSet` nuevos |
| `R\SistemaSolicitudesInfrastructure\Migrations\<fecha>_AutorizacionDeGastos.cs` (generada y editada) | Tablas, columnas, checks, triggers |
| `R\docs\permisos-cuenta-api.sql` | `DENY` de las tablas nuevas |
| `R\SistemaSolicitudesApplication\Common\TipoDocumento.cs` (nuevo) | Detecta PDF, JPG y PNG |
| `R\SistemaSolicitudesApplication\Common\Interfaces\IAlmacenEvidencias.cs` y `R\SistemaSolicitudesInfrastructure\Archivos\AlmacenEvidenciasEnDisco.cs` | Permiten `.pdf` |
| `R\SistemaSolicitudesApplication\Ordenes\OrdenesVisibles.cs` | Qué ven `SUBDIR_ADMIN` y `FINANZAS` |
| `R\SistemaSolicitudesApplication\Ordenes\OrdenService.cs` | La externa nace en `PorVoBo` con su validación implícita |
| `R\SistemaSolicitudesApplication\Ordenes\AutorizacionService.cs` (nuevo) | Toda la lógica del tramo |
| `R\SistemaSolicitudesApplication\Ordenes\AutorizacionDtos.cs` (nuevo) | DTO de entrada y salida |
| `R\SistemaSolicitudesApplication\DependencyInjection.cs` | Registro del servicio |
| `R\SolicitudesApiWeb\Controllers\OrdenesController.cs` y `R\SolicitudesApiWeb\Models\AutorizarOrdenForm.cs` (nuevo) | Rutas |
| `R\docs\diccionario-datos.md` y `R\docs\PlanProyecto.md` | Documentación |

---

### Task 1: Entidades, bitácora y roles (Core)

**Files:**
- Create: `R\SistemaSolicitudesCore\Entidades\Ordenes\DecisionAutorizacion.cs`
- Create: `R\SistemaSolicitudesCore\Entidades\Ordenes\CotizacionOrden.cs`
- Modify: `R\SistemaSolicitudesCore\Entidades\Ordenes\OrdenDeTrabajo.cs` (clase `OrdenDeTrabajo`, junto a `Autorizacion`)
- Modify: `R\SistemaSolicitudesCore\Entidades\Auditoria\RegistroBitacora.cs` (clase `AccionBitacora`)
- Modify: `R\SistemaSolicitudesCore\Entidades\Usuarios\Rol.cs`

**Interfaces:**
- Produces:
  - `enum ResolucionAutorizacion { Aprobada = 1, Rechazada = 2, Reabierta = 3, Cancelada = 4 }` (mismo namespace `SistemaSolicitudesCore.Entidades.Ordenes`).
  - `DecisionAutorizacion` con constructor privado y `static DecisionAutorizacion Crear(int numControl, AutorizacionOrden paso, ResolucionAutorizacion resolucion, int usuarioId, DateTime fecha, string? motivo = null, string? partida = null, decimal? montoAutorizado = null)`; propiedades `Id`, `Num_Control`, `Orden`, `Paso`, `Resolucion`, `UsuarioId`, `Usuario`, `Fecha`, `Motivo`, `Partida`, `MontoAutorizado` (setters privados salvo las navegaciones). `Crear` rechaza con `ArgumentException` un `paso` que no sea `PorValidar`, `PorVoBo`, `PorPresupuesto` o `Rechazada`, y un `motivo` de más de 500 caracteres.
  - `CotizacionOrden` con `const int MaximoBytes = 5 * 1024 * 1024` y `static CotizacionOrden Crear(int numControl, int usuarioId, string nombreArchivo, string tipoContenido, int tamano, string hashSha256, DateTime fecha)`; solo acepta `application/pdf`, `image/jpeg`, `image/png`, tamaño 1 a `MaximoBytes` y hash de 64 caracteres (mismas validaciones que `EvidenciaDictamen.Crear`).
  - En `OrdenDeTrabajo`: `string? Partida`, `decimal? MontoAutorizado`, `ICollection<DecisionAutorizacion> Decisiones`, `CotizacionOrden? Cotizacion`.
  - En `AccionBitacora`: `AutorizacionValidada = "Autorización validada"`, `VistoBuenoDado = "Visto bueno dado"`, `OrdenAutorizada = "Orden autorizada"`, `AutorizacionRechazada = "Autorización rechazada"`, `AutorizacionReabierta = "Autorización reabierta"`, `OrdenCanceladaPorRechazo = "Orden cancelada por rechazo"`.
  - En `Rol`: `ValidanAutorizacion = SuperAdmin + "," + JefeEjecutor`; `DanVistoBueno = SuperAdmin + "," + SubdirAdmin`; `AutorizanGasto = SuperAdmin + "," + Finanzas`; `RechazanAutorizacion = SuperAdmin + "," + JefeEjecutor + "," + SubdirAdmin + "," + Finanzas`; `ResuelvenRechazo = SuperAdmin + "," + JefeEjecutor`; y `VenOrdenes` pasa a incluir `SubdirAdmin` y `Finanzas`.

- [ ] **Step 1: Crear `DecisionAutorizacion` y `ResolucionAutorizacion`** con la firma de arriba, siguiendo el patrón de `Dictamen` (constructor privado, `Crear`, setters privados, comentario de que es evidencia de auditoría que solo se inserta).
- [ ] **Step 2: Crear `CotizacionOrden`** con la firma de arriba, siguiendo `EvidenciaDictamen`.
- [ ] **Step 3: Agregar a `OrdenDeTrabajo`** `Partida`, `MontoAutorizado` (comentario: se llenan cuando Finanzas autoriza), `Decisiones` y `Cotizacion`.
- [ ] **Step 4: Agregar las seis constantes a `AccionBitacora`.** Antes, revisar en `R\SistemaSolicitudesInfrastructure\Data\Configuraciones\Auditoria\RegistroBitacoraConfiguracion.cs` el largo de `Accion`: el texto más largo (`Orden cancelada por rechazo`, 27 caracteres) debe caber.
- [ ] **Step 5: Agregar los grupos a `Rol`** y ampliar `VenOrdenes`.
- [ ] **Step 6: Compilar.** Run: `dotnet build C:\Users\chich\source\proyectos\SistemaSolicitudesWeb\SistemaSolicitudesCore`. Expected: `Build succeeded` sin errores.

---

### Task 2: Mapeo, contexto y migración (Infrastructure)

**Files:**
- Create: `R\SistemaSolicitudesInfrastructure\Data\Configuraciones\Ordenes\AutorizacionConfiguracion.cs`
- Modify: `R\SistemaSolicitudesInfrastructure\Data\Configuraciones\Ordenes\OrdenDeTrabajoConfiguracion.cs`
- Modify: `R\SistemaSolicitudesApplication\Common\Interfaces\IAplicacionDbContext.cs`
- Modify: `R\SistemaSolicitudesInfrastructure\Data\AplicacionDbContext.cs`
- Create (generada): `R\SistemaSolicitudesInfrastructure\Migrations\<fecha>_AutorizacionDeGastos.cs`
- Modify: `R\docs\permisos-cuenta-api.sql`

**Interfaces:**
- Consumes: entidades de la Task 1.
- Produces: `DbSet<DecisionAutorizacion> DecisionesAutorizacion` y `DbSet<CotizacionOrden> CotizacionesOrden` en `IAplicacionDbContext` y `AplicacionDbContext`.

- [ ] **Step 1: Crear `AutorizacionConfiguracion.cs`** con dos clases `IEntityTypeConfiguration` como en `DictamenConfiguracion`:
  - `DecisionAutorizacion` → tabla `DecisionesAutorizacion`, `HasTrigger("TR_DecisionesAutorizacion_Inmutable")`; `Paso` y `Resolucion` como texto (`HasConversion<string>()`, `nvarchar(20)`); `Motivo` `nvarchar(500)`; `Partida` `nvarchar(5)`; `MontoAutorizado` `decimal(18,2)`; FK a la orden y al usuario con `Restrict`; índice en `Num_Control`; check `CK_Decision_Datos`: `[Partida] IS NULL OR [Partida] LIKE '[0-9][0-9][0-9][0-9][0-9]'`.
  - `CotizacionOrden` → tabla `CotizacionesOrden`, `HasTrigger("TR_CotizacionesOrden_Inmutable")`; `NombreArchivo` `varchar(40)` con índice único; `TipoContenido` `varchar(20)` con check `CK_Cotizacion_Tipo` (`IN ('application/pdf','image/jpeg','image/png')`); check `CK_Cotizacion_Tamano` (`BETWEEN 1 AND 5242880`); `HashSha256` `char(64)`; relación uno a uno con la orden (`Orden.Cotizacion`, índice único en `Num_Control`), `Restrict`. Repetir el comentario de `DictamenConfiguracion` sobre `HasTrigger`, los INSERT sin `OUTPUT` y la cuenta que no debe ser `db_owner`.
- [ ] **Step 2: Modificar `OrdenDeTrabajoConfiguracion`:** `Autorizacion` con `.IsConcurrencyToken()`; `Partida` `nvarchar(5)`; `MontoAutorizado` `decimal(18,2)`; checks `CK_Orden_Partida` (mismo patrón de 5 dígitos, o nulo) y `CK_Orden_MontoAutorizado` (`[MontoAutorizado] IS NULL OR [MontoAutorizado] > 0`).
- [ ] **Step 3: Agregar los dos `DbSet`** a la interfaz y a `AplicacionDbContext`.
- [ ] **Step 4: Generar la migración.** Run: `dotnet ef migrations add AutorizacionDeGastos -p C:\Users\chich\source\proyectos\SistemaSolicitudesWeb\SistemaSolicitudesInfrastructure -s C:\Users\chich\source\proyectos\SistemaSolicitudesWeb\SolicitudesApiWeb`. Expected: archivos nuevos en `Migrations` y el snapshot actualizado.
- [ ] **Step 5: Editar la migración generada** siguiendo `20261118043438_DictamenYEvidencias.cs`: después de crear las tablas, dos `migrationBuilder.Sql` con `EXEC(N'CREATE TRIGGER ... INSTEAD OF UPDATE, DELETE AS BEGIN THROW <n>, N''...'', 1; END')`, uno por tabla, con mensaje en español (las decisiones y las cotizaciones son evidencia de auditoría). Elegir números de error que no estén en uso: buscar `THROW 500` en `R\SistemaSolicitudesInfrastructure\Migrations`. En `Down`: primero un `THROW` si ya hay filas en cualquiera de las dos tablas (como `DictamenYEvidencias`), luego `DROP TRIGGER IF EXISTS` y las tablas y columnas.
- [ ] **Step 6: Actualizar `docs\permisos-cuenta-api.sql`:** agregar `EXEC(N'DENY UPDATE, DELETE, ALTER ON OBJECT::dbo.DecisionesAutorizacion TO ' + @q);` y lo mismo para `dbo.CotizacionesOrden`, en el bloque 4, y mencionarlas en su comentario.
- [ ] **Step 7: Compilar.** Run: `dotnet build C:\Users\chich\source\proyectos\SistemaSolicitudesWeb`. Expected: `Build succeeded`. Todavía no se aplica la migración: eso se hace en la Task 8 contra una base temporal y, con permiso de David, contra la local.

---

### Task 3: Archivo de cotización (PDF, JPG o PNG)

**Files:**
- Create: `R\SistemaSolicitudesApplication\Common\TipoDocumento.cs`
- Modify: `R\SistemaSolicitudesApplication\Common\Interfaces\IAlmacenEvidencias.cs`
- Modify: `R\SistemaSolicitudesInfrastructure\Archivos\AlmacenEvidenciasEnDisco.cs`

**Interfaces:**
- Produces: `public static class TipoDocumento { public static (string Tipo, string Extension)? Detectar(byte[] datos); }`. Devuelve `("application/pdf", ".pdf")` si el contenido empieza con `%PDF-` y trae `%%EOF` en sus últimos 1024 bytes; si no, delega en `TipoImagen.Detectar`; si nada coincide, `null`.
- `IAlmacenEvidencias.GuardarAsync(byte[] contenido, string extension)` acepta también `".pdf"`.

- [ ] **Step 1: Crear `TipoDocumento.Detectar`** con la firma de arriba. Dejar el comentario `shortcut: no analiza la estructura del PDF (puede traer scripts o archivos incrustados), por eso se sirve siempre como descarga, con el tipo detectado y nosniff; si se agrega una librería de PDF, validar aquí`.
- [ ] **Step 2: Ampliar el almacén:** el `if` de extensiones de `GuardarAsync`, su mensaje de error y el regex `NombreValido()` pasan a `(jpg|png|pdf)`; actualizar el comentario de `IAlmacenEvidencias.GuardarAsync` (".jpg", ".png" o ".pdf").
- [ ] **Step 3: Compilar.** Run: `dotnet build C:\Users\chich\source\proyectos\SistemaSolicitudesWeb`. Expected: `Build succeeded`.

---

### Task 4: Qué ven los nuevos roles y cómo nace la orden externa

**Files:**
- Modify: `R\SistemaSolicitudesApplication\Ordenes\OrdenesVisibles.cs`
- Modify: `R\SistemaSolicitudesApplication\Ordenes\OrdenService.cs` (`CrearAsync`, líneas ~217-242)

**Interfaces:**
- Consumes: `IAplicacionDbContext.DecisionesAutorizacion`, `OrdenDeTrabajo.Decisiones`, `DecisionAutorizacion.Crear`, `AutorizacionOrden`.
- Produces: `OrdenesVisibles.Para` devuelve, para `Rol.SubdirAdmin`, las órdenes con `Autorizacion == PorVoBo` o con alguna decisión de `Paso == PorVoBo`; para `Rol.Finanzas`, las de `Autorizacion == PorPresupuesto` o con alguna decisión de `Paso == PorPresupuesto`. `CrearAsync` de una orden externa deja `Autorizacion = PorVoBo` y registra la validación implícita.

- [ ] **Step 1: Agregar los dos casos al `switch` de `OrdenesVisibles.Para`** con las condiciones de arriba (consulta única sobre `context.OrdenesDeTrabajo`, sin cargar en memoria). Actualizar su comentario de cabecera.
- [ ] **Step 2: En `CrearAsync`:** la orden nace con `Autorizacion = ejecucion == TipoEjecucion.Externo ? AutorizacionOrden.PorVoBo : AutorizacionOrden.NoRequiere`. En el segundo guardado (el de la bitácora, con el `Num_control` ya conocido) agregar, solo para externas, `DecisionAutorizacion.Crear(orden.Num_control, AutorizacionOrden.PorValidar, ResolucionAutorizacion.Aprobada, usuarioId, Ahora(), "Orden externa: la valida quien la crea.")`, y el `Detalle` de la bitácora de creación pasa a "Orden externa: espera visto bueno del subdirector." para esas órdenes.
- [ ] **Step 3: Compilar.** Run: `dotnet build C:\Users\chich\source\proyectos\SistemaSolicitudesWeb`. Expected: `Build succeeded`.

---

### Task 5: `AutorizacionService`, pasos sin archivo

**Files:**
- Create: `R\SistemaSolicitudesApplication\Ordenes\AutorizacionService.cs`
- Create: `R\SistemaSolicitudesApplication\Ordenes\AutorizacionDtos.cs`

**Interfaces:**
- Consumes: Tasks 1, 2 y 4; `OrdenesVisibles.Para`; `ResultadoServicio` (`Ok`, `Invalido`, `Conflicto`, `Prohibido`, `NoAutorizado`, `NoEncontrado`).
- Produces (en `SistemaSolicitudesApplication.Ordenes`):

```csharp
public interface IAutorizacionService
{
    Task<ResultadoServicio> ValidarAsync(int numControl);
    Task<ResultadoServicio> DarVistoBuenoAsync(int numControl);
    Task<ResultadoServicio> RechazarAsync(int numControl, string? motivo);
    Task<ResultadoServicio> ReabrirAsync(int numControl, string? motivo);
    Task<ResultadoServicio> CancelarAsync(int numControl, string? motivo);
    // Tasks 6:
    Task<ResultadoServicio> PuedeAutorizarAsync(int numControl);
    Task<ResultadoServicio> AutorizarAsync(int numControl, AutorizarOrdenDto datos, byte[] cotizacion);
    Task<ResultadoServicio<AutorizacionDto>> ObtenerAsync(int numControl);
    Task<ResultadoServicio<EvidenciaArchivoDto>> AbrirCotizacionAsync(int numControl);
}
public class AutorizarOrdenDto { public string? Partida { get; set; } public decimal? MontoAutorizado { get; set; } public string? MotivoCambioMonto { get; set; } }
public class MotivoDto { public string? Motivo { get; set; } }
public class AutorizacionDto { /* NumControl, Autorizacion (texto), Partida, MontoAutorizado, CostoEstimado, Cotizacion (EvidenciaDto o null), Decisiones: lista de { Paso, Resolucion, Usuario (nombre completo), Fecha, Motivo, Partida, MontoAutorizado } */ }
```

Cada método con rol: sesión con `Id` (si no, `NoAutorizado` con el mensaje de sesión anterior); permiso por rol antes de tocar la base (`Prohibido` si no); orden con `OrdenesVisibles.Para` (si no, `NoEncontrado`); estado de autorización correcto (si no, `Conflicto`); cambios de la orden, la `DecisionAutorizacion` y el `RegistroBitacora` en un solo `SaveChangesAsync`; `DbUpdateConcurrencyException` → `Conflicto` ("La orden cambió mientras la actualizabas…"); otro `DbUpdateException` → registrar con `ILogger` y `Conflicto` genérico. Mismo estilo que `EjecucionService`.

Reglas por método:

| Método | Rol | Requiere `Autorizacion` | Efecto en la orden | Decisión (`Paso`, `Resolucion`) | Acción de bitácora |
|---|---|---|---|---|---|
| `ValidarAsync` | `JefeEjecutor`, `SuperAdmin` | `PorValidar` | `Autorizacion = PorVoBo` | `PorValidar`, `Aprobada` | `AutorizacionValidada` |
| `DarVistoBuenoAsync` | `SubdirAdmin`, `SuperAdmin` | `PorVoBo` | `Autorizacion = PorPresupuesto` | `PorVoBo`, `Aprobada` | `VistoBuenoDado` |
| `RechazarAsync` | el rol del paso en que está (más `SuperAdmin`) | `PorValidar`, `PorVoBo` o `PorPresupuesto` | `Autorizacion = Rechazada`, `Estado` igual | el paso en que estaba, `Rechazada`, motivo | `AutorizacionRechazada` |
| `ReabrirAsync` | `JefeEjecutor`, `SuperAdmin` | `Rechazada` | `PorValidar` si la orden es interna, `PorVoBo` si es externa | `Rechazada`, `Reabierta`, motivo | `AutorizacionReabierta` |
| `CancelarAsync` | `JefeEjecutor`, `SuperAdmin` | `Rechazada` | `Estado = Cancelada`; `Autorizacion` queda `Rechazada` | `Rechazada`, `Cancelada`, motivo | `OrdenCanceladaPorRechazo` |

El motivo (Rechazar, Reabrir, Cancelar) es obligatorio y de máximo 500 caracteres (`Invalido` si no). `Rechazar` comprueba primero que el rol esté en `Rol.RechazanAutorizacion` (sin consultar la base) y, con la orden cargada, que sea el rol del paso actual o `SuperAdmin`.

- [ ] **Step 1: Crear `AutorizacionDtos.cs`** con los tres tipos de la sección Interfaces (los de lectura se usan en la Task 6; definirlos ya).
- [ ] **Step 2: Crear `AutorizacionService`** con constructor `(IAplicacionDbContext context, TimeProvider reloj, IUsuarioActual usuario, IAlmacenEvidencias almacen, ILogger<AutorizacionService> logger)`, `Ahora()` como en los otros servicios, un método privado `CargarOrdenAsync(int numControl, params AutorizacionOrden[] pasosValidos)` que haga las comprobaciones comunes, y los cinco métodos de la tabla. `PuedeAutorizarAsync`, `AutorizarAsync`, `ObtenerAsync` y `AbrirCotizacionAsync` pueden quedar con `throw new NotImplementedException()` hasta la Task 6 (la interfaz ya los declara).
- [ ] **Step 3: Registrar** `services.AddScoped<IAutorizacionService, AutorizacionService>();` en `R\SistemaSolicitudesApplication\DependencyInjection.cs`.
- [ ] **Step 4: Compilar.** Run: `dotnet build C:\Users\chich\source\proyectos\SistemaSolicitudesWeb`. Expected: `Build succeeded`.

---

### Task 6: Autorizar con cotización y consultas

**Files:**
- Modify: `R\SistemaSolicitudesApplication\Ordenes\AutorizacionService.cs`

**Interfaces:**
- Consumes: `TipoDocumento.Detectar`, `IAlmacenEvidencias`, `CotizacionOrden.Crear`, `EvidenciaArchivoDto` (ya existe en `R\SistemaSolicitudesApplication\Ordenes\DictamenDtos.cs`).
- Produces: las cuatro firmas de la Task 5 marcadas "Tasks 6".

Reglas:

- `PuedeAutorizarAsync(numControl)`: rol `Finanzas` o `SuperAdmin`, orden visible, `Autorizacion == PorPresupuesto`. No lee archivos. Devuelve `Ok` o el error.
- `AutorizarAsync(numControl, datos, cotizacion)`: las mismas comprobaciones, más estas validaciones (todas `Invalido` antes de guardar nada): `Partida` (recortada) exactamente 5 dígitos; `MontoAutorizado` mayor a cero, máximo 2 decimales y no mayor a `99_999_999.99m` (misma regla que `CostoValido` de `DictamenService`); si la orden tiene dictamen con `CostoEstimado` y el monto es distinto, `MotivoCambioMonto` obligatorio (máximo 500); la cotización pesa entre 1 byte y `CotizacionOrden.MaximoBytes` y `TipoDocumento.Detectar` no devuelve `null`.
- Guardado: igual que `DictamenService.EmitirDictamenAsync`: `GuardarAsync` del almacén primero, hash SHA-256 en hexadecimal minúsculas, y un solo `SaveChangesAsync` con: `orden.Partida`, `orden.MontoAutorizado`, `orden.Autorizacion = Autorizada`, `orden.Estado = EnProceso`, la `CotizacionOrden`, la `DecisionAutorizacion` (`PorPresupuesto`, `Aprobada`, partida, monto, motivo) y la bitácora `OrdenAutorizada` con `Detalle` "Partida …; monto …" más el motivo si lo hubo, recortado a 500. Si falla el guardado, descartar el archivo con la misma lógica de `DescartarSiNoSeGuardoAsync` (conservarlo si no se puede comprobar), y traducir `DbUpdateConcurrencyException` y `LlaveDuplicadaException` a `Conflicto`.
- `ObtenerAsync(numControl)`: `NoEncontrado` si la orden no es visible para el usuario; devuelve estado de autorización, partida, monto, `CostoEstimado` del dictamen (para que la pantalla precargue el monto), datos de la cotización (sin ruta del archivo) y todas las decisiones en orden cronológico con el nombre completo de quien decidió.
- `AbrirCotizacionAsync(numControl)`: orden visible y con cotización; abre con `_almacen.AbrirAsync`; si hay fila pero no archivo, `_logger.LogError` y `NoEncontrado`, como `AbrirFotoAsync`.

- [ ] **Step 1: Implementar `PuedeAutorizarAsync` y `AutorizarAsync`** con las reglas de arriba, reutilizando el helper de la Task 5.
- [ ] **Step 2: Implementar `ObtenerAsync` y `AbrirCotizacionAsync`.**
- [ ] **Step 3: Compilar.** Run: `dotnet build C:\Users\chich\source\proyectos\SistemaSolicitudesWeb`. Expected: `Build succeeded` y ningún `NotImplementedException` restante (buscar con Grep).

---

### Task 7: Rutas de la API

**Files:**
- Create: `R\SolicitudesApiWeb\Models\AutorizarOrdenForm.cs`
- Modify: `R\SolicitudesApiWeb\Controllers\OrdenesController.cs`

**Interfaces:**
- Consumes: `IAutorizacionService`, `Rol.ValidanAutorizacion`, `Rol.DanVistoBueno`, `Rol.AutorizanGasto`, `Rol.RechazanAutorizacion`, `Rol.ResuelvenRechazo`.
- Produces: `AutorizarOrdenForm { string? Partida; string? MontoAutorizado; string? MotivoCambioMonto; IFormFile? Cotizacion }` (el monto llega como texto, como `CostoEstimado` en `EmitirDictamenForm`), y las rutas:

| Ruta | `[Authorize(Roles = ...)]` | Cuerpo |
|---|---|---|
| `PUT api/Ordenes/{n}/Autorizacion/Validar` | `Rol.ValidanAutorizacion` | ninguno |
| `PUT api/Ordenes/{n}/Autorizacion/VistoBueno` | `Rol.DanVistoBueno` | ninguno |
| `POST api/Ordenes/{n}/Autorizacion/Autorizar` | `Rol.AutorizanGasto` | multipart: `partida`, `montoAutorizado`, `motivoCambioMonto`, `cotizacion` |
| `PUT api/Ordenes/{n}/Autorizacion/Rechazar` | `Rol.RechazanAutorizacion` | `MotivoDto` |
| `PUT api/Ordenes/{n}/Autorizacion/Reabrir` | `Rol.ResuelvenRechazo` | `MotivoDto` |
| `PUT api/Ordenes/{n}/Autorizacion/Cancelar` | `Rol.ResuelvenRechazo` | `MotivoDto` |
| `GET api/Ordenes/{n}/Autorizacion` | (los de la clase) | ninguno |
| `GET api/Ordenes/{n}/Autorizacion/Cotizacion` | (los de la clase) | ninguno |

- [ ] **Step 1: Crear `AutorizarOrdenForm`** al estilo de `R\SolicitudesApiWeb\Models\EmitirDictamenForm.cs`.
- [ ] **Step 2: Inyectar `IAutorizacionService`** en el constructor de `OrdenesController` y agregar las ocho acciones. `Autorizar` sigue el patrón de `EmitirDictamen`: `[RequestSizeLimit]` y `[RequestFormLimits(MultipartBodyLengthLimit = ...)]` con una constante de 6 MB, `[EnableRateLimiting("dictamen")]`, llamar primero a `PuedeAutorizarAsync`, rechazar con 400 si falta la cotización, leerla con `LeerConTopeAsync(archivo, CotizacionOrden.MaximoBytes)`, convertir el monto con `decimal.TryParse(..., NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, ...)` y el mismo mensaje de error del costo (adaptado a "monto"), y llamar a `AutorizarAsync`. Los `[HttpPut]` con `MotivoDto` usan `datos?.Motivo`.
- [ ] **Step 3: La acción de la cotización** responde como `FotoDelDictamen` (cabeceras `X-Content-Type-Options: nosniff`, `Cache-Control: private, no-store`, `Content-Security-Policy: default-src 'none'; sandbox`) pero un PDF se devuelve como descarga (`File(contenido, tipo, $"cotizacion-orden-{numControl}.pdf")`) y una imagen en línea.
- [ ] **Step 4: Agregar comentarios de ruta** en el estilo del controlador (una línea por acción con su cuerpo).
- [ ] **Step 5: Compilar.** Run: `dotnet build C:\Users\chich\source\proyectos\SistemaSolicitudesWeb`. Expected: `Build succeeded`, 0 errores.

---

### Task 8: Verificación real y documentación

**Files:**
- Modify: `R\docs\diccionario-datos.md`
- Modify: `R\docs\PlanProyecto.md`
- Temporal (no va al repo): una base `SistemaSolicitudes_Prueba` y su carpeta de evidencias

- [ ] **Step 1: Pedir permiso a David** para aplicar la migración a la base local `SistemaSolicitudes` (acuerdo: las migraciones se aplican a la base local cuando él lo autoriza). Mientras tanto, trabajar solo con la base temporal.
- [ ] **Step 2: Crear la base temporal** con la migración: `dotnet ef database update -p C:\Users\chich\source\proyectos\SistemaSolicitudesWeb\SistemaSolicitudesInfrastructure -s C:\Users\chich\source\proyectos\SistemaSolicitudesWeb\SolicitudesApiWeb --connection "<cadena de la base local con Database=SistemaSolicitudes_Prueba>"`. Expected: `Done.` y las dos tablas nuevas con sus triggers (`SELECT name FROM sys.triggers WHERE name LIKE 'TR_%Inmutable'`).
- [ ] **Step 3: Triggers.** En la base temporal, con un INSERT desde el `DbContext` real (script o proyecto temporal) comprobar que se puede insertar una decisión y una cotización y que un `UPDATE` y un `DELETE` fallan con el mensaje del trigger. Hacerlo dentro de una transacción con rollback.
- [ ] **Step 4: HTTP real contra la base temporal** (API arrancada con la cadena y `Evidencias:Ruta` apuntando a una carpeta temporal; usuarios temporales con roles `JEFE_EJECUTOR`, `SUBDIR_ADMIN`, `FINANZAS`, `TECNICO` y `SOLICITANTE`, tokens reales por `api/Auth`). Cubrir:
  - Camino B interno: dictamen con compra → `Validar` → `VistoBueno` → `Autorizar` (PDF real) → la orden queda `EnProceso` / `Autorizada`, con 3 decisiones, partida y monto guardados.
  - Orden externa: nace `PorVoBo`/`Asignada` con una decisión implícita; `VistoBueno` → `Autorizar` → `EnProceso`.
  - Rechazo por Finanzas → `Rechazar` sin motivo da 400; con motivo, `Rechazada`; `Reabrir` interna da `PorValidar` y externa `PorVoBo`; `Cancelar` deja `Estado = Cancelada`.
  - Los cinco puntos de Review Focus: doble petición simultánea (dos `VistoBueno` a la vez: uno 200 y otro 409, una sola fila), archivo falso `.pdf` con HTML, vacío y de 6 MB (400, sin archivo en la carpeta), partidas y montos inválidos (400), 403 sin rol, 404 fuera de su paso, y `Pausa`/`Finalizar`/`Diagnostico` sobre órdenes con autorización pendiente o rechazada (409 o 403/404, nunca 200).
  - Visibilidad: `SUBDIR_ADMIN` y `FINANZAS` solo listan las órdenes de su paso o con decisión suya; ven el dictamen y sus fotos.
- [ ] **Step 5: Borrar** la base temporal, su carpeta de evidencias y cualquier script temporal.
- [ ] **Step 6: Documentar:** en `R\docs\diccionario-datos.md` agregar `DecisionesAutorizacion`, `CotizacionesOrden`, `Partida` y `MontoAutorizado`; en `R\docs\PlanProyecto.md` marcar el tramo 4 como hecho, quitar la línea de las externas que no llegan a `EnProceso` y anotar lo no probado (pantallas por rol, correos).
- [ ] **Step 7: Revisor.** Lanzar un revisor (subagente, solo con las herramientas que use) sobre todos los cambios del bloque; corregir lo que encuentre y pedir una re-revisión. Avisar a David lo que quedó sin probar. No hacer commit hasta que David lo pida.

---

## Self-review

- **Cobertura del spec:** flujo y permisos (Tasks 4, 5, 6), externa en `PorVoBo` con validación implícita (4), datos y migración (1, 2), cotización PDF/JPG/PNG (3, 6), rutas (7), visibilidad de los dos roles (1, 4), bitácora (1, 5, 6), `permisos-cuenta-api.sql` (2), documentación (8). Los cinco "calls" del spec están en las reglas (SUPER_ADMIN en los tres pasos, cotización, motivos, partida, reapertura por tipo de orden).
- **Consistencia de tipos:** `ResolucionAutorizacion`, `DecisionAutorizacion.Crear`, `CotizacionOrden.Crear`, `IAutorizacionService` y los grupos de `Rol` se definen en las Tasks 1 y 5 y se usan con los mismos nombres en 2, 4, 6 y 7.
- **Proporción:** sin cuerpos de métodos; solo firmas, valores del spec y comandos.
- **Pruebas:** no hay tareas de xUnit por acuerdo con David; la Task 8 las reemplaza con verificación contra SQL Server real, como en los tramos 3b y 3c. Si David las pide, van como una tarea final sobre `AutorizacionService` con la base en memoria (patrón de `EjecucionServiceTests.cs`).
