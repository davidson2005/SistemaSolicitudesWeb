# Acciones del técnico (pausar, reanudar, finalizar) Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** El técnico asignado puede pausar, reanudar y finalizar su orden, con registro en la bitácora de quién y cuándo.

**Architecture:** Un servicio nuevo `EjecucionService` (opción B del diseño) con tres métodos que repiten el patrón de `DictamenService.IniciarDiagnosticoAsync`: sesión con `Id`, rol `Tecnico`, orden visible y propia, estado válido, cambio de estado, registro de bitácora, guardado con control de concurrencia. El controlador solo recibe la petición y llama al servicio.

**Tech Stack:** .NET, ASP.NET Core Web API, EF Core (SQL Server). Ruta raíz: `C:\Users\chich\source\proyectos\SistemaSolicitudesWeb`.

**Spec:** `C:\Users\chich\source\proyectos\SistemaSolicitudesWeb\docs\superpowers\specs\2026-11-25-acciones-tecnico-design.md`. Un cambio respecto al diseño: la columna `TrabajoRealizado` era `nvarchar(200)`, así que hay una migración que la amplía a `nvarchar(1000)` (decisión de David, 2026-11-25).

## Global Constraints

- Pausar: solo desde `EnProceso` a `EnPausa`; `motivo` obligatorio, máximo 500 caracteres, va en `Detalle` de la bitácora (`nvarchar(500)`).
- Reanudar: solo desde `EnPausa` a `EnProceso`; sin datos.
- Finalizar: solo desde `EnProceso` a `FinalizadaTecnico`; `trabajoRealizado` obligatorio, máximo 1000 caracteres, se guarda en `OrdenDeTrabajo.TrabajoRealizado`.
- Solo el técnico asignado (`TecnicoIdAsignado == _usuario.Id`) con rol `Rol.Tecnico`. El jefe no ejecuta estas acciones.
- Acciones de bitácora: `Reparación pausada`, `Reparación reanudada`, `Trabajo finalizado`.
- La bitácora `Detalle` mide 500: en Finalizar NO se copia el trabajo realizado a la bitácora (puede medir 1000).
- Sin pruebas xUnit (acuerdo vigente: solo cuando David lo pida). No tocar `C:\Users\chich\source\proyectos\SistemaSolicitudesWeb\SistemaSolicitudes.Tests` ni correr `dotnet test`.
- No aplicar migraciones ni hacer commit hasta que David lo pida. Los commits dejan fuera `.vscode/` y `Scripts/crear-perfil-vscode.ps1`. Git: `git -c safe.directory=* ...`.
- Comentarios en español, en el estilo de los archivos vecinos (explican el porqué, una línea).
- Fuera de alcance: órdenes externas, consumo de inventario, botón "iniciar reparación".

## Review Focus

Sin pruebas escritas, el revisor (Task 4) comprueba cada línea leyendo el código:

- Un técnico pide pausar/finalizar la orden de otro técnico: debe salir `404` como si no existiera (lo garantiza `OrdenesVisibles.Para`) y nunca cambiar nada.
- Doble clic en Pausar o dos pestañas: la segunda petición no debe duplicar la bitácora; devuelve conflicto (token de concurrencia de `Estado`).
- Motivo o trabajo realizado de solo espacios, o con 501 / 1001 caracteres tras recortar: `400`, sin cambiar la orden.
- Finalizar con la orden en `EnPausa`: conflicto con mensaje "reanuda primero", no finaliza.
- Orden externa o sin técnico, o en `Asignada`/`EnDiagnostico` (camino B por autorizar): conflicto, nunca llega a `EnProceso` por aquí.

---

## File Structure

- Modify: `C:\Users\chich\source\proyectos\SistemaSolicitudesWeb\SistemaSolicitudesCore\Entidades\Auditoria\RegistroBitacora.cs` (3 constantes en `AccionBitacora`)
- Modify: `C:\Users\chich\source\proyectos\SistemaSolicitudesWeb\SistemaSolicitudesInfrastructure\Data\Configuraciones\Ordenes\OrdenDeTrabajoConfiguracion.cs:14` (`nvarchar(1000)`)
- Create: migración `AmpliarTrabajoRealizado` en `C:\Users\chich\source\proyectos\SistemaSolicitudesWeb\SistemaSolicitudesInfrastructure\Migrations\`
- Modify: `C:\Users\chich\source\proyectos\SistemaSolicitudesWeb\SistemaSolicitudesApplication\Ordenes\OrdenDtos.cs` (2 DTOs de entrada)
- Create: `C:\Users\chich\source\proyectos\SistemaSolicitudesWeb\SistemaSolicitudesApplication\Ordenes\EjecucionService.cs`
- Modify: `C:\Users\chich\source\proyectos\SistemaSolicitudesWeb\SistemaSolicitudesApplication\DependencyInjection.cs:25`
- Modify: `C:\Users\chich\source\proyectos\SistemaSolicitudesWeb\SolicitudesApiWeb\Controllers\OrdenesController.cs`
- Modify (si menciona el largo): `C:\Users\chich\source\proyectos\SistemaSolicitudesWeb\docs\diccionario-datos.md`

---

### Task 1: Datos: acciones de bitácora y columna ampliada

**Files:**
- Modify: `SistemaSolicitudesCore\Entidades\Auditoria\RegistroBitacora.cs` (clase `AccionBitacora`, después de `DictamenEmitido`)
- Modify: `SistemaSolicitudesInfrastructure\Data\Configuraciones\Ordenes\OrdenDeTrabajoConfiguracion.cs:14`
- Create: migración `AmpliarTrabajoRealizado`

**Interfaces:**
- Produces: `AccionBitacora.ReparacionPausada = "Reparación pausada"`, `AccionBitacora.ReparacionReanudada = "Reparación reanudada"`, `AccionBitacora.TrabajoFinalizado = "Trabajo finalizado"` (todas `const string`). Columna `Ordenes.TrabajoRealizado` de 1000.

- [ ] **Step 1: Agregar las tres constantes `const string` a `AccionBitacora` con los textos exactos de arriba.**

- [ ] **Step 2: Cambiar `TrabajoRealizado` a `HasColumnType("nvarchar(1000)")` en `OrdenDeTrabajoConfiguracion.cs:14`.**

- [ ] **Step 3: Generar la migración sin aplicarla**

Run (desde `C:\Users\chich\source\proyectos\SistemaSolicitudesWeb`): `dotnet ef migrations add AmpliarTrabajoRealizado -p SistemaSolicitudesInfrastructure -s SolicitudesApiWeb`
Expected: `Done.` y un archivo nuevo `*_AmpliarTrabajoRealizado.cs` en `Migrations\`.

- [ ] **Step 4: Revisar la migración generada**

El `Up` debe contener solo un `AlterColumn` de `TrabajoRealizado` a `nvarchar(1000)` (nullable, sin otros cambios) y el `Down` el regreso a 200. Si trae más cambios, el modelo y el snapshot están desfasados: detenerse y avisar a David. Nota: el `Down` falla si ya hay textos de más de 200 caracteres; es lo esperado, se deja así.

- [ ] **Step 5: Compilar**

Run: `dotnet build C:\Users\chich\source\proyectos\SistemaSolicitudesWeb\SistemaSolicitudesWeb.sln` (si el nombre de la solución es otro, usar el `.sln` de la raíz)
Expected: `Build succeeded` con 0 errores.

---

### Task 2: `EjecucionService`

**Files:**
- Modify: `SistemaSolicitudesApplication\Ordenes\OrdenDtos.cs` (agregar los dos DTOs al final del namespace, junto a `AsignarTecnicoDto`)
- Create: `SistemaSolicitudesApplication\Ordenes\EjecucionService.cs`
- Modify: `SistemaSolicitudesApplication\DependencyInjection.cs:25`

**Interfaces:**
- Consumes: `IAplicacionDbContext` (`OrdenesDeTrabajo`, `Bitacora`, `SaveChangesAsync`), `TimeProvider`, `IUsuarioActual` (`Id: int?`, `Rol`), `OrdenesVisibles.Para(_context, _usuario)`, `RegistroBitacora.Crear(entidad, clave, accion, usuarioId, fecha, detalle)`, `ResultadoServicio` (`Ok`, `NoAutorizado`, `Prohibido`, `NoEncontrado`, `Conflicto`, `Invalido`), las constantes de Task 1.
- Produces:
  - `public class PausarOrdenDto { public string Motivo { get; set; } = string.Empty; }` y `public class FinalizarOrdenDto { public string TrabajoRealizado { get; set; } = string.Empty; }` en `OrdenDtos.cs`, sin atributos de validación (el servicio valida y recorta).
  - `public interface IEjecucionService { Task<ResultadoServicio> PausarAsync(int numControl, string motivo); Task<ResultadoServicio> ReanudarAsync(int numControl); Task<ResultadoServicio> FinalizarAsync(int numControl, string trabajoRealizado); }` y `public class EjecucionService : IEjecucionService`, mismo archivo.

- [ ] **Step 1: Crear `EjecucionService.cs` con constructor `(IAplicacionDbContext context, TimeProvider reloj, IUsuarioActual usuario)`, constantes privadas `MaximoMotivo = 500` y `MaximoTrabajoRealizado = 1000`, y el mismo mensaje de sesión anterior que `DictamenService` ("Tu sesión es anterior a este cambio. Vuelve a iniciar sesión.").**

- [ ] **Step 2: Helper privado `CargarOrdenPropiaAsync(int numControl, EstadoOrden estadoEsperado, string mensajeEstado)` que devuelve `(ResultadoServicio? Error, OrdenDeTrabajo? Orden, int UsuarioId)`**

Mismo orden de comprobaciones que `ValidarOrdenParaDictamenAsync` en `DictamenService.cs:83`: sesión con `Id` (`NoAutorizado`), rol `Rol.Tecnico` (`Prohibido`), orden por `OrdenesVisibles.Para(...).FirstOrDefaultAsync` (`NoEncontrado($"No existe la orden {numControl}.")`), `TecnicoIdAsignado == usuarioId` (`Prohibido`), estado igual a `estadoEsperado` (`Conflicto(mensajeEstado)`). El permiso va antes de consultar la base.

- [ ] **Step 3: Helper privado `GuardarAsync()` que llama `SaveChangesAsync` y convierte `DbUpdateConcurrencyException` en `ResultadoServicio.Conflicto("La orden cambió mientras la actualizabas. Actualiza la lista e inténtalo de nuevo.")`; si no, `ResultadoServicio.Ok()`.**

- [ ] **Step 4: Implementar `PausarAsync`**

Recorta `motivo`; vacío o más de 500: `Invalido` (mensajes "Escribe el motivo de la pausa." / "El motivo no puede pasar de 500 caracteres."). Validar el texto antes de leer la base. Estado esperado `EnProceso`, mensaje "Solo se puede pausar una orden en proceso." Cambia a `EnPausa`; bitácora `AccionBitacora.ReparacionPausada` con el motivo como detalle.

- [ ] **Step 5: Implementar `ReanudarAsync`**

Estado esperado `EnPausa`, mensaje "Solo se puede reanudar una orden en pausa." Cambia a `EnProceso`; bitácora `ReparacionReanudada`, sin detalle.

- [ ] **Step 6: Implementar `FinalizarAsync`**

Recorta `trabajoRealizado`; vacío o más de 1000: `Invalido` ("Describe el trabajo realizado." / "El trabajo realizado no puede pasar de 1000 caracteres."). Estado esperado `EnProceso`; el mensaje de estado debe decir "Solo se puede finalizar una orden en proceso. Si está en pausa, reanúdala primero." Asigna `orden.TrabajoRealizado` y `Estado = FinalizadaTecnico`; bitácora `TrabajoFinalizado` sin detalle (el texto puede pasar de 500).

- [ ] **Step 7: Agregar los dos DTOs a `OrdenDtos.cs` y registrar `services.AddScoped<IEjecucionService, EjecucionService>();` justo después de la línea de `IDictamenService` en `DependencyInjection.cs:25`.**

- [ ] **Step 8: Compilar**

Run: `dotnet build C:\Users\chich\source\proyectos\SistemaSolicitudesWeb\SistemaSolicitudesApplication`
Expected: `Build succeeded`, 0 errores y 0 advertencias nuevas.

---

### Task 3: Rutas en `OrdenesController`

**Files:**
- Modify: `SolicitudesApiWeb\Controllers\OrdenesController.cs` (constructor y 3 acciones nuevas; ponerlas después de `EmitirDictamen`/antes de `ObtenerDictamen`, o al final antes de `AsignarTecnico`, junto a las otras acciones del técnico)

**Interfaces:**
- Consumes: `IEjecucionService` y los DTOs de Task 2; `.ComoRespuesta()` ya existente.
- Produces: `PUT api/Ordenes/{numControl:int}/Pausa` con cuerpo `{ motivo }`, `PUT api/Ordenes/{numControl:int}/Reanudar`, `PUT api/Ordenes/{numControl:int}/Finalizar` con cuerpo `{ trabajoRealizado }`; las tres con `[Authorize(Roles = Rol.Tecnico)]`.

- [ ] **Step 1: Inyectar `IEjecucionService _ejecucionService` en el constructor y agregar las tres acciones `Pausar`, `Reanudar`, `Finalizar` (cada una `return (await _ejecucionService.XAsync(...)).ComoRespuesta();`), con un comentario de ruta y cuerpo encima, como el de `IniciarDiagnostico`.**

- [ ] **Step 2: Compilar la API**

Run: `dotnet build C:\Users\chich\source\proyectos\SistemaSolicitudesWeb\SolicitudesApiWeb`
Expected: `Build succeeded`, 0 errores.

---

### Task 4: Revisión, documentación y cierre

**Files:**
- Modify (solo si dice 200): `docs\diccionario-datos.md`
- Modify: memoria `C:\Users\chich\.claude\projects\C--Users-chich-source-proyectos-SistemaSolicitudesWeb\memory\estado-sesion-2026-11-18.md` y `rutas-del-proyecto.md`

- [ ] **Step 1: Lanzar el revisor** (`caveman:cavecrew-reviewer`, solo con las herramientas que use) sobre los archivos de las Tasks 1 a 3 y las cinco líneas de Review Focus.

- [ ] **Step 2: Resolver todos los hallazgos, también los menores, y volver a lanzar el revisor sobre las correcciones.** Si una corrección toca el modelo, regenerar la migración (borrarla con `dotnet ef migrations remove` mientras no esté aplicada).

- [ ] **Step 3: Buscar en `docs\diccionario-datos.md` y `docs\modelo-bd.sql` si dicen 200 para `TrabajoRealizado`; corregir a 1000.**

- [ ] **Step 4: Actualizar la memoria**: en `estado-sesion-2026-11-18.md` anotar el 3c hecho (sin commitear, migración `AmpliarTrabajoRealizado` sin aplicar) y los siguientes pasos; en `rutas-del-proyecto.md` agregar `EjecucionService.cs` y `DependencyInjection.cs` (ya conocida) y quitar "Por confirmar".

- [ ] **Step 5: Reportar a David** qué quedó, qué no se probó (no hay pruebas ni se corrió el endpoint con token) y esperar su orden para aplicar la migración y commitear.

- [ ] **Step 6 (solo cuando David lo pida): commit**

```bash
git -c safe.directory=* add docs/superpowers SistemaSolicitudesCore SistemaSolicitudesApplication SistemaSolicitudesInfrastructure SolicitudesApiWeb
git -c safe.directory=* commit -m "Acciones del técnico: pausar, reanudar y finalizar la orden"
```
Expected: el commit no incluye `.vscode/` ni `Scripts/crear-perfil-vscode.ps1`; añadir la línea `Co-Authored-By` que indique el sistema.
