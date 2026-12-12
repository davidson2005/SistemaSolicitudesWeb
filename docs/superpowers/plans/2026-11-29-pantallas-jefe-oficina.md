# Pantallas del jefe de oficina: plan de implementación

> **Para quien ejecute:** SUB-SKILL REQUERIDA: usar superpowers:executing-plans (inline) para implementar este plan tarea por tarea. Los pasos usan casillas (`- [ ]`).

**Goal:** el rol `JEFE_OFICINA` entra a la Web, asigna técnico a las órdenes internas (con la carga de cada técnico a la vista), ve su equipo y las órdenes cerradas.

**Architecture:** controlador mínimo `JefeOficinaController` (solo devuelve vistas) y vistas, JavaScript y CSS propios sobre el proxy `/Proxy/...`, igual que el solicitante y el jefe de área. La lógica pura va en `asignacion.js` (probada con `node:test`); lo que toca el DOM se verifica a mano en el navegador.

**Tech Stack:** ASP.NET Core MVC (net10.0), Bootstrap 5.3.3, JavaScript sin dependencias, xUnit y `node:test` (corre dentro de `dotnet test`).

**Spec:** `docs\superpowers\specs\2026-11-29-pantallas-jefe-oficina-design.md` (aprobada por David el 2026-11-29). API: `docs\superpowers\specs\2026-11-29-api-jefe-oficina-design.md`. Receta y decisiones previas: memoria `pantallas-web-por-rol`.

## Global Constraints

Rutas relativas a `C:\Users\chich\source\proyectos\SistemaSolicitudesWeb\`; la Web es `SistemaSolicitudesWeb\`, las pruebas `SistemaSolicitudes.Tests\`.

- Todo texto de la API se escribe con `textContent`; nunca `innerHTML`, `outerHTML`, `insertAdjacentHTML` ni `document.write`.
- Ningún script de vista usa `bootstrap` mientras se carga; se toma dentro de una función, al abrir: `bootstrap.Modal.getOrCreateInstance(el)`.
- Ningún botón que pueda tener el foco usa `disabled`: `aria-disabled="true"` + clase `disabled`, y el listener ignora el clic.
- Navegador mínimo: Chrome o Edge 120. Sin scroll horizontal a 360, 768 y 1280 px; objetivos táctiles de 40 px (44 con `pointer: coarse`, variable `--sol-objetivo`).
- Estados de la API como nombre del enum: orden `PorAsignar`, `Asignada`, `EnDiagnostico`, `EnProceso`, `EnPausa`, `FinalizadaTecnico`, `Cerrada`, `Cancelada`. `OrdenListaDto` (camelCase en JSON): `numControl`, `tipoGestion`, `tipoServicio`, `tecnico`, `proveedorExterno`, `fechaRealizacion`, `estado`, `prioridad`, `fechaVerificacion`. `OrdenDetalleDto`: `numControl`, `folioSolicitud`, `estado`, `tipoGestion`, `programa`, `prioridad`, `ejecucion`, `tipoServicio`, `trabajoARealizar`, `trabajoRealizado`, `tecnicoId`, `tecnico`, `proveedorExterno`, `fechaRealizacion`, `diasEstimados`, `solicitante`, `area`, `edificio`, `lugarFalla`, `descripcionSolicitud`. `CargaTecnicoDto`: `tecnicoId`, `nombre`, `ordenesAbiertas`.
- Mensajes de commit en español, sin línea `Co-Authored-By`. Nunca incluir `.vscode\` ni `Scripts\crear-perfil-vscode.ps1`. No hacer push.
- Pruebas: `dotnet test SistemaSolicitudes.Tests --filter "FullyQualifiedName~<Clase>"`; JavaScript: `node --test SistemaSolicitudes.Tests/Web/Js`; al cerrar cada tarea la suite completa. Parar la API y la Web antes de compilar.

## Review Focus

1. Doble clic (o Enter repetido) en "Asignar" manda dos peticiones: se espera una sola. (Task 2: `unaALaVez` ya está probada en `resolucion.test.js`; Task 3 la usa y se verifica en el navegador.)
2. "Asignar" sin técnico elegido: se espera que no salga ninguna petición y que el error se vea. (Task 3.)
3. Orden que otra persona ya movió (404/409): se espera el mensaje de la API y recargar la lista. (Task 3, reutiliza `debeRecargar`.)
4. No hay técnicos activos: se espera un aviso claro y nada que asignar. (Task 2: `ordenarPorCarga([])`; Task 3.)
5. Órdenes externas en la lista de la API: no se espera verlas ni poder asignarlas. (Task 2: `esExterna`.)
6. Texto de la API con HTML en nombres o trabajo a realizar: se espera verlo literal. (Task 2: `sinInnerHTML` cubre `js\JefeOficina`.)

---

### Task 1: Habilitar el rol (destino, menú, controlador, vistas esqueleto)

**Files:**
- Modify: `SistemaSolicitudesWeb\Constantes\Roles.cs` (`Destinos`)
- Modify: `SistemaSolicitudesWeb\Services\Menu\MenuPorRol.cs`
- Create: `SistemaSolicitudesWeb\Controllers\JefeOficina\JefeOficinaController.cs`
- Create: `SistemaSolicitudesWeb\Views\JefeOficina\_ViewStart.cshtml` (igual que `Views\JefeArea\_ViewStart.cshtml`), `AsignarTecnico.cshtml`, `MiEquipo.cshtml`, `Terminadas.cshtml` (esqueletos con `<h2>` y `ViewData["Title"]`)
- Test: `SistemaSolicitudes.Tests\Web\MenuPorRolTests.cs`, `SistemaSolicitudes.Tests\Web\IntegracionWebTests.cs`

**Interfaces:**
- Produces: `Roles.Destinos[Roles.JefeOficina] == ("AsignarTecnico", "JefeOficina")`; `JefeOficinaController.AsignarTecnico()`, `.MiEquipo()`, `.Terminadas()` (GET, `IActionResult`, `VistaPantalla()`); menú con `Controlador`/`Accion`: `("JefeOficina","AsignarTecnico")` "Asignar técnico", `("JefeOficina","MiEquipo")` "Mi equipo", `("JefeOficina","Terminadas")` "Terminadas", más `CambiarContrasena`.

- [ ] **Step 1: escribir las pruebas que fallan.** `MenuPorRolTests`: `ElJefeDeOficinaVeAsignarMiEquipoTerminadasYCambiarContrasenaSinBuscador` y `ElJefeDeOficinaTienePantallaYSuControladorExigeSoloEseRol` (misma forma que las del jefe de área). `IntegracionWebTests` (con `WebDePrueba(rolConSesion: Roles.JefeOficina)`): `[Theory] UnJefeDeOficinaAbreSusPantallas` (`/JefeOficina/AsignarTecnico`, `/MiEquipo`, `/Terminadas` → 200); `[Theory] UnJefeDeOficinaNoEntraALasPantallasDeOtrosRoles` (`/Admin/Solicitudes`, `/Solicitante/MisSolicitudes`, `/JefeArea/PorAprobar` → 302 a `/Login/Index`); `[Theory] LosDemasRolesNoEntranALasPantallasDelJefeDeOficina` (rol `SOLICITANTE` y rol `JEFE_AREA_SOLICITANTE`, cada uno con las tres rutas → 302 a `/Login/Index`).
- [ ] **Step 2: correr y ver que fallan** (no existe `JefeOficinaController`). Expected: error de compilación o FALLA.
- [ ] **Step 3: implementar** `JefeOficinaController : ControladorPantalla` con `[Authorize(Roles = Roles.JefeOficina)]`, `Destinos`, `MenuPorRol.Para` (`Buscador: false`, íconos `bi-person-check`, `bi-people`, `bi-check2-circle`) y las vistas esqueleto.
- [ ] **Step 4: correr** `FullyQualifiedName~MenuPorRolTests|FullyQualifiedName~IntegracionWebTests` → pasan (incluida `NingunaOpcionApuntaAUnaAccionInexistente`).
- [ ] **Step 5: commit.** `git add SistemaSolicitudesWeb SistemaSolicitudes.Tests` y `git commit -m "Jefe de oficina: rol habilitado con su menú, controlador y pantallas vacías"`.

### Task 2: Lógica pura de asignación (`asignacion.js`) y vigilancias

**Files:**
- Create: `SistemaSolicitudesWeb\wwwroot\js\JefeOficina\asignacion.js` (patrón de `js\JefeArea\resolucion.js`: IIFE, `window.Asignacion` y `module.exports`)
- Test: `SistemaSolicitudes.Tests\Web\Js\asignacion.test.js`
- Modify: `SistemaSolicitudes.Tests\Web\Js\sinInnerHTML.test.js` y `sinBootstrapAlCargar.test.js` (agregar la carpeta `JefeOficina`; en el segundo, `Asignacion: global` al entorno comodín)

**Interfaces (producen; las usa la Task 3):**
- `esExterna(orden: { proveedorExterno?: string | null }): boolean`: `true` si `proveedorExterno` es un texto no vacío.
- `ordenarPorCarga(tecnicos: { tecnicoId, nombre, ordenesAbiertas }[]): typeof tecnicos`: copia ordenada por `ordenesAbiertas` ascendente y, a igualdad, por `nombre` (`localeCompare('es')`); no modifica el arreglo recibido.
- `idsConMenosCarga(tecnicos): number[]`: los `tecnicoId` con el mínimo de `ordenesAbiertas`; `[]` si la lista está vacía. Si todos tienen la misma carga y hay más de uno, también devuelve todos (la etiqueta "Menos carga" solo se pone cuando la carga difiere: ver `hayUnoConMenosCarga`).
- `hayUnoConMenosCarga(tecnicos): boolean`: `true` solo si hay al menos dos técnicos y el mínimo es menor que el máximo.
- `porcentajeDeCarga(abiertas: number, maximo: number): number`: entero de 0 a 100 (`maximo <= 0` → 0; nunca pasa de 100).
- `textoAsignada(numControl: number, nombre: string): string`: `"Orden 12 asignada a Ana Pérez."`

- [ ] **Step 1: escribir las pruebas que fallan** (`node:test`, con los valores de arriba): una por función y, además, `esExterna({proveedorExterno: ''})`, `({proveedorExterno: '   '})`, `({})`, `({proveedorExterno: null})` → `false` y `({proveedorExterno: 'ACME'})` → `true`; `ordenarPorCarga([])` → `[]` y no muta la entrada; `ordenarPorCarga` con empate ordena por nombre (`Ana` antes que `Beto`); `idsConMenosCarga` con empate en el mínimo devuelve ambos ids y con `[]` devuelve `[]`; `hayUnoConMenosCarga` es `false` con 0 o 1 técnico y con cargas iguales, `true` con cargas distintas; `porcentajeDeCarga(3, 6) === 50`, `(0, 0) === 0`, `(7, 6) === 100`, `(1, 3) === 33`. Extender las dos vigilancias a la carpeta nueva (fallan por no existir `js\JefeOficina` si no se crea antes: crear la carpeta con el archivo del paso 3).
- [ ] **Step 2: correr y ver que fallan.** `node --test SistemaSolicitudes.Tests/Web/Js` → FALLA (no existe `asignacion.js`).
- [ ] **Step 3: implementar** `asignacion.js` con esas firmas.
- [ ] **Step 4: correr** `node --test SistemaSolicitudes.Tests/Web/Js` → todo pasa.
- [ ] **Step 5: commit.** `"Jefe de oficina: lógica de asignación probada y vigilancias extendidas"`.

### Task 3: Pantalla "Asignar técnico"

**Files:**
- Modify: `SistemaSolicitudesWeb\Views\JefeOficina\AsignarTecnico.cshtml`
- Create: `SistemaSolicitudesWeb\wwwroot\js\JefeOficina\AsignarTecnico.js`, `SistemaSolicitudesWeb\wwwroot\css\JefeOficina\JefeOficina.css`
- Test: `SistemaSolicitudes.Tests\Web\IntegracionWebTests.cs`

**Interfaces:**
- Consume: `Asignacion.*` (Task 2); `Resolucion.unaALaVez`, `.siguienteFolio(folios: string[], resuelto: string)`, `.debeRecargar(status)` de `js\JefeArea\resolucion.js`; `AvisoError.mostrarError(caja, mensaje, reintentar, { enfocar })` / `ocultarError(caja, destino)`; `apiClient.get/put`.
- Produce: vista con ids `vistaAsignar` (raíz, `data-vista="lista"|"detalle"`), `resumenOrdenes` (`role="status"`), filtros `.Sol-Filtro` con `data-estado` `PorAsignar` (`aria-pressed="true"`) y `Asignada`, `listaOrdenes`, `estadoLista` (`tabindex="-1"`), `avisoError`, `avisoResultado` (`role="status"`, presente y vacío), `detalleVacio` (`tabindex="-1"`), `detalleContenido`, `btnVolverLista`, `detTitulo` (`tabindex="-1"`), `detFolio`, `detTrabajo`, `detServicio`, `detGestion`, `detPrioridad`, `detLugar`, `detSolicitante`, `detDescripcion`, `detCargando`, `detError`, `formAsignar` con `listaTecnicos` (radios `name="tecnico"` `required`, `data-error="errTecnico"`), `errTecnico`, `sinTecnicos`, `btnAsignar`.

- [ ] **Step 1: escribir la prueba de integración que falla.** `UnJefeDeOficinaAbreAsignarTecnicoConSusControles`: el HTML contiene los ids de arriba; `data-estado="PorAsignar"` y `data-estado="Asignada"`; `role="status"` en `avisoResultado` sin `d-none`; los `<script src>` de `js/Solicitante/aviso.js`, `js/Solicitante/avance.js`, `js/JefeArea/resolucion.js` y `js/JefeOficina/asignacion.js` aparecen antes que el de `js/JefeOficina/AsignarTecnico.js`.
- [ ] **Step 2: correr y ver que falla** (la vista es un esqueleto).
- [ ] **Step 3: implementar la vista, el CSS y `AsignarTecnico.js`** con esta conducta:
  - Carga de la lista: `GET /Proxy/Ordenes` con `{ pagina: 1, tamanoPagina: 50, estado: <filtro>, orden: 'antiguas' }`; valida la forma (`Array.isArray(datos)`, `Number.isInteger(total)`) con un mensaje en español; descarta con `Asignacion.esExterna`; `resumenOrdenes` dice "N órdenes por asignar" / "N órdenes asignadas" ("No hay órdenes por asignar." / "No hay órdenes asignadas." en cero). Cada fila: "Orden #N", tipo de servicio, tipo de mantenimiento, prioridad y, si la tiene, el técnico actual.
  - Detalle: `GET /Proxy/Ordenes/{n}` con un `AbortController` por selección y la guarda `vigente()`; llena con `textContent`; `detLugar` = edificio y lugar; falla del detalle: `AvisoError` con "Reintentar" en `detError`, el botón Asignar bloqueado mientras no cargue.
  - Técnicos: `GET /Proxy/Ordenes/CargaTecnicos` (una vez por carga de pantalla y otra tras cada asignación); lista ordenada con `Asignacion.ordenarPorCarga`, cada uno un radio con nombre, "N órdenes abiertas" (singular "1 orden abierta") y una barra con `Asignacion.porcentajeDeCarga`; la etiqueta "Menos carga" va en `Asignacion.idsConMenosCarga` solo si `hayUnoConMenosCarga`; si el detalle trae `tecnicoId`, ese radio viene marcado. Sin técnicos: `sinTecnicos` visible ("No hay técnicos activos para asignar."), sin radios, Asignar bloqueado.
  - Asignar: `Resolucion.unaALaVez` alrededor de `apiClient.put('/Proxy/Ordenes/{n}/Tecnico', { tecnicoId })`; sin técnico elegido no hay petición (el `required` nativo marca el campo y el foco va al primer radio; `aria-invalid`/`aria-describedby` con `:user-invalid`, como el motivo de "Por aprobar"). Éxito: en el filtro "Por asignar" la orden sale de la lista, se elige `Resolucion.siguienteFolio` (de los números como texto), se anuncia `Asignacion.textoAsignada` en `avisoResultado` y el foco va al título del detalle (o a `detalleVacio`/`estadoLista` en teléfono, como `PorAprobar.js`); en "Asignadas" la fila queda con el técnico nuevo. Error de la API: `e.message` en `avisoError`; si `Resolucion.debeRecargar(e.status)`, recarga la lista y la carga. Con una acción en vuelo no se cambia de orden ni de filtro.
  - Disposición y accesibilidad como "Por aprobar": contenedor `JA-Maestro` (lista y detalle lado a lado en ancho; alternan en teléfono con `btnVolverLista`); `Navegacion.js`: cancelar peticiones de la visita anterior con `window.__asignarCancelar`.
- [ ] **Step 4: correr** `FullyQualifiedName~IntegracionWebTests` y `node --test SistemaSolicitudes.Tests/Web/Js` → pasan (`sinBootstrapAlCargar` y `sinInnerHTML` cubren el script nuevo).
- [ ] **Step 5: commit.** `"Jefe de oficina: pantalla Asignar técnico con la carga de cada técnico"`.

### Task 4: Pantallas "Mi equipo" y "Terminadas"

**Files:**
- Modify: `SistemaSolicitudesWeb\Views\JefeOficina\MiEquipo.cshtml`, `Terminadas.cshtml`
- Create: `SistemaSolicitudesWeb\wwwroot\js\JefeOficina\MiEquipo.js`, `Terminadas.js`
- Modify: `SistemaSolicitudesWeb\wwwroot\css\JefeOficina\JefeOficina.css`
- Test: `SistemaSolicitudes.Tests\Web\IntegracionWebTests.cs`

**Interfaces:**
- Consume: `Asignacion.porcentajeDeCarga`, `AvisoError`, `Paginacion.estado(respuesta)`, `Avance.textoOrden`/`textoDias`, `apiClient.get`.
- Produce: "Mi equipo" con `vistaMiEquipo`, `tbodyEquipo`, `estadoLista`, `avisoError`, tabla con `<caption>` y roles explícitos; "Terminadas" con `vistaTerminadas`, `tbodyTerminadas`, `estadoLista`, `avisoError`, `paginacion`, `paginacionTexto`, `btnAnterior`, `btnSiguiente`, `modalDetalle` (con `detFolio`, `detCargando`, `detError`, `detDatos`, `detTrabajo`, `detRealizado`, `detTecnico`, `detSolicitante`, `detLugar`, `detServicio`, `detFechas`).

- [ ] **Step 1: escribir las pruebas de integración que fallan.** `UnJefeDeOficinaAbreMiEquipoConSuTabla` (`<caption`, `<table role="table"`, `role="columnheader"`, `id="tbodyEquipo"`, scripts `aviso.js` y `asignacion.js` antes de `MiEquipo.js`) y `UnJefeDeOficinaAbreTerminadasConSuTablaYSuDetalle` (`<caption`, `id="tbodyTerminadas"`, `id="modalDetalle"`, los ids del paginador, scripts `aviso.js`, `paginacion.js` y `avance.js` antes de `Terminadas.js`).
- [ ] **Step 2: correr y ver que fallan.**
- [ ] **Step 3: implementar.** "Mi equipo": `GET /Proxy/Ordenes/CargaTecnicos`; tabla Técnico, Carga (barra con porcentaje relativo al máximo y el número en texto), "Órdenes abiertas" en número; ordenada como `ordenarPorCarga` inverso (más cargado primero); vacío: "No hay técnicos activos."; responsiva con las clases `.Sol-Tabla`/`@container` de `Solicitante.css`; errores con `AvisoError` y Reintentar. "Terminadas": `GET /Proxy/Ordenes` con `{ pagina, tamanoPagina: 10, estado: 'Cerrada', orden: 'recientes' }`; columnas Orden (`#N`), Servicio, Técnico (o proveedor), Cerrada (`fechaVerificacion`), Tipo de mantenimiento; detalle en modal con `GET /Proxy/Ordenes/{n}` (trabajo a realizar, trabajo realizado, técnico o proveedor, quién pidió, lugar, fechas, días estimados con `Avance.textoDias`); mismas reglas que el Historial del jefe de área (paginador con `aria-disabled`, `pagina = respuesta.pagina`, controlador por apertura, foco devuelto al abrir y cerrar con `hidden.bs.modal`, modal tomado con `getOrCreateInstance` al abrir, Reintentar).
- [ ] **Step 4: correr** `FullyQualifiedName~IntegracionWebTests` y `node --test SistemaSolicitudes.Tests/Web/Js` → pasan.
- [ ] **Step 5: commit.** `"Jefe de oficina: pantallas Mi equipo y Terminadas"`.

### Task 5: Usuario y órdenes de prueba, y verificación en el navegador

**Files:**
- Create: `Scripts\DatosPruebaJefeOficina.sql` (va en el commit, como `DatosPruebaJefeArea.sql`)

- [ ] **Step 1: crear el usuario.** Script idempotente con `USE [SistemaSolicitudes]` y la guarda de que exista el usuario semilla `tecnico.perez@sistemas.edu.mx`: usuario `jefe.oficina@sistemas.edu.mx`, rol `JEFE_OFICINA`, área igual a la de ese técnico, contraseña de prueba en texto plano (la API la convierte a hash al arrancar), `DebeCambiarContrasena = 0`. Correrlo con `sqlcmd -S localhost -E -C -f 65001 -i Scripts/DatosPruebaJefeOficina.sql`. No repetir la contraseña en el chat.
- [ ] **Step 2: levantar la API y la Web** (`dotnet run --no-launch-profile` con `ASPNETCORE_URLS="https://localhost:7286;http://localhost:5048"` y `"https://localhost:7086;http://localhost:5231"`) y esperar a que respondan.
- [ ] **Step 3: crear órdenes `PorAsignar`** con la API real como jefe ejecutor (`encargado@sistemas.edu.mx`): aceptar (`PUT api/Solicitudes/{folio}/Aceptar`) 3 solicitudes pendientes (crear antes las que falten como `agarcia`/jefe de prueba, quedan `Pendiente` las de un jefe) y generar su orden (`POST api/Ordenes`, `ejecucion: "Interno"`, sin `tecnicoId`, con un `tipoServicioId` del catálogo, `trabajoARealizar` con algo de HTML como `<b>`, y una con prioridad `Urgente`), más una orden externa (con proveedor) para ver que no aparece.
- [ ] **Step 4: recorrer como el jefe de oficina** con capturas (no solo medidas) a 360, 768 y 1280 px con un `<iframe>` del ancho (con `transform: scale(...)` para ver el ancho completo): asignar una `PorAsignar` (sale de la lista, aviso, siguiente), asignar sin elegir (0 peticiones), doble clic (una petición), cambiar el técnico de una `Asignada`, una orden movida por otra persona (mensaje y recarga: se simula con una petición `PUT` que responda 409), "Mi equipo", "Terminadas" con detalle y el foco en cada caso; consola sin errores.
- [ ] **Step 5: corregir lo que salga**, con prueba primero cuando sea lógica pura, y volver a verificar.
- [ ] **Step 6: parar la API y la Web.** Commit con el script y las correcciones: `"Jefe de oficina: usuario de prueba y correcciones de la prueba en navegador"`.

### Task 6: Revisor, suite completa y memoria

- [ ] **Step 1:** `dotnet test SistemaSolicitudes.Tests` completo → 0 fallos.
- [ ] **Step 2:** `caveman:cavecrew-reviewer` en solo lectura (solo Read, Grep, Glob y Bash con `git show/diff/log/status`) sobre el rango del tramo, con el Review Focus de este plan; resolver los bugs reales y los riesgos, con prueba primero cuando sea lógica pura.
- [ ] **Step 3:** memoria (`pantallas-web-por-rol`, `estado-sesion-2026-11-18`, `MEMORY.md`): jefe de oficina hecho, archivos, decisiones, usuario de prueba y cómo recrearlo, deuda.
- [ ] **Step 4:** commit final si quedó algo. El push lo hace David.

## Autocomprobación

- **Cobertura de la spec:** metas 1 y 5 (Task 1), 2 (Tasks 2 y 3), 3 y 4 (Task 4), 6 (Tasks 3, 4 y 5); no metas respetadas (sin fecha de visita, herramientas, "Agregar técnico", PDF); antimetas en el Review Focus y las tareas 3 y 5.
- **Consistencia de tipos:** `Asignacion.*` se define en la Task 2 con esos nombres y se usa igual en las Tasks 3 y 4; los ids de la Task 3 son los que verifica su prueba de integración.
