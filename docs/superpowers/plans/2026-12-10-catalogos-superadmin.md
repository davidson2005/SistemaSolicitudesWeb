# Catálogos (SUPER_ADMIN), vista sin conectar — Plan de implementación

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Pantalla "Catálogos" del SUPER_ADMIN con 6 pestañas (edificios, lugares, tipos de servicio, categorías, condiciones y estados de herramienta), tabla con acciones por fila y modal de agregar y editar, con datos de ejemplo en memoria y sin llamar a la API.

**Architecture:** Igual que "Usuarios" (`5db7e27`): `wwwroot\js\Catalogos\catalogos.js` (lógica pura: definición de cada catálogo, filtro, validación con los mensajes y el orden de `CatalogoAdminService`, qué acciones ofrece cada fila), `fuenteCatalogos.js` (datos de ejemplo y almacén en memoria con la forma del cliente de `api/CatalogosAdmin/{catalogo}`) y `PantallaCatalogos.js` (la pantalla). Vista `Views\Admin\Catalogos.cshtml`, CSS `wwwroot\css\Catalogos\Catalogos.css`.

**Tech Stack:** ASP.NET Core MVC (Razor), Bootstrap 5.3.3 (modal), JavaScript sin framework, xUnit + `node:test`.

**Spec:** `docs\superpowers\specs\2026-12-10-catalogos-superadmin-design.md`

## Global Constraints

- Nada llama a la API ni al proxy. Aviso fijo: `Vista de muestra: los cambios no se guardan. Los datos son de ejemplo y vuelven a como estaban al recargar la página o al salir de esta pantalla.`
- Claves de la API: `edificios`, `lugares`, `tipos-servicio`, `categorias`, `condiciones`, `estados`. Máximo de nombre: 50, 100, 50, 50, 20, 20. Con `activo`: lugares, tipos-servicio, categorias. Ubicación y descripción ≤100 (edificios). Mensajes exactos de la spec.
- Nombres de archivo que no difieran solo en mayúsculas: la lógica pura es `catalogos.js` y la pantalla `PantallaCatalogos.js` (nunca `Catalogos.js`).
- Pestañas: contenedor `role="tablist"` con `focusgroup="tablist nomemory"` y `aria-label="Catálogo"`; botones `type="button"` `role="tab"` con `aria-selected` y `focusgroupstart` en el elegido; selección al activar (clic, Enter, Espacio), no al enfocar (al conectar, cada pestaña pedirá datos); el elegido se marca con subrayado (no solo color); el tablist se desplaza en horizontal sin partirse en dos filas y el elegido se lleva a la vista con `scrollIntoView({ block: 'nearest', inline: 'nearest', container: 'nearest' })`. Un solo panel `role="tabpanel"` con `aria-labelledby` del tab elegido. Estado inicial en el HTML (Edificios elegido).
- Tabla: `Sol-Tabla` con roles explícitos, `caption`, celdas con `data-etiqueta` para el modo tarjeta, `tabindex="0"` y `role="region"` en el contenedor.
- Reglas de la casa y lecciones de "Usuarios" (spec, última sección). Sin `maxlength` en campos que la API recorta. Sin commits hasta que David los pida.

## Review Focus

1. **Lugar en uso al editar**: el edificio está deshabilitado con su explicación y el envío no manda un `edificioId` distinto (la fuente respondería 409).
2. **Estado "Activa"**: sin Eliminar; al editar, el nombre es de solo lectura con la nota; "activa" con otras mayúsculas también cuenta.
3. **Nombre repetido en lugares**: el mismo nombre en otro edificio sí se permite; en el mismo edificio no (sin distinguir mayúsculas).
4. **Cambiar de pestaña con el modal o la confirmación abiertos, o navegar fuera**: no deben quedar modales ni escribir en la vista vieja.
5. **Eliminar con doble clic**: el segundo clic no confirma (el modal aparece lejos del botón y "No" tiene el foco).

---

### Task 1: Lógica pura (`catalogos.js`)

**Files:**
- Create: `SistemaSolicitudesWeb\wwwroot\js\Catalogos\catalogos.js`
- Create: `SistemaSolicitudes.Tests\Web\Js\catalogos.test.js`

**Interfaces:**
- Produces `window.Catalogos` / `module.exports`:
  - `CATALOGOS`: arreglo en orden de pestañas de `{ clave, titulo, singular, maximoNombre, tieneActivo, tieneUbicacion, tieneEdificio }` con títulos `Edificios`, `Lugares`, `Tipos de servicio`, `Categorías`, `Condiciones de herramienta`, `Estados de herramienta` y singulares `edificio`, `lugar`, `tipo de servicio`, `categoría`, `condición`, `estado`.
  - `definicion(clave)` → la entrada o `null`.
  - `esActiva(nombre)` → `true` si recortado y sin distinguir mayúsculas es `Activa`.
  - `filtrar(items, { texto = '', edificioId = null })` → no modifica `items`; texto en el nombre sin distinguir mayúsculas; `edificioId` solo filtra si no es null.
  - `validar(clave, datos, { items, edificios, idActual = null })` → `{ campo, mensaje, status } | null`, en el orden de `ValidarAsync` y luego las reglas de `ActualizarAsync`: nombre (400), largo (400), ubicación (400), descripción (400), edificio del lugar (400; al crear sin él `Selecciona el edificio del lugar.`; al editar sin él se toma el del elemento), repetido (409; lugares solo en su edificio), y si `idActual`: renombrar `Activa` (409, campo `nombre`) y lugar en uso que cambia de edificio (409, campo `edificioId`, con N = `enUso`).
  - `motivoParaNoEliminar(clave, item)` → mensaje 409 de la spec o `null`.
  - `acciones(clave, item)` → `{ editar: true, alternar: 'Desactivar'|'Activar'|null, eliminar: boolean, enUso: number }`.
  - `primeroVisible(...candidatos)` y `esClicSimple(evento)`: los mismos de `usuarios.js` (la pantalla no carga scripts de otra), con sus pruebas.

- [ ] **Step 1: Pruebas que fallan** (una por idea): orden y textos de `CATALOGOS`; `definicion('x') === null`; `esActiva(' ACTIVA ')`; `filtrar` por texto y por edificio sin modificar el original; `validar` con cada mensaje de la spec (nombre vacío; 51 en edificios y 21 en estados; ubicación 101; lugar sin edificio al crear; edificio inexistente; repetido `'AULA 5'` contra `'Aula 5'` en el mismo edificio → 409, en otro edificio → null; el propio elemento no cuenta; renombrar `Activa` → 409; lugar con `enUso: 3` a otro edificio → 409 `Lo usan 3 solicitud(es): no puede cambiar de edificio. Desactívalo y crea uno nuevo en el otro edificio.`; sin `edificioId` al editar se queda el actual y no da error); `motivoParaNoEliminar` con los tres textos y `Activa`; `acciones` (en uso con activo → Desactivar y sin eliminar; inactivo sin uso → Activar y eliminar; condición en uso → sin alternar ni eliminar; `Activa` sin uso → sin eliminar).
- [ ] **Step 2:** `node --test SistemaSolicitudes.Tests/Web/Js/catalogos.test.js` → FAIL (`Cannot find module`).
- [ ] **Step 3:** Implementar (IIFE como `usuarios.js`).
- [ ] **Step 4:** `node --test SistemaSolicitudes.Tests/Web/Js` → PASS.

---

### Task 2: Fuente de ejemplo (`fuenteCatalogos.js`)

**Files:**
- Create: `SistemaSolicitudesWeb\wwwroot\js\Catalogos\fuenteCatalogos.js`
- Create: `SistemaSolicitudes.Tests\Web\Js\fuenteCatalogos.test.js`

**Interfaces:**
- Consumes: `Catalogos.validar`, `motivoParaNoEliminar`, `definicion`.
- Produces `window.FuenteCatalogos = { crear() }` / `module.exports = { crear, EJEMPLO }`; `crear()` copia `EJEMPLO` con `structuredClone` y devuelve:
  - `async listar(clave)` → copias de `CatalogoItemDto` en el orden de la API (lugares por nombre de edificio y luego nombre; el resto por nombre, `localeCompare('es')`); `enUso` incluido; para edificios `enUso` también cuenta sus lugares.
  - `async crear(clave, datos)`, `async actualizar(clave, id, datos)` → `CatalogoItemDto` (textos recortados; ubicación y descripción vacías → `null`; lugares nuevos `activo: datos.activo ?? true`; al editar sin `edificioId` se conserva).
  - `async eliminar(clave, id)` → `undefined`.
  - Errores: `Error` con `.status` (400/404/409) y `.campo` cuando lo hay; catálogo desconocido → 404 con `El catálogo debe ser edificios, lugares, tipos-servicio, categorias, condiciones o estados.`; id inexistente → 404 `No existe el elemento {id}.`
  - `// CONECTAR: GET|POST|PUT|DELETE api/CatalogosAdmin/{catalogo}[/{id}]` encima de cada método.
- `EJEMPLO`: `{ edificios, lugares, 'tipos-servicio', categorias, condiciones, estados }` con `enUso` fijo por elemento (no hay solicitudes en memoria): 4 edificios, 10 lugares (uno inactivo, varios en uso, dos con el mismo nombre en edificios distintos), 6 tipos (uno inactivo), 5 categorías, 4 condiciones, 4 estados (`Activa` en uso).

- [ ] **Step 1: Pruebas que fallan:** fuentes independientes y `EJEMPLO` intacto; `listar` devuelve copias y en el orden pedido; `crear` recorta y vuelve `null` lo vacío; `crear` lugar sin edificio → 400 `campo: 'edificioId'`; repetido → 409; `actualizar` de `Activa` con otro nombre → 409; lugar en uso a otro edificio → 409; `actualizar` sin `edificioId` conserva el edificio; `eliminar` en uso → 409 con el texto de su catálogo; `eliminar` sin uso lo quita de `listar`; un edificio con lugares no se elimina; clave e id inexistentes → 404 con sus textos.
- [ ] **Step 2:** `node --test SistemaSolicitudes.Tests/Web/Js/fuenteCatalogos.test.js` → FAIL.
- [ ] **Step 3:** Implementar.
- [ ] **Step 4:** `node --test SistemaSolicitudes.Tests/Web/Js` → PASS.

---

### Task 3: Pantalla, menú y controlador

**Files:**
- Modify: `SistemaSolicitudesWeb\Controllers\Admin\AdminController.cs` (acción `Catalogos()` → `VistaPantalla()`; conservar el BOM)
- Modify: `SistemaSolicitudesWeb\Services\Menu\MenuPorRol.cs` (`new("Catálogos", "bi-tags-fill", "Admin", "Catalogos")` después de "Usuarios"; releer antes: la otra sesión edita el menú)
- Create: `SistemaSolicitudesWeb\Views\Admin\Catalogos.cshtml`, `SistemaSolicitudesWeb\wwwroot\js\Catalogos\PantallaCatalogos.js`, `SistemaSolicitudesWeb\wwwroot\css\Catalogos\Catalogos.css`
- Modify: `SistemaSolicitudes.Tests\Web\MenuPorRolTests.cs`, `SistemaSolicitudes.Tests\Web\IntegracionWebTests.cs` (releer antes: la otra sesión también lo edita), `SistemaSolicitudes.Tests\Web\Js\sinInnerHTML.test.js` y `sinBootstrapAlCargar.test.js` (carpeta `Catalogos`; globales `Catalogos`, `FuenteCatalogos`)

**Interfaces:**
- Consumes: `window.Catalogos.*`, `window.FuenteCatalogos.crear()`, `Resolucion.unaALaVez`, `AvisoError`, `Usuarios.primeroVisible` NO (no cargar scripts de otra pantalla): `catalogos.js` exporta su propio `primeroVisible` y `esClicSimple` copiados de `usuarios.js`, con sus pruebas en Task 1.

**Vista (ids fijos):** raíz `#vistaCatalogos`; aviso de muestra; `#avisoError`; `#avisoResultado role=status`; `<div role="tablist" focusgroup="tablist nomemory" aria-label="Catálogo" class="Cat-Pestanas">` con 6 `<button type="button" role="tab" id="tab-<clave>" data-catalogo="<clave>">` (Edificios con `aria-selected="true"` y `focusgroupstart`, el resto `aria-selected="false"`); `<div role="tabpanel" id="panelCatalogo" aria-labelledby="tab-edificios">` con: `<search>` (`#buscarCatalogo` type=search; `#filtroEdificio` con "Todos los edificios", `hidden` salvo en Lugares), `#btnAgregar` ("Agregar edificio"), `#resumenCatalogo role=status`, `.Sol-Tabla` (`tabindex="0" role="region" aria-labelledby="tituloTabla"`) con `<caption id="tituloTabla" class="visually-hidden">`, `<thead>` que arma el script, `<tbody id="cuerpoCatalogo">`, `#estadoTabla`; modal `#modalElemento` con `<form id="formElemento" novalidate>`: `#eNombre`, `#bloqueUbicacion` (`#eUbicacion`, `#eDescripcion`), `#bloqueEdificio` (`#eEdificio`, `#notaEdificio`), `#notaActiva`, errores `#errNombre`, `#errUbicacion`, `#errDescripcion`, `#errEdificio`, `#errElemento role=alert tabindex=-1`, `#btnGuardarElemento`; modal `#modalEliminar` con `#textoEliminar`, `#btnNoEliminar` (enfocado al abrir), `#btnSiEliminar`. Scripts: `aviso.js`, `resolucion.js`, `catalogos.js`, `fuenteCatalogos.js`, `PantallaCatalogos.js`.

**Comportamiento de `PantallaCatalogos.js`:** una fuente por visita; al elegir pestaña: `aria-selected`, `focusgroupstart`, `aria-labelledby` del panel, limpiar buscador y filtro, ocultar o mostrar el filtro de edificio, `scrollIntoView` del tab, texto del botón de agregar, encabezado de la tabla y filas; cada fila: `th` con el nombre, celdas según catálogo, "En uso" con número, "Estado" con texto ("Activo"/"Inactivo"), botones según `acciones()` con `aria-label` que nombra el elemento ("Editar Aula 5"); "Desactivar/Activar" llama a `actualizar` con `activo` contrario y anuncia; "Eliminar" abre `#modalEliminar` (texto "¿Eliminar X? No se puede deshacer."), el clic en "Sí, eliminar" elimina y anuncia; errores de la fuente: con `.campo` en su campo, sin él en `#errElemento` (modal) o en una región `#errTabla role=alert tabindex=-1` encima de la tabla (acciones de fila); tras cualquier acción, foco al destino visible (la fila del elemento, la tabla o el tab elegido); las acciones pasan por `Resolucion.unaALaVez`; el modal de elemento no envía antes de `shown.bs.modal` ni durante su cierre; `limpiarAviso` al empezar cada acción.

- [ ] **Step 1: Pruebas que fallan:** `MenuPorRolTests.SuperAdminVeInicioSolicitudesOrdenesYBuscador` espera `…, "Usuarios", "Catálogos", "Cambiar contraseña"`; `IntegracionWebTests.UnSuperAdminAbreCatalogos`: 200, aviso de muestra, sin `/Proxy/`, `role="tablist"` con `focusgroup="tablist nomemory"`, 6 `role="tab"`, `tab-edificios` con `aria-selected="true"`, `role="tabpanel"` con `aria-labelledby="tab-edificios"`, `<search`, `#avisoResultado` y `#errTabla` presentes sin `d-none` (`#errTabla` con `tabindex="-1"`), `<caption`, sin `maxlength` en `eNombre`/`eUbicacion`/`eDescripcion`, `#btnNoEliminar` existe, orden de scripts (los cuatro antes de `PantallaCatalogos.js`); `UnSolicitanteNoEntraALasPantallasDeAdmin` con `/Admin/Catalogos`.
- [ ] **Step 2:** `dotnet test SistemaSolicitudes.Tests --filter "FullyQualifiedName~SuperAdminVeInicio|FullyQualifiedName~UnSuperAdminAbreCatalogos|FullyQualifiedName~UnSolicitanteNoEntraALasPantallasDeAdmin"` → FAIL.
- [ ] **Step 3:** Implementar acción, menú, vista, CSS (subrayado del tab elegido con `::after` y borde; tablist con `overflow-x: auto`, `flex: none` en los tabs, sin saltos de línea; fade opcional de bordes) y `PantallaCatalogos.js`.
- [ ] **Step 4:** `dotnet test SistemaSolicitudes.Tests` y `node --test SistemaSolicitudes.Tests/Web/Js` → PASS.

---

### Task 4: Verificación en el navegador

- [ ] Entrar como `admin@sistemas.edu.mx`, abrir "Catálogos" desde el menú, recorrer las 6 pestañas (clic y flechas con teclado), buscar, filtrar lugares por edificio, agregar, editar (lugar en uso, `Activa`), activar y desactivar, eliminar (doble clic, en uso), los cinco puntos de Review Focus, y 360/768/1280 px con el `<iframe>` fijo (tabs desplazables, tabla en tarjetas). Parar servidores y cerrar la pestaña.
