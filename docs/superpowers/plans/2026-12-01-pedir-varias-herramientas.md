# Pedir varias herramientas en un mismo pedido: plan de implementación

> **Para quien ejecute:** SUB-SKILL REQUERIDA: usar superpowers:executing-plans (inline) o superpowers:subagent-driven-development para implementar este plan tarea por tarea. Los pasos usan casillas (`- [ ]`).

**Goal:** que el modal "Pedir herramienta" deje armar una lista de herramientas con su cantidad para una orden y mande una petición por herramienta.

**Architecture:** la lógica pura (validar la lista y resumir el envío) va en `herramientas.js` con pruebas `node:test`; `PedirHerramienta.js` arma la lista como el material de `PanelEjecucion.js`, manda una petición por línea en orden y deja solo las que fallaron. La API no cambia.

**Tech Stack:** ASP.NET Core MVC (net10.0), Bootstrap 5.3.3, JavaScript sin dependencias, xUnit y `node:test` (corre dentro de `dotnet test`).

**Spec:** `docs\superpowers\specs\2026-12-01-pedir-varias-herramientas-design.md` (aprobada por David el 2026-12-01). Contexto previo: `docs\superpowers\plans\2026-12-01-pantallas-tecnico-herramientas-terminadas.md` y memoria `pantallas-web-por-rol`.

## Global Constraints

Rutas relativas a `C:\Users\chich\source\proyectos\SistemaSolicitudesWeb\`; la Web es `SistemaSolicitudesWeb\`, las pruebas `SistemaSolicitudes.Tests\`.

- Todo texto de la API se escribe con `textContent`; nunca `innerHTML`. Ningún script de vista usa `bootstrap` al cargar. Ningún botón con foco usa `disabled` (`aria-disabled` + clase `disabled`). Dentro de `Resolucion.unaALaVez` solo se esperan las peticiones del envío; las recargas van sin `await`.
- Límites que el navegador repite: de 1 a 30 líneas (`MAXIMO_LINEAS = 30`); cantidad entera mayor a cero (solo dígitos), sin pasar de las piezas disponibles ni de 1000 (`MAXIMO_CANTIDAD`); sin repetir herramienta.
- API sin cambios: `POST api/Prestamos { numControl, codHerramientas, cantidad }` por herramienta; 409 si la orden ya no admite herramientas, faltan piezas o ya hay una petición igual pendiente. Errores con `e.message` de la API y `e.status`.
- Mensajes de commit en español, sin línea `Co-Authored-By`. Nunca incluir `.vscode\` ni `Scripts\crear-perfil-vscode.ps1`. No hacer push.
- Pruebas: `dotnet test SistemaSolicitudes.Tests --filter "FullyQualifiedName~<Clase>"`; JavaScript: `node --test SistemaSolicitudes.Tests/Web/Js`; al cerrar cada tarea la suite completa. Parar la API y la Web antes de `dotnet test` (bloquean los DLL). Si se prueba en el navegador, usar un solo usuario y no mezclar con otra sesión en el mismo Chrome (se pisan las cookies de `localhost`).

## Review Focus

1. Doble clic o Enter repetido en "Enviar pedido": una sola tanda de peticiones. (Task 2: `unaALaVez`.)
2. Misma herramienta dos veces, cantidad vacía, 0, decimal, `1e2`, mayor a las disponibles o a 1000, lista vacía o de más de 30: no sale ninguna petición y el mensaje dice por qué. (Task 1: `validarPedido`, `validarLineas`.)
3. Fallo a medias (una línea da 409 y las otras salen bien): se quitan de la lista las que salieron bien, quedan solo las que fallaron, y el aviso dice cuántas salieron y por qué falló cada una. Reenviar no repite las ya pedidas. (Tasks 1 y 2.)
4. Herramienta elegida o cantidad escrita sin agregar: el envío avisa y no manda nada; Enter en la cantidad agrega la línea y no envía. (Task 2.)
5. Nombre de herramienta con HTML se ve literal en la lista de líneas y en los avisos; Quitar devuelve el foco a un lugar vivo. (Task 2.)

---

### Task 1: Lógica pura de la lista de líneas

**Files:**
- Modify: `SistemaSolicitudesWeb\wwwroot\js\Tecnico\herramientas.js`
- Test: `SistemaSolicitudes.Tests\Web\Js\herramientas.test.js`

**Interfaces:**
- Produces (se agregan a `window.Herramientas` y `module.exports`; `MAXIMO_CANTIDAD`, `textoEstado`, `notaDe`, `mensajeConMotivo`, `opcionesHerramientas`, `opcionesOrdenes` y `cuerpoPedido` no cambian):
  - `MAXIMO_LINEAS = 30`
  - `leerCantidad(texto: string): number` — el entero si el texto (sin espacios de los lados) son solo dígitos; `NaN` si no (vacío, `-1`, `2.5`, `1e2`, `abc`, `null`).
  - `validarLineas(lineas: { codHerramientas: number, nombre: string, cantidad: number, disponibles: number }[]): string | null`
  - `validarPedido(numControl: string | number, lineas): string | null` — **cambia** (antes recibía una sola herramienta).
  - `resumenDelEnvio(resultados: { nombre: string, error: string | null }[]): { todasOk: boolean, texto: string }`

- [ ] **Step 1: Escribir las pruebas que fallan** (en `herramientas.test.js`; el helper `pedido()` y las pruebas de `validarPedido` actuales se reemplazan por estas, el resto del archivo no cambia)
  - Helper: `const linea = (extra = {}) => ({ codHerramientas: 5, nombre: 'Taladro', cantidad: 2, disponibles: 3, ...extra });`
  - `leerCantidad`: `'2'` → `2`; `' 12 '` → `12`; `'0'` → `0`; `''`, `'-1'`, `'2.5'`, `'1e2'`, `'abc'`, `' '`, `null`, `undefined` → `NaN` (`Number.isNaN`).
  - `validarLineas([linea()])` → `null`; `[]` → `null` (la lista vacía la rechaza `validarPedido`, no esta función); mensajes exactos:
    - 31 líneas distintas → `Un pedido no puede llevar más de 30 herramientas.` (y 30 → `null`);
    - cantidad `NaN`, `0`, `-1` o `2.5` en alguna línea → `La cantidad debe ser un número entero mayor a cero.`;
    - dos líneas con el mismo `codHerramientas` → `No repitas la misma herramienta: suma sus piezas en una sola línea.`;
    - `cantidad: 4, disponibles: 3, nombre: 'Taladro'` → `Solo hay 3 pieza(s) disponibles de Taladro.`;
    - `cantidad: 1001, disponibles: 5000` → `La cantidad no puede pasar de 1000.` (y `1000` → `null`).
  - `validarPedido`: `validarPedido(12, [linea()])` → `null`; `''`, `0`, `'0'`, `null`, `undefined` como orden → `Elige la orden para la que pides la herramienta.`; `validarPedido(12, [])` → `Agrega al menos una herramienta.`; `validarPedido(12, [linea(), linea()])` → el mensaje de repetida (delega en `validarLineas`).
  - `resumenDelEnvio`:
    - `[{ nombre: 'Taladro', error: null }]` → `{ todasOk: true, texto: 'Petición enviada. El Encargado la entregará.' }`;
    - tres sin error → `{ todasOk: true, texto: '3 peticiones enviadas. El Encargado las entregará.' }`;
    - `[{ nombre: 'Taladro', error: null }, { nombre: 'Llave', error: 'Esa herramienta ya está pedida en esta orden y espera la entrega.' }, { nombre: 'Pinza', error: 'Sin piezas' }]` → `{ todasOk: false, texto: '1 de 3 peticiones enviadas. No se pudo pedir Llave: Esa herramienta ya está pedida en esta orden y espera la entrega. No se pudo pedir Pinza: Sin piezas.' }` (el punto final se agrega solo si el error no termina en punto);
    - una sola con error `'Sin piezas.'` → `{ todasOk: false, texto: 'No se pudo pedir Taladro: Sin piezas.' }`; dos con error y ninguna ok → sin el prefijo `0 de 2…`.

- [ ] **Step 2: Ejecutar y ver que fallan**

Run: `node --test SistemaSolicitudes.Tests/Web/Js/herramientas.test.js`
Expected: FAIL (`leerCantidad`, `validarLineas` y `resumenDelEnvio` no son funciones; `validarPedido` con la firma nueva da otro resultado).

- [ ] **Step 3: Implementar en `herramientas.js`** las firmas de Interfaces. Orden de comprobación de `validarLineas`: más de 30; cantidad no entera o menor a 1; repetidas; más que las disponibles; más de `MAXIMO_CANTIDAD`. `validarPedido` comprueba primero la orden (entero mayor a cero), luego que haya líneas, luego delega en `validarLineas`. Se borran la firma vieja de `validarPedido` y sus mensajes `Elige la herramienta.`, `Solo hay N pieza(s) disponibles.`; `cuerpoPedido` queda igual. Se exportan las funciones y `MAXIMO_LINEAS` en `api`.

- [ ] **Step 4: Ejecutar y ver que pasan**

Run: `node --test SistemaSolicitudes.Tests/Web/Js`
Expected: PASS.

- [ ] **Step 5: Commit**

```bash
git add SistemaSolicitudesWeb/wwwroot/js/Tecnico/herramientas.js SistemaSolicitudes.Tests/Web/Js/herramientas.test.js
git commit -m "Técnico: lógica pura para pedir varias herramientas (líneas, validación y resumen del envío)"
```

> Nota: tras este commit `PedirHerramienta.js` aún llama a la firma vieja de `validarPedido`; la pantalla queda rota hasta la Task 2, que va en el mismo bloque de trabajo. No se despliega entre una tarea y otra.

### Task 2: Modal con varias líneas

**Files:**
- Modify: `SistemaSolicitudesWeb\Views\Tecnico\MisHerramientas.cshtml` (el modal), `SistemaSolicitudesWeb\wwwroot\js\Tecnico\PedirHerramienta.js`
- Test: `SistemaSolicitudes.Tests\Web\IntegracionWebTests.cs` (`UnTecnicoVeElModalParaPedirHerramienta`)

**Interfaces:**
- Consumes: `Herramientas.leerCantidad`, `validarLineas`, `validarPedido(numControl, lineas)`, `resumenDelEnvio`, `cuerpoPedido`, `opcionesHerramientas`, `opcionesOrdenes`, `mensajeConMotivo` (Task 1 y anteriores); `Resolucion.unaALaVez`; `window.MisHerramientasLista.recargar()`, `.mostrarResultado(texto)`, `.limpiarResultado()`; `AvisoError`.
- Produces: ids nuevos `btnAgregarHerramienta` (botón `type="button"`) y `pedLineas` (`<ul class="TE-Usados" aria-label="Herramientas del pedido">`).

- [ ] **Step 1: Actualizar la prueba que falla**

En `UnTecnicoVeElModalParaPedirHerramienta`: agregar `btnAgregarHerramienta` y `pedLineas` a los ids esperados; `pedCantidad` conserva `type="number"`, `min="1"`, `step="1"` pero **ya no** `required`, y `pedHerramienta` tampoco (`Assert.DoesNotContain("required", ...)` sobre la etiqueta de cada uno, con el comentario de por qué: con la lista armada, un campo vacío de la línea en curso no debe bloquear el envío); `pedOrden` sigue `required`. Se conservan las aserciones de orden de los `<script>`.

- [ ] **Step 2: Ejecutar y ver que falla**

Run: `dotnet test SistemaSolicitudes.Tests --filter "FullyQualifiedName~UnTecnicoVeElModalParaPedirHerramienta"`
Expected: FAIL (faltan los ids y los campos siguen `required`).

- [ ] **Step 3: Implementar el marcado**

En el modal: el bloque de herramienta y cantidad pasa a ser una fila de elección (como `TE-Material` en "Terminar trabajo", con `Herramienta`, `Cantidad` y el botón "Agregar herramienta", `btn btn-outline-secondary Sol-Boton`) seguida de `ul#pedLineas`; se quita `required` de `pedHerramienta` y `pedCantidad`; el texto `pedDisponibles` se conserva. El resto del modal (orden, `pedCargando`, `errPedido`, pie) no cambia.

- [ ] **Step 4: Implementar `PedirHerramienta.js`**

Reglas (se verifican a mano en la Task 3; la validación ya la prueban las de la Task 1):
  - Estado `lineas = []` (`{ codHerramientas, nombre, cantidad, disponibles }`), pintada en `#pedLineas` con `<li>` creados con `textContent` (`nombre · cantidad`) y un botón "Quitar" con `aria-label="Quitar <nombre>"`; al quitar, el foco pasa a `pedHerramienta`.
  - "Agregar herramienta" (y Enter en `pedCantidad`, con `preventDefault`): exige herramienta elegida (si no, `Elige la herramienta.` y foco en el select), lee la cantidad con `Herramientas.leerCantidad`, revisa `validarLineas([...lineas, nueva])` y, si hay mensaje, lo muestra como error de envío; si no, agrega la línea, vacía el select y la cantidad y devuelve el foco al select.
  - Al recargar las opciones (`cargarOpciones`), cada línea ya agregada actualiza su `disponibles` con la existencia más reciente (0 si la herramienta ya no se ofrece).
  - Enviar (submit, dentro de `unaALaVez`): si hay herramienta elegida o cantidad escrita sin agregar → `Tienes una herramienta sin agregar: pulsa "Agregar herramienta" o bórrala.` y foco en el botón agregar; luego `validarPedido(orden, lineas)` (si da mensaje, sale como error de envío, sin peticiones). Después, un `for` sobre las líneas: `await apiClient.post('/Proxy/Prestamos', Herramientas.cuerpoPedido({ numControl, codHerramientas, cantidad }))`, guardando `{ nombre, error: e.message || 'No se pudo enviar el pedido.' }` si falla y `error: null` si no (sin detener el `for`).
  - Con `resumenDelEnvio(resultados)`: si `todasOk`, se vacía la lista, se reinicia el formulario, se cierra el modal, `mostrarResultado(texto)` y `recargar()` (sin `await`). Si no, se quitan de `lineas` las que salieron bien, el aviso del modal es `texto` (tipo de error de envío), y se llaman sin `await` `cargarOpciones()` y `MisHerramientasLista.recargar()`; el formulario conserva la orden y las líneas fallidas.
  - Al abrir el modal se vacía la lista. Se mantienen sin cambio: el manejo de `tipoError`, `motivoEnvio`, el mensaje de espera mientras cargan las opciones y el foco de vuelta a "Pedir herramienta" al cerrar.

- [ ] **Step 5: Ejecutar y ver que pasan**

Run: `dotnet test SistemaSolicitudes.Tests`
Expected: PASS toda la suite (incluye `sinInnerHTML` y `sinBootstrapAlCargar`).

- [ ] **Step 6: Commit**

```bash
git add SistemaSolicitudesWeb/Views/Tecnico/MisHerramientas.cshtml SistemaSolicitudesWeb/wwwroot/js/Tecnico/PedirHerramienta.js SistemaSolicitudes.Tests/Web/IntegracionWebTests.cs
git commit -m "Técnico: pedir varias herramientas en un mismo pedido (una petición por herramienta)"
```

### Task 3: Verificación en el navegador y revisor

**Files:** ninguno nuevo (los arreglos van en su archivo, con su prueba si es lógica).

- [ ] **Step 1: Levantar API y Web** con la receta de la memoria `pantallas-web-por-rol`, con el usuario `tecnico.torres@sistemas.edu.mx` (sesión única en el navegador). Si hace falta, crear con la API órdenes y herramientas disponibles como en el plan anterior.

- [ ] **Step 2: Recorrer el modal**

Esperado en cada punto: agregar tres herramientas a una orden y enviarlas: tres filas nuevas "Pedida, esperando al almacén" y el aviso `3 peticiones enviadas…`; la misma herramienta dos veces (mensaje de repetida, sin petición); cantidad `0`, `2.5` y mayor a las disponibles (sin petición); lista vacía (`Agrega al menos una herramienta.`); herramienta elegida sin agregar (aviso, sin petición); Enter en la cantidad agrega y no envía; doble clic en "Enviar pedido" (una sola tanda en la pestaña de red); fallo a medias (agregar una herramienta que ya tenga petición pendiente en esa orden junto con otras dos: salen dos, queda una línea y el aviso dice `2 de 3 peticiones enviadas. No se pudo pedir …`); Quitar deja el foco en el select; nombre con `<b>x</b>` visible literal; 360 px sin scroll horizontal.

- [ ] **Step 3: Revisor y suite final**

Parar la API y la Web. Run: `dotnet test SistemaSolicitudes.Tests`
Expected: PASS. Despachar al revisor final sobre los commits de este plan, corregir lo Critical e Important con su prueba y dejar los menores anotados para David.

- [ ] **Step 4: Commit de los arreglos del revisor** (si los hubo)

```bash
git add <archivos corregidos>
git commit -m "Técnico: arreglos del revisor al pedir varias herramientas"
```
