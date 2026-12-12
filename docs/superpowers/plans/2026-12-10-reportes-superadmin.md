# Reportes (SUPER_ADMIN), vista sin conectar — Plan de implementación

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Pantalla "Reportes" con tres reportes, filtros, atajos de rango, totales, búsqueda, CSV e impresión, con datos de ejemplo en memoria.

**Architecture:** `wwwroot\js\Reportes\reportes.js` (pura), `fuenteReportes.js` (memoria que arma el `ReporteDto` como `ReporteService`), `PantallaReportes.js`; vista `Views\Admin\Reportes.cshtml`; CSS `wwwroot\css\Reportes\Reportes.css`.

**Spec:** `docs\superpowers\specs\2026-12-10-reportes-superadmin-design.md`

## Global Constraints

Mensajes y reglas de `ReporteService` (spec). Nada llama a la API. Sin commits. Reglas de la casa.

## Review Focus

1. Rango: sin fechas = últimos 30 días; 366 días sí, 367 no; desde > hasta.
2. Edificio y lugar: cambiar de edificio limpia el lugar; lugar de otro edificio da el mensaje de la API.
3. Estado al cambiar de pestaña: un estado de órdenes no viaja a préstamos.
4. Respuesta tardía: un reporte viejo no pinta sobre el nuevo (cambiar de pestaña mientras se genera).
5. CSV: celdas que empiezan con = + - @ llevan apóstrofo; BOM.

---

### Task 1: lógica pura `reportes.js`

Produce: `rangoEfectivo({desde,hasta}, hoy) → {desde,hasta}`, `validarFiltro(filtro, {hoy, lugares, estados})` → mensaje o null, `atajo(nombre, hoy)` (`ultimos30|esteMes|mesPasado|esteAnio`), `ESTADOS_ORDEN`, `ESTADOS_PRESTAMO`, `estadosDe(tipo)`, `lugaresDe(lugares, edificioId)`, `filtrarFilas(filas, texto)` (sin acentos), `nombreArchivo(titulo, desde, hasta, ext)`, `aCsv(columnas, filas)`, `demasiadas(total)`, `MAXIMO_FILAS`, `primeroVisible`, `esClicSimple`.

- [ ] Pruebas `SistemaSolicitudes.Tests\Web\Js\reportes.test.js` (fallan), luego el código; `node --test SistemaSolicitudes.Tests/Web/Js`.

### Task 2: fuente `fuenteReportes.js`

Consume Task 1. Produce `crear()` con `ordenes(filtro)`, `prestamos(filtro)`, `materiales(filtro)` → `ReporteDto` (camelCase: titulo, desde, hasta, filtros, columnas, filas, totales, generado, generadoPor) o Error con `.status` 400; `catalogos()` → `{ tecnicos, areas, edificios, lugares }`. Datos de ejemplo de órdenes, préstamos y consumos en 2026.

- [ ] Pruebas `fuenteReportes.test.js` (fallan), luego el código.

### Task 3: pantalla

Acción `Reportes()` en `AdminController`; menú `new("Reportes", "bi-file-earmark-bar-graph-fill", "Admin", "Reportes")` después de "Compras recibidas"; prueba `UnSuperAdminAbreReportes` y `/Admin/Reportes` en `UnSolicitanteNoEntraALasPantallasDeAdmin`; carpeta `Reportes` y globales `Reportes`, `FuenteReportes` en las vigilancias.

- [ ] Pruebas (fallan), luego vista, CSS y `PantallaReportes.js`; suite completa.

### Task 4: navegador

- [ ] Generar los tres, atajos, edificio/lugar, rango inválido, búsqueda, CSV, impresión (vista previa de estilos), 360 px.
