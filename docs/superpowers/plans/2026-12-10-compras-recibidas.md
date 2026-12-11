# Compras recibidas, vista sin conectar — Plan de implementación

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Pantalla "Compras recibidas" (lista con filtros y paginación, detalle, registro con partidas dinámicas, total en vivo y aviso de factura repetida) con datos de ejemplo en memoria.

**Architecture:** `wwwroot\js\Compras\compras.js` (pura), `fuenteCompras.js` (memoria con la forma de `api/Compras` más los artículos y órdenes para elegir), `PantallaCompras.js`; vista `Views\Admin\Compras.cshtml`; CSS `wwwroot\css\Compras\Compras.css`.

**Spec:** `docs\superpowers\specs\2026-12-10-compras-recibidas-design.md`

## Global Constraints

Mensajes, límites y orden de `CompraService` (spec). Nada llama a la API. Sin commits. Reglas de la casa.

## Review Focus

1. Fecha límite: hoy sí, mañana no, hace 365 días sí, hace 366 no (fecha local).
2. Partidas: repetidas (mismo artículo), herramienta con serie o dada de baja fuera de la lista, quitar la última, 50 como tope.
3. Costo: 0, negativo, 3 decimales, vacío (opcional) y el total con partidas sin costo (`null` si ninguna lo trae, como la API).
4. Factura repetida del mismo proveedor sin distinguir mayúsculas ni espacios de los lados.
5. Paginación y filtros de fecha (desde > hasta → mensaje de la API).

---

### Task 1: `compras.js`

**Produces `window.Compras` / `module.exports`:** `validarEncabezado(datos, { hoy, ordenes })`, `validarPartidas(partidas, { materiales, herramientas })` (forma y artículos, en el orden de la API), `facturaRepetida(compras, proveedor, factura)` → id o null, `total(partidas)` → número o null, `importe(p)`, `articulosValidos({ materiales, herramientas })` (herramientas sin serie y no "Dada de baja"), `filtrar(compras, { desde, hasta, texto })`, `paginar(lista, pagina, tamano)` → `{ datos, pagina, totalPaginas, total }`, `existenciaQueQuedara(partida, articulos)`, `fechaMenosDias(hoy, dias)`; además `primeroVisible`, `esClicSimple`, `dinero`.

- [ ] Pruebas que fallan (cada mensaje y borde de Review Focus) → implementar → `node --test` PASS.

### Task 2: `fuenteCompras.js`

**Produces `window.FuenteCompras = { crear() }` / `{ crear, EJEMPLO, hoyLocal }`:** `listar({ desde, hasta, texto, pagina, tamanoPagina })` (orden: fecha de recepción descendente, luego id descendente), `obtener(id)`, `registrar(datos)` (valida, suma existencias, guarda), `articulos()` (`{ materiales, herramientas }`), `ordenes()` (órdenes de trabajo de ejemplo con su estado), `proveedores()` (distintos, por nombre).

- [ ] Pruebas que fallan (registro suma existencias, factura repetida 409, 404, filtros y páginas, desde > hasta 400) → implementar → PASS.

### Task 3: Pantalla, menú y controlador

Acción `Compras()` (BOM), menú `new("Compras recibidas", "bi-truck", "Admin", "Compras")` tras "Inventario", pruebas de menú, acceso del solicitante e integración `UnSuperAdminAbreCompras` (aviso, sin `/Proxy/`, `<search>`, fechas `type="date"`, regiones presentes con tabindex, `#totalCompra role=status`, sin `maxlength` en textos recortados, orden de scripts), vigilancias (carpeta `Compras`; globales `Compras`, `FuenteCompras`).

- [ ] Pruebas que fallan → vista, CSS y `PantallaCompras.js` → `dotnet test` y `node --test` PASS.

### Task 4: Navegador

- [ ] Review Focus, registro completo con varias partidas, detalle, 360/768/1280. Parar solo mis servidores.
