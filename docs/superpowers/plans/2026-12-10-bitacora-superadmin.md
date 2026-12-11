# Bitácora (SUPER_ADMIN), vista sin conectar — Plan de implementación

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Pantalla "Bitácora" con filtros, atajos, historial de un registro, CSV y purga, con datos de ejemplo en memoria.

**Architecture:** `wwwroot\js\Bitacora\bitacora.js` (pura), `fuenteBitacora.js` (memoria con la forma de `api/Bitacora`), `PantallaBitacora.js`; vista `Views\Admin\Bitacora.cshtml`; CSS `wwwroot\css\Bitacora\Bitacora.css`.

**Spec:** `docs\superpowers\specs\2026-12-10-bitacora-superadmin-design.md`

## Global Constraints

Mensajes y reglas de `BitacoraService` (spec). Nada llama a la API. Sin commits. Reglas de la casa.

## Review Focus

1. Cambiar de entidad con una acción de otra entidad elegida: la acción se limpia.
2. Página de más (por ejemplo, tras purgar): lista vacía con la forma de la API y la pantalla vuelve a la página 1.
3. Purga: doble clic, cerrar el modal mientras purga, motivo de solo espacios.
4. Historial: pulsar la clave pone entidad y clave, y "Quitar" las limpia sin tocar las fechas.
5. Hasta incluye todo el día (un registro a las 23:59 del día "hasta").

---

### Task 1: lógica pura `bitacora.js`

Produce: `ENTIDADES` (`{valor, texto}`), `ACCIONES_POR_ENTIDAD`, `accionesDe(entidad)` (sin entidad: todas sin repetir), `validarFechas(desde, hasta)`, `validarMotivo(motivo)` → mensaje o null, `filtrar(registros, filtro)`, `paginar(lista, pagina, tamano)` → `{pagina, tamanoPagina, total, datos}`, `atajo(nombre, hoy)` (`hoy|ultimos7|esteMes`), `masAntiguosQue2Anios(registros, ahora)`, `aCsv`, `textoEntidad`, `primeroVisible`, `esClicSimple`.

- [ ] Pruebas `SistemaSolicitudes.Tests\Web\Js\bitacora.test.js` (fallan), luego el código.

### Task 2: fuente `fuenteBitacora.js`

Produce `crear()` con `consultar(filtro)`, `usuarios()`, `purgar(motivo)` → `{ filas }` o Error con `.status` 400.

- [ ] Pruebas `fuenteBitacora.test.js` (fallan), luego el código.

### Task 3: pantalla

Acción `Bitacora()`; menú `new("Bitácora", "bi-journal-text", "Admin", "Bitacora")` después de "Reportes"; prueba `UnSuperAdminAbreBitacora` y `/Admin/Bitacora` en `UnSolicitanteNoEntraALasPantallasDeAdmin`; carpeta `Bitacora` y globales `Bitacora`, `FuenteBitacora` en las vigilancias.

- [ ] Pruebas (fallan), luego vista, CSS y `PantallaBitacora.js`; suite completa.

### Task 4: navegador

- [ ] Filtros, atajos, historial por clave y por usuario, páginas, CSV, purga, 360 px.
