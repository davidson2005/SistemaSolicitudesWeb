# Cancelar una solicitud propia — Plan de implementación

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Botón "Cancelar solicitud" con confirmación en el modal de detalle de "Mis solicitudes", conectado a `PUT api/Solicitudes/{folio}/Cancelar`.

**Architecture:** Lógica pura nueva en `wwwroot\js\Solicitante\cancelacion.js` (probada con `node --test`); el cableado va en `MisSolicitudes.js`, que reutiliza `Resolucion.unaALaVez` y `Resolucion.debeRecargar` de `wwwroot\js\JefeArea\resolucion.js`. La API y el proxy no cambian (el proxy ya reenvía `PUT` a `Solicitudes`).

**Tech Stack:** ASP.NET Core MVC (Razor), Bootstrap 5.3.3 (modal, eventos `hide.bs.modal`/`hidden.bs.modal`), JavaScript sin framework, xUnit + `node:test`.

**Spec:** `docs\superpowers\specs\2026-12-10-cancelar-solicitud-propia-design.md`

## Global Constraints

- Solo se ofrece en estados `PorAprobar` y `Pendiente` (nombres del enum `EstadoSolicitud`); la API responde 409 en cualquier otro.
- Sin motivo y sin cuerpo en la petición.
- Textos exactos: botón `Cancelar solicitud`; pregunta `¿Cancelar la solicitud {folio}?`; aclaración `No se puede deshacer.`; botones `No` y `Sí, cancelar`; éxito `Solicitud {folio} cancelada.`
- Todo texto de la API con `textContent`. Botones con `aria-disabled` + clase `disabled`, nunca `disabled`. `bootstrap` solo dentro de funciones.
- No se cambia nada de la API ni se crean migraciones. Sin commits: David los pide cuando quiera (regla de la casa).

## Review Focus

1. **Doble clic sobre el mismo punto**: el segundo clic no debe confirmar. Al pasar a la confirmación, `No` queda en el lugar donde estaba `Cancelar solicitud` (extremo derecho del pie) y `Sí, cancelar` a su izquierda (guía `dialog` de modern-web-guidance: "add the destructive button where existing buttons do not move").
2. **Aceptada mientras se confirmaba (409)**: el mensaje de la API se ve en el modal, el detalle recarga con el estado nuevo y el botón desaparece; la lista también recarga.
3. **Cerrar el modal con Esc o la X mientras sale la petición**: no se cierra hasta que termina (`hide.bs.modal` + `preventDefault`).
4. **Foco tras el éxito**: la fila del folio se reemplaza al recargar, así que el foco va al aviso de éxito (`#avisoCreada` con `tabindex="-1"`), no a `<body>`.
5. **Abrir otra solicitud tras una confirmación a medias**: el modal arranca sin la confirmación ni el error anterior.

---

### Task 1: Lógica pura de la cancelación

**Files:**
- Create: `SistemaSolicitudesWeb\wwwroot\js\Solicitante\cancelacion.js`
- Create: `SistemaSolicitudes.Tests\Web\Js\cancelacion.test.js`
- Modify: `SistemaSolicitudes.Tests\Web\Js\sinBootstrapAlCargar.test.js` (agregar `Cancelacion: global` al entorno `vm`, junto a `Resolucion`)

**Interfaces:**
- Produces: `window.Cancelacion = { sePuedeCancelar(estado: string|null|undefined): boolean, textoCancelada(folio: string): string, rutaCancelar(folio: string): string }`, y `module.exports` con lo mismo (mismo patrón que `resolucion.js`).

- [ ] **Step 1: Escribir las pruebas que fallan** (`cancelacion.test.js`, con el encabezado y `require` como `avance.test.js`)

```js
test('se puede cancelar solo por aprobar o pendiente', () => {
    assert.equal(sePuedeCancelar('PorAprobar'), true);
    assert.equal(sePuedeCancelar('Pendiente'), true);
    for (const e of ['Aceptada', 'Rechazada', 'Cancelada', '', null, undefined, 'porAprobar'])
        assert.equal(sePuedeCancelar(e), false, String(e));
});
test('texto de éxito con el folio', () => {
    assert.equal(textoCancelada('SOL-26-004'), 'Solicitud SOL-26-004 cancelada.');
});
test('ruta del proxy con el folio codificado', () => {
    assert.equal(rutaCancelar('SOL-26-004'), '/Proxy/Solicitudes/SOL-26-004/Cancelar');
    assert.equal(rutaCancelar('A/B'), '/Proxy/Solicitudes/A%2FB/Cancelar');
});
```

- [ ] **Step 2: Correr y ver que fallan**

Run: `node --test SistemaSolicitudes.Tests/Web/Js/cancelacion.test.js`
Expected: FAIL (`Cannot find module ...cancelacion.js`)

- [ ] **Step 3: Implementar `cancelacion.js`** como IIFE igual que `resolucion.js` (comparación exacta de mayúsculas; `encodeURIComponent` en la ruta).

- [ ] **Step 4: Correr toda la carpeta**

Run: `node --test SistemaSolicitudes.Tests/Web/Js`
Expected: PASS, 133 + 3 pruebas (las vigilancias `sinInnerHTML` y `sinBootstrapAlCargar` incluyen el archivo nuevo y pasan).

---

### Task 2: Botón, confirmación y cableado en "Mis solicitudes"

**Files:**
- Modify: `SistemaSolicitudesWeb\Views\Solicitante\MisSolicitudes.cshtml` (pie del modal, `tabindex="-1"` en `#avisoCreada`, scripts)
- Modify: `SistemaSolicitudesWeb\wwwroot\js\Solicitante\MisSolicitudes.js`
- Modify: `SistemaSolicitudesWeb\wwwroot\css\Solicitante\Solicitante.css` (solo si el pie necesita ajuste a 360 px)
- Test: `SistemaSolicitudes.Tests\Web\IntegracionWebTests.cs` (`UnSolicitanteAbreMisSolicitudes`)

**Interfaces:**
- Consumes: `Cancelacion.*` (Task 1); `Resolucion.unaALaVez(fn)`, `Resolucion.debeRecargar(status)`; `apiClient.put(url, cuerpo)` lanza `Error` con `.status` y el mensaje de la API.
- Produces: `abrirDetalle(folio, boton, { conservarAviso = false } = {})`.

**Marcado (ids fijos):** dentro de `.modal-content`, después de `.modal-body`:
- `<div class="modal-footer d-none" id="detAcciones">` con:
  - `<p id="detConfirmar" class="me-auto mb-0" hidden>` → `<strong id="detConfirmarTexto"></strong> <span>No se puede deshacer.</span>`
  - `<div class="alert alert-danger small w-100 mb-2 d-none" id="detCancelarError" role="alert" tabindex="-1"></div>` (va primero en el pie)
  - `<button type="button" class="btn btn-danger" id="btnSiCancelar" hidden>Sí, cancelar</button>`
  - `<button type="button" class="btn btn-outline-secondary" id="btnNoCancelar" aria-describedby="detConfirmarTexto" hidden>No</button>`
  - `<button type="button" class="btn btn-outline-danger" id="btnCancelarSolicitud">Cancelar solicitud</button>`
  El orden en el DOM deja `No` y `Cancelar solicitud` en el extremo derecho; nunca se ven a la vez.
- Scripts antes de `MisSolicitudes.js`: `~/js/JefeArea/resolucion.js` y `~/js/Solicitante/cancelacion.js`.

- [ ] **Step 1: Ampliar la prueba de integración** (`UnSolicitanteAbreMisSolicitudes`)

```csharp
Assert.Matches("<div[^>]*class=\"modal-footer d-none\"[^>]*id=\"detAcciones\"", html);
Assert.Matches("<button[^>]*id=\"btnNoCancelar\"[^>]*aria-describedby=\"detConfirmarTexto\"[^>]*hidden", html);
Assert.Matches("<div[^>]*id=\"detCancelarError\"[^>]*role=\"alert\"", html);
Assert.Contains("tabindex=\"-1\"", avisoCreada);
Assert.Matches("<script src=\"[^\"]*/js/JefeArea/resolucion\\.js[^\"]*\"[\\s\\S]*<script src=\"[^\"]*/js/Solicitante/MisSolicitudes\\.js", html);
Assert.Matches("<script src=\"[^\"]*/js/Solicitante/cancelacion\\.js[^\"]*\"[\\s\\S]*<script src=\"[^\"]*/js/Solicitante/MisSolicitudes\\.js", html);
var texto = System.Net.WebUtility.HtmlDecode(html);
Assert.Contains("Cancelar solicitud", texto);
Assert.Contains("Sí, cancelar", texto);
```

- [ ] **Step 2: Correrla y ver que falla**

Run: `dotnet test --filter "FullyQualifiedName~UnSolicitanteAbreMisSolicitudes"` (parar antes los servidores de David si bloquean los DLL)
Expected: FAIL en `detAcciones`.

- [ ] **Step 3: Agregar el marcado** descrito arriba.

- [ ] **Step 4: Cablear en `MisSolicitudes.js`** con este comportamiento:
  - Estado local: `folioAbierto`, `enviando`.
  - `abrirDetalle`: al empezar oculta `detAcciones` y, salvo `conservarAviso`, vuelve al estado inicial (confirmación oculta, error oculto). Al cargar, muestra `detAcciones` solo si `Cancelacion.sePuedeCancelar(d.estado)` o si hay un error de cancelación visible; `btnCancelarSolicitud` visible solo si se puede cancelar.
  - `btnCancelarSolicitud` → `detConfirmarTexto.textContent = '¿Cancelar la solicitud ' + folio + '?'`; oculta ese botón, muestra `detConfirmar`, `btnSiCancelar` y `btnNoCancelar`; foco a `btnNoCancelar`.
  - `btnNoCancelar` → estado inicial y foco a `btnCancelarSolicitud`.
  - `btnSiCancelar` → `Resolucion.unaALaVez`: `enviando = true`, botones con `aria-disabled="true"` + `disabled`, `await apiClient.put(Cancelacion.rutaCancelar(folio))`.
    - Éxito: `enviando = false`; `avisoCreada.className = 'alert alert-success'`, `textContent = Cancelacion.textoCancelada(folio)`; `disparador = avisoCreada`; `modal().hide()`; `cargar()` sin `await`.
    - Error con `Resolucion.debeRecargar(e.status)`: mensaje en `detCancelarError` (visible); `cargar()` y `abrirDetalle(folio, disparador, { conservarAviso: true })` sin `await`; al terminar la recarga, si el botón ya no está, foco a `detCancelarError`.
    - Otro error (red, 400, 500): mensaje en `detCancelarError`, vuelve al estado inicial, foco a `btnCancelarSolicitud`.
    - `finally`: `enviando = false` y quitar `aria-disabled`.
  - Los clics en botones con `aria-disabled="true"` no hacen nada.
  - `modalEl` `hide.bs.modal`: `if (enviando) e.preventDefault()`.
  - `window.__misSolicitudesCancelar` no cambia (la petición PUT no se aborta; `apiClient.put` no acepta `signal`).

- [ ] **Step 5: Correr las pruebas**

Run: `dotnet test` y `node --test SistemaSolicitudes.Tests/Web/Js`
Expected: PASS en todo (1600 + 0 nuevas de .NET por ser ampliación; 136 de JS).

---

### Task 3: Verificación en el navegador

**Files:** ninguno (si algo falla, el arreglo va con su prueba en la Task que corresponda).

- [ ] **Step 1:** Levantar API y Web como dice la memoria ("Cómo probar en navegador"), entrar con `agarcia@sistemas.edu.mx` y tener una solicitud `PorAprobar` y otra `Pendiente` (crearlas desde "Nueva solicitud" o reusarlas con `UPDATE` como indica la memoria).
- [ ] **Step 2:** Comprobar, con teclado y con ratón: botón solo en esos estados; doble clic sobre `Cancelar solicitud` deja la confirmación abierta con foco en `No`; `No` regresa; `Sí, cancelar` cierra el modal, avisa y la solicitud aparece en "Canceladas"; Esc durante el envío no cierra (simular lentitud envolviendo `apiClient.put`).
- [ ] **Step 3:** 409 simulado (cancelar en otra pestaña la misma solicitud y luego aquí): mensaje en el modal, botón oculto tras recargar, foco en el mensaje.
- [ ] **Step 4:** Capturas a 360, 768 y 1280 px con el `<iframe>` fijo; sin desbordes en el pie del modal.
- [ ] **Step 5:** Parar mis servidores y avisarle a David que arranque los suyos.
