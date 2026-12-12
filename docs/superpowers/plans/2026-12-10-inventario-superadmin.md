# Inventario (SUPER_ADMIN), vista sin conectar — Plan de implementación

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Pantalla "Inventario" del SUPER_ADMIN con tarjetas de resumen, pestañas Herramientas y Materiales, alta y edición, altas y bajas de piezas, entradas de material y exportación a CSV, con datos de ejemplo en memoria.

**Architecture:** Como Áreas: `wwwroot\js\Inventario\inventario.js` (pura), `fuenteInventario.js` (memoria con la forma de `api/Herramientas` y `api/Materiales`), `PantallaInventario.js`; vista `Views\Admin\Inventario.cshtml`; CSS `wwwroot\css\Inventario\Inventario.css`.

**Tech Stack:** ASP.NET Core MVC, Bootstrap 5.3.3, JavaScript sin framework, xUnit + `node:test`.

**Spec:** `docs\superpowers\specs\2026-12-10-inventario-superadmin-design.md`

## Global Constraints

- Mensajes, límites y orden exactos de `HerramientaService` y `MaterialService` (spec). Nada llama a la API. Sin commits.
- Reglas de la casa y lecciones (spec).

## Review Focus

1. **Serie y piezas**: con serie no se ofrece "Alta" de piezas y al crear exige 1 pieza; una baja no toca las prestadas (se dice cuántas hay sin prestar).
2. **Estado del material tras una entrada**: Agotado → Por agotarse → Disponible según la mínima, y las tarjetas se actualizan.
3. **CSV**: celdas con `=`, `+`, `-`, `@` al inicio van con `'`; comillas y comas escapadas; BOM.
4. **Filtros desde las tarjetas**: cambian de pestaña y marcan el chip o filtro correspondiente; el foco va a la tabla.
5. **Fecha de adquisición**: hoy sí, mañana no; vacía no.

---

### Task 1: Lógica pura (`inventario.js`)

**Produces `window.Inventario` / `module.exports`:** `estadoMaterial(existencia, minima)` → `'Agotado'|'PorAgotarse'|'Disponible'`; `TEXTO_ESTADO_MATERIAL`; `filtrarHerramientas(lista, { texto, areaId, estadoId, soloPrestadas })` (`areaId`: `null` todas, `0` almacén general); `filtrarMateriales(lista, { texto, estado })`; `resumen(herramientas, materiales)` → `{ porAgotarse, agotados, piezasPrestadas, valorReposicion }` (valor = Σ valor × cantidad); `validarHerramienta(datos, { catalogos, creando, cantidadActual, hoy })` y `validarAjuste(herramienta, datos)`; `validarMaterial(datos, { materiales, catalogos, creando, idActual })` y `validarEntrada(material, datos)`; todos devuelven `{ campo, mensaje, status } | null` con el orden de la API; `aCsv(columnas, filas)` → texto con BOM; `primeroVisible`, `esClicSimple`, `dinero(n)` → `"$1,234.50"`.

- [ ] Pruebas que fallan (una por regla y mensaje de la spec, más CSV con inyección y comillas, `resumen` y los filtros) → FAIL → implementar → `node --test SistemaSolicitudes.Tests/Web/Js` PASS.

### Task 2: Fuente de ejemplo (`fuenteInventario.js`)

**Produces `window.FuenteInventario = { crear() }` / `module.exports = { crear, EJEMPLO }`:** `herramientas()`, `materiales()`, `catalogos()` (`{ areas, categorias, condiciones, estados }`), `crearHerramienta`, `actualizarHerramienta` (404 primero), `ajustarPiezas(id, { tipo, cantidad, motivo })`, `crearMaterial`, `actualizarMaterial` (404 primero), `registrarEntrada(id, { cantidad, observaciones })`; errores con `.status`/`.campo`; `// CONECTAR:` en cada método.

- [ ] Pruebas que fallan (independencia de fuentes, `prestadas` fijas por herramienta, disponibles = cantidad − prestadas, alta con serie y 2 piezas → 400, baja mayor que sin prestar → 409, entrada cambia estado, código repetido → 409, 404 antes de validar) → FAIL → implementar → PASS.

### Task 3: Pantalla, menú y controlador

Acción `Inventario()` (BOM), menú `new("Inventario", "bi-box-seam-fill", "Admin", "Inventario")` tras "Áreas y jefes", pruebas de menú, acceso del solicitante e integración `UnSuperAdminAbreInventario` (aviso, sin `/Proxy/`, `role="tablist"` con 2 tabs, tarjetas como `<button>`, regiones presentes, `type="date"` en la fecha, sin `maxlength` en textos que la API recorta, orden de scripts), vigilancias (carpeta `Inventario`; globales `Inventario`, `FuenteInventario`).

- [ ] Pruebas que fallan → implementar vista, CSS y `PantallaInventario.js` → `dotnet test` y `node --test` PASS.

### Task 4: Navegador

- [ ] Los 5 puntos de Review Focus, alta y edición de cada tipo, CSV descargado (contenido con `Blob` interceptado), 360/768/1280 px. Parar solo mis servidores.
