# Áreas y jefes (SUPER_ADMIN), vista sin conectar — Plan de implementación

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Pantalla "Áreas y jefes" del SUPER_ADMIN: tabla con el árbol de áreas, agregar (área o subárea) y editar en un modal, y asignar o quitar jefe en otro modal, con datos de ejemplo en memoria y sin llamar a la API.

**Architecture:** Igual que Catálogos (`16342e2`): `wwwroot\js\Areas\areas.js` (lógica pura: árbol, filtro, validación con mensajes y orden de `AreaService`, candidatos a jefe), `fuenteAreas.js` (memoria con la forma del cliente de `api/Areas`, más edificios y usuarios para los candidatos) y `PantallaAreas.js`. Vista `Views\Admin\Areas.cshtml`, CSS `wwwroot\css\Areas\Areas.css`.

**Tech Stack:** ASP.NET Core MVC (Razor), Bootstrap 5.3.3 (modal), JavaScript sin framework, xUnit + `node:test`.

**Spec:** `docs\superpowers\specs\2026-12-10-areas-jefes-superadmin-design.md`

## Global Constraints

- Nada llama a la API ni al proxy; aviso fijo de vista de muestra (texto de Catálogos).
- Mensajes exactos y orden de `AreaService` (spec). Nombre ≤50 recortado. Máximo 20 niveles. Sin regla de nombre repetido. En editar, 404 antes que la validación.
- Rol "Jefe de área" = `rolId` 5. Textos de rol de `Usuarios.ROLES` NO (no cargar scripts de otra pantalla): `areas.js` trae su propio `textoRol` con los 8 textos.
- Archivos: `areas.js` (pura) y `PantallaAreas.js` (pantalla), nunca `Areas.js`.
- Reglas de la casa y lecciones de la spec. Sin commits (David no está para pedirlos; quedan listos).

## Review Focus

1. **Mover un área bajo una de sus subáreas**: el área y su subárbol no aparecen como "Área superior" posible; si llegara por otro camino, la validación responde el 409 de ciclo.
2. **Mover un área cuyo jefe de un área superior quedaría fuera**: 409 con el nombre del jefe y del área, sin guardar.
3. **Jefe de un área sin personas en su subárbol**: el modal lo dice ("Nadie pertenece a esta área ni a sus subáreas") y solo ofrece "Sin jefe".
4. **Datos con un área huérfana (padre inexistente) o un ciclo**: la tabla los muestra como raíz sin colgarse.
5. **Buscar**: con texto, cada coincidencia muestra su ruta completa; al vaciar el buscador vuelve el árbol con sangría.

---

### Task 1: Lógica pura (`areas.js`)

**Files:** Create `SistemaSolicitudesWeb\wwwroot\js\Areas\areas.js`, `SistemaSolicitudes.Tests\Web\Js\areas.test.js`

**Interfaces (Produces `window.Areas` / `module.exports`):**
- `textoRol(rolId)`, `ROL_JEFE_AREA = 5`, `MAXIMO_NIVELES = 20`.
- `ordenarArbol(areas)` → `[{ area, nivel, ruta }]` (nivel desde 1; `ruta` = nombres de los ancestros, de la raíz al padre); recorrido en profundidad, hermanos por nombre (`localeCompare('es')`); padre inexistente o ciclo → se trata como raíz; cada área aparece una sola vez.
- `subarbol(areas, id)` → `Set` de ids (el área y todas sus subáreas; corta ciclos).
- `filtrar(filas, texto)` → filas cuyo nombre o jefe contiene el texto (recortado, sin distinguir mayúsculas); no modifica.
- `opcionesDePadre(areas, idActual)` → filas de `ordenarArbol` sin el subárbol de `idActual` (todas si es null).
- `validar(datos, { areas, edificios, usuarios, idActual = null })` → `{ campo, mensaje, status } | null` con el orden de `ValidarAsync`: nombre (400, `nombre`), largo (400, `nombre`), edificio (400, `edificioId`), padre inexistente (400, `areaPadreId`), padre sin cambio → null, ciclo (409, `areaPadreId`), niveles (409, `areaPadreId`), jefe que quedaría fuera (409, sin campo); con `areaPadreId` null solo se revisa lo de los jefes.
- `candidatos(areaId, { areas, usuarios })` → usuarios activos con `areaId` en `subarbol(areaId)`, por apellido y nombre.
- `validarJefe(areaId, jefeId, { areas, usuarios })` → `{ mensaje, status } | null` (null quita; inexistente 400; inactivo 400; fuera 409).
- `primeroVisible`, `esClicSimple`, `textoResumen(visibles, total)` → `"N de M áreas"`.

- [ ] **Step 1: Pruebas que fallan** (una por idea): árbol con 3 niveles en orden y con `ruta`; hermanos por nombre con acentos; huérfana y ciclo como raíz sin repetir; `subarbol`; `filtrar` por área y por jefe; `opcionesDePadre` sin el subárbol; cada mensaje de `validar` en su orden (incluido "sin cambio de padre no revisa más" y 21 niveles); el jefe que quedaría fuera con el texto exacto `Con este cambio Ricardo Salas Uc dejaría de pertenecer a «Dirección General», de la que es jefe. Cambia o quita primero al jefe de esa área.`; `candidatos` (activos del subárbol, sin inactivos ni de otras áreas); `validarJefe` con sus tres textos; `textoResumen`.
- [ ] **Step 2:** `node --test SistemaSolicitudes.Tests/Web/Js/areas.test.js` → FAIL (`Cannot find module`).
- [ ] **Step 3:** Implementar.
- [ ] **Step 4:** `node --test SistemaSolicitudes.Tests/Web/Js` → PASS.

---

### Task 2: Fuente de ejemplo (`fuenteAreas.js`)

**Files:** Create `SistemaSolicitudesWeb\wwwroot\js\Areas\fuenteAreas.js`, `SistemaSolicitudes.Tests\Web\Js\fuenteAreas.test.js`

**Interfaces:** `window.FuenteAreas = { crear() }` / `module.exports = { crear, EJEMPLO }`; `crear()` copia `EJEMPLO` y devuelve `async listar()` (`AreaDto` con `personas` = activos del área y `jefe` = nombre completo), `async edificios()`, `async usuarios()` (`{ id, nombre, apellido, rolId, areaId, activo }`), `async crear(datos)`, `async actualizar(id, datos)` (404 antes de validar), `async asignarJefe(id, jefeId)`; errores con `.status` y `.campo`; `// CONECTAR: …` encima de cada método (`GET api/Areas`, `GET api/Catalogos/Edificios`, `GET api/Usuarios`, `POST api/Areas`, `PUT api/Areas/{id}`, `PUT api/Areas/{id}/Jefe`). `EJEMPLO` según la spec (9 áreas en 3 niveles, 4 edificios, 14 personas).

- [ ] **Step 1: Pruebas que fallan:** fuentes independientes y `EJEMPLO` intacto; `listar` con `personas` (sin inactivos) y `jefe`; `crear` recorta y devuelve el área con `jefe: null` y `personas: 0`; `actualizar` 404 primero (con datos inválidos también); `actualizar` a una subárea propia → 409; `asignarJefe` válido, `null` quita, fuera del subárbol → 409, inactivo → 400; mover un área que deja fuera a un jefe → 409 y nada cambia.
- [ ] **Step 2:** `node --test SistemaSolicitudes.Tests/Web/Js/fuenteAreas.test.js` → FAIL.
- [ ] **Step 3:** Implementar.
- [ ] **Step 4:** `node --test SistemaSolicitudes.Tests/Web/Js` → PASS.

---

### Task 3: Pantalla, menú y controlador

**Files:** Modify `AdminController.cs` (acción `Areas()`; conservar BOM), `MenuPorRol.cs` (`new("Áreas y jefes", "bi-diagram-3-fill", "Admin", "Areas")` tras "Catálogos"), `MenuPorRolTests.cs`, `IntegracionWebTests.cs` (`UnSuperAdminAbreAreas` + `[InlineData("/Admin/Areas")]` en `UnSolicitanteNoEntraALasPantallasDeAdmin`), vigilancias `sinInnerHTML` y `sinBootstrapAlCargar` (carpeta `Areas`; globales `Areas`, `FuenteAreas`). Create `Views\Admin\Areas.cshtml`, `wwwroot\js\Areas\PantallaAreas.js`, `wwwroot\css\Areas\Areas.css`.

**Vista (ids):** raíz `#vistaAreas`; aviso de muestra; `#avisoError`; `#avisoResultado role=status`; barra con `<search>` (`#buscarArea`) y `#btnAgregarArea`; `#resumenAreas role=status`; `#errTabla role=alert tabindex=-1`; `.Sol-Tabla` con `caption`, `thead` fijo (Área, Área superior, Jefe, Edificio, Personas, Acciones), `#cuerpoAreas`, `#estadoTabla`; modal `#modalArea` con `<form id="formArea" novalidate>`: `#aNombre`, `#aEdificio` ("Sin edificio" + edificios), `#aPadre` ("Ninguna (área principal)" + opciones con sangría por nivel), errores `#errNombreArea`, `#errEdificioArea`, `#errPadre`, `#errArea role=alert tabindex=-1`, `#btnGuardarArea`; modal `#modalJefe` con `<form id="formJefe" novalidate>`: `<fieldset>` con `<legend>` y radios (`name="jefe"`, uno "Sin jefe" con value ""), `#sinCandidatos`, `#avisoRol` (aviso si el elegido no es "Jefe de área"), `#errJefe role=alert tabindex=-1`, `#btnGuardarJefe`. Scripts: `aviso.js`, `resolucion.js`, `areas.js`, `fuenteAreas.js`, `PantallaAreas.js`.

**Comportamiento:** una fuente por visita; filas con `th` (nombre con sangría `padding-inline-start` según nivel y texto oculto "Nivel N"), celdas con `data-etiqueta`; con texto en el buscador, la celda del área muestra la ruta "A › B › C"; botones por fila con `aria-label` que nombra el área (Editar X, Jefe de X, Agregar subárea a X); los modales siguen el patrón `modalListo`/`guardando` de Catálogos; el modal de jefe preselecciona el actual, ordena candidatos por apellido y muestra rol y área de cada uno; tras guardar: aviso y foco al botón de la fila (o a un destino visible); errores sin campo en `#errArea`/`#errJefe`; acciones por `Resolucion.unaALaVez` (datos en variables, no como argumentos).

- [ ] **Step 1: Pruebas que fallan:** menú del SUPER_ADMIN con "Áreas y jefes" tras "Catálogos"; `UnSuperAdminAbreAreas`: 200, aviso, sin `/Proxy/`, `<search`, `<caption`, `#avisoResultado` y `#errTabla` presentes sin `d-none`, `#errArea` y `#errJefe` con `tabindex="-1"`, `<fieldset` con `<legend` en el modal de jefe, sin `maxlength` en `aNombre`, orden de scripts; acceso negado al solicitante.
- [ ] **Step 2:** `dotnet test SistemaSolicitudes.Tests --filter "FullyQualifiedName~SuperAdminVeInicio|FullyQualifiedName~UnSuperAdminAbreAreas|FullyQualifiedName~UnSolicitanteNoEntraALasPantallasDeAdmin"` → FAIL.
- [ ] **Step 3:** Implementar.
- [ ] **Step 4:** `dotnet test SistemaSolicitudes.Tests` y `node --test SistemaSolicitudes.Tests/Web/Js` → PASS.

---

### Task 4: Verificación en el navegador

- [ ] Como `admin@sistemas.edu.mx`: abrir desde el menú, buscar, agregar área y subárea, editar (nombre, edificio, mover), los 5 puntos de Review Focus, asignar, cambiar y quitar jefe, aviso de rol, doble clic en guardar, 360/768/1280 px. Parar solo mis servidores (por PID) y cerrar la pestaña.
