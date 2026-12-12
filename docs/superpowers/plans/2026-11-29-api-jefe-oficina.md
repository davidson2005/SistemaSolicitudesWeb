# API para el jefe de oficina: plan de implementación

> **Para quien ejecute:** SUB-SKILL REQUERIDA: usar superpowers:executing-plans (inline) para implementar este plan tarea por tarea. Los pasos usan casillas (`- [ ]`).

**Goal:** tres consultas de solo lectura en la API de órdenes (filtro por estado, detalle de una orden y carga de los técnicos) para las pantallas del jefe de oficina.

**Architecture:** lógica nueva en `OrdenService`, DTOs en `OrdenDtos.cs`, tres rutas en `OrdenesController`; mismas reglas de visibilidad (`OrdenesVisibles`) y de permisos por rol que el resto del controlador.

**Tech Stack:** ASP.NET Core (net10.0), EF Core, xUnit con base en memoria.

**Spec:** `docs\superpowers\specs\2026-11-29-api-jefe-oficina-design.md`

## Global Constraints

Rutas relativas a `C:\Users\chich\source\proyectos\SistemaSolicitudesWeb\`.

- Comentarios y mensajes en español. Mensajes de error exactos: `Estado no válido: X.` y `No existe la orden N.`
- Sin migraciones ni cambios en `OrdenesVisibles`.
- Mensajes de commit en español, sin línea `Co-Authored-By`; nunca incluir `.vscode\` ni `Scripts\crear-perfil-vscode.ps1`; no hacer push.
- Pruebas: `dotnet test SistemaSolicitudes.Tests --filter "FullyQualifiedName~<Clase>"` y al cerrar cada tarea la suite completa. Parar la API y la Web antes de compilar.

## Review Focus

1. `estado` con mayúsculas distintas, con espacios alrededor de la coma, con un valor vacío entre comas (`PorAsignar,,Asignada`), con un número (`1`) o repetido: se espera filtrar bien o responder 400, nunca 500 ni "todas". (Task 1.)
2. Una orden que el rol no ve (el técnico pidiendo la de otro): 404 igual que una que no existe. (Task 2.)
3. Una orden externa o sin técnico en el detalle: `Tecnico` y `TecnicoId` nulos, sin fallar. (Task 2.)
4. Un técnico inactivo o con órdenes cerradas, canceladas o `FinalizadaTecnico`: no cuenta como carga y el inactivo no aparece. (Task 3.)
5. Un rol sin permiso llamando a `CargaTecnicos` desde el servicio: Prohibido, sin consultar la base. (Task 3.)

---

### Task 1: Filtro por estado en `GET api/Ordenes`

**Files:**
- Modify: `SistemaSolicitudesApplication\Ordenes\OrdenService.cs` (`FiltroOrdenes`, `ListarAsync`)
- Modify: `SolicitudesApiWeb\Controllers\OrdenesController.cs` (comentario de la ruta `Listar`)
- Test: `SistemaSolicitudes.Tests\Application\OrdenServiceTests.cs`

**Interfaces:**
- Produces: `FiltroOrdenes.Estado: string?` (nombres de `EstadoOrden` separados por coma); `ListarAsync` devuelve `Invalido("Estado no válido: X.")` si algún nombre no existe.

- [ ] **Step 1: escribir las pruebas que fallan** en `OrdenServiceTests` (con `Preparar()`: orden 1 `PorAsignar`, 2 `Asignada`, 3 `EnProceso`, 4 `Asignada` externa): `ListarFiltraPorUnEstado` (`Estado = "PorAsignar"` → `[1]`); `ListarFiltraPorVariosEstadosSinImportarMayusculasNiEspacios` (`" asignada , PORASIGNAR "` → `[4, 2, 1]`, total 3); `ListarConUnEstadoQueNoExisteEsInvalido` (`"Inventado"` y `"1"` y `"PorAsignar,,Asignada"` → `TipoError.Invalido` y mensaje `Estado no válido: Inventado.` para el primero); `ListarSinEstadoDevuelveTodas` (vacío y solo espacios → 4); y el filtro respeta lo que el rol ve (`Preparar(Rol.Tecnico, Tecnico5)` con `Estado = "EnProceso"` → vacío, porque la 3 es del técnico 6).
- [ ] **Step 2: correr y ver que fallan.** `dotnet test SistemaSolicitudes.Tests --filter "FullyQualifiedName~OrdenServiceTests"` → FALLA (no existe `FiltroOrdenes.Estado`).
- [ ] **Step 3: implementar** `Estado` en `FiltroOrdenes` y en `ListarAsync`: partir por coma, recortar, rechazar vacíos, resolver cada nombre contra `Enum.GetNames<EstadoOrden>()` sin distinguir mayúsculas (un número no coincide), y aplicar `Where(o => estados.Contains(o.Estado))`. Actualizar el comentario de la ruta en el controlador con el parámetro nuevo.
- [ ] **Step 4: correr** el mismo filtro de pruebas → pasan.
- [ ] **Step 5: commit.** `git add SistemaSolicitudesApplication SolicitudesApiWeb SistemaSolicitudes.Tests` y `git commit -m "API: filtro por estado en la lista de órdenes"`.

### Task 2: Detalle de una orden

**Files:**
- Modify: `SistemaSolicitudesApplication\Ordenes\OrdenDtos.cs` (`OrdenDetalleDto`)
- Modify: `SistemaSolicitudesApplication\Ordenes\OrdenService.cs` (`IOrdenService.ObtenerDetalleAsync`)
- Modify: `SolicitudesApiWeb\Controllers\OrdenesController.cs` (`GET {numControl:int}`)
- Test: `SistemaSolicitudes.Tests\Application\OrdenServiceTests.cs` (el `Preparar()` suma un rol Solicitante, un área, un edificio, un usuario solicitante y una solicitud por orden con `Solicitud.Crear`), `SistemaSolicitudes.Tests\Controladores\PermisosDeControladoresTests.cs`

**Interfaces:**
- Produces: `Task<ResultadoServicio<OrdenDetalleDto>> ObtenerDetalleAsync(int numControl)`; ruta `Ordenes.Detalle`; `OrdenDetalleDto` con los campos de la spec.

- [ ] **Step 1: escribir las pruebas que fallan.** En `OrdenServiceTests`: `ElDetalleTraeLaOrdenYLosDatosDeSuSolicitud` (orden 1: folio, estado `PorAsignar`, `TrabajoARealizar = "Trabajo 1"`, `Solicitante`, `Area`, `Edificio`, `LugarFalla`, `DescripcionSolicitud`; `Tecnico` y `TecnicoId` nulos); `ElDetalleDeUnaOrdenConTecnicoTraeSuNombreYSuId` (orden 2: `"Ana Pérez"`, `Tecnico5`); `ElDetalleDeUnaOrdenExternaNoTraeTecnicoYTraeElProveedor` (orden 4: `ProveedorExterno = "ACME"`, `Tecnico` nulo); `ElDetalleDeUnaOrdenSinEdificioTraeEdificioYLugarNulos`; `UnTecnicoNoVeElDetalleDeLaOrdenDeOtro` (`Preparar(Rol.Tecnico, Tecnico5)`, orden 3 → `TipoError.NoEncontrado`, igual que `ObtenerDetalleAsync(99)`); `ElSolicitanteNoVeNingunDetalle` (`Rol.Solicitante` → `NoEncontrado`); los tres jefes (`SuperAdmin`, `JefeEjecutor`, `JefeOficina`) lo ven. En `PermisosDeControladoresTests`: `["Ordenes.Detalle"] = VenOrdenes` en la tabla y `"Ordenes.Detalle"` en el arreglo `consultas` de `ElSubdirectorYFinanzasSoloEntranAAutorizacionYALoQueNecesitanParaDecidir`.
- [ ] **Step 2: correr y ver que fallan** (`OrdenServiceTests` y `PermisosDeControladoresTests`).
- [ ] **Step 3: implementar** `OrdenDetalleDto`, `ObtenerDetalleAsync` (consulta sobre `Visibles()`, proyección con los nombres como en `SolicitudService.ObtenerDetalleAsync`; no incluir `ContactoProveedor`, partida, monto ni decisiones) y la acción `Detalle(int numControl)` en el controlador (`[HttpGet("{numControl:int}")]`, sin `[Authorize]` propio: hereda `VenOrdenes`).
- [ ] **Step 4: correr** `OrdenServiceTests` y `PermisosDeControladoresTests` → pasan.
- [ ] **Step 5: commit.** `"API: detalle de una orden de trabajo"`.

### Task 3: Carga de los técnicos

**Files:**
- Modify: `SistemaSolicitudesApplication\Ordenes\OrdenDtos.cs` (`CargaTecnicoDto`)
- Modify: `SistemaSolicitudesApplication\Ordenes\OrdenService.cs` (`IOrdenService.ListarCargaTecnicosAsync`)
- Modify: `SolicitudesApiWeb\Controllers\OrdenesController.cs` (`GET CargaTecnicos`)
- Test: `SistemaSolicitudes.Tests\Application\OrdenServiceTests.cs`, `SistemaSolicitudes.Tests\Controladores\PermisosDeControladoresTests.cs`

**Interfaces:**
- Produces: `Task<ResultadoServicio<List<CargaTecnicoDto>>> ListarCargaTecnicosAsync()`; `CargaTecnicoDto { int TecnicoId; string Nombre; int OrdenesAbiertas }`; ruta `Ordenes.CargaTecnicos`.

- [ ] **Step 1: escribir las pruebas que fallan.** En `OrdenServiceTests` (técnicos activos: 5 "Ana Pérez" con la orden 2 `Asignada`; 6 "Beto Ruiz" con la 3 `EnProceso`; 7 "Inés Baja" inactiva): `LaCargaListaALosTecnicosActivosConSusOrdenesAbiertas` (`[(5, "Ana Pérez", 1), (6, "Beto Ruiz", 1)]` en ese orden; el 7 no aparece); `LaCargaNoCuentaOrdenesCerradasCanceladasNiFinalizadas` (agregar al técnico 5 órdenes `Cerrada`, `Cancelada` y `FinalizadaTecnico` → sigue en 1; con `EnDiagnostico` y `EnPausa` sube a 3); `UnTecnicoSinOrdenesApareceConCero`; `LaCargaSoloLaPidenLosRolesQueAsignanTecnico` (`Theory`: `SuperAdmin`, `JefeEjecutor`, `JefeOficina` → éxito; `Tecnico`, `Solicitante`, `JefeAreaSolicitante`, `SubdirAdmin`, `Finanzas`, `null` → `TipoError.Prohibido`). En `PermisosDeControladoresTests`: `["Ordenes.CargaTecnicos"] = Roles(Rol.SuperAdmin, Rol.JefeEjecutor, Rol.JefeOficina)`.
- [ ] **Step 2: correr y ver que fallan.**
- [ ] **Step 3: implementar** `CargaTecnicoDto`, `ListarCargaTecnicosAsync` (el rol se comprueba primero y sin consultar la base; una sola consulta sobre `Usuarios` activos con rol `TECNICO`, ordenados por nombre y apellido, con el conteo de sus órdenes en `Asignada`, `EnDiagnostico`, `EnProceso` y `EnPausa`) y la acción `CargaTecnicos()` con `[HttpGet("CargaTecnicos")]` y `[Authorize(Roles = Rol.AsignanTecnico)]`.
- [ ] **Step 4: correr** `OrdenServiceTests` y `PermisosDeControladoresTests` → pasan.
- [ ] **Step 5: commit.** `"API: carga de trabajo de los técnicos"`.

### Task 4: Verificación con SQL Server, revisor y memoria

- [ ] **Step 1: suite completa** `dotnet test SistemaSolicitudes.Tests` → 0 fallos.
- [ ] **Step 2: verificar contra SQL Server real** (la consulta de carga y el filtro `estado` con varios nombres deben traducirse): levantar la API local, entrar como `jefe.oficina` de prueba (ver nota) o como `admin@sistemas.edu.mx` y pedir `GET api/Ordenes?estado=PorAsignar,Asignada`, `GET api/Ordenes/{n}` y `GET api/Ordenes/CargaTecnicos`; todas deben responder 200 con datos coherentes y sin errores en el log de la API. Parar la API.
- [ ] **Step 3: revisor** `caveman:cavecrew-reviewer` en solo lectura (solo Read, Grep, Glob y Bash con `git diff/show/log/status`) sobre el rango del tramo; resolver bugs reales con prueba primero.
- [ ] **Step 4: memoria** (`pantallas-web-por-rol`, `estado-sesion-2026-11-18`, `MEMORY.md`): los tres endpoints nuevos, sus formas y el estado del tramo del jefe de oficina.

## Autocomprobación

- **Cobertura de la spec:** metas 1, 2 y 3 → Tasks 1, 2 y 3; antimetas (404 sin pistas, no exponer autorización, `estado` raro no da 500) → Review Focus 1, 2 y 5 y las pruebas de cada tarea; tabla de permisos → Tasks 2 y 3.
- **Consistencia de tipos:** `OrdenDetalleDto`, `CargaTecnicoDto`, `ObtenerDetalleAsync` y `ListarCargaTecnicosAsync` se nombran igual en el servicio, el controlador y las pruebas.
