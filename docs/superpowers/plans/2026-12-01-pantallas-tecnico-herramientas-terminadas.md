# Pantallas del técnico, tramo 2 "Terminadas" y "Mis herramientas": plan de implementación

> **Para quien ejecute:** SUB-SKILL REQUERIDA: usar superpowers:subagent-driven-development (recomendada) o superpowers:executing-plans para implementar este plan tarea por tarea. Los pasos usan casillas (`- [ ]`).

**Goal:** el técnico revisa sus órdenes cerradas ("Terminadas") y ve y pide sus herramientas del almacén ("Mis herramientas"), con lo que cierra el rol `TECNICO`.

**Architecture:** "Terminadas" reutiliza la vista y el JS de "Terminadas" del jefe de oficina desde una acción nueva de `TecnicoController` (el mismo patrón que `JefeAreaController.NuevaSolicitud`). "Mis herramientas" es una vista nueva: tabla paginada de préstamos con chips de estado y un modal para pedir. La lógica pura va en `herramientas.js` (probada con `node:test`); `MisHerramientas.js` pinta la lista y `PedirHerramienta.js` maneja el modal.

**Tech Stack:** ASP.NET Core MVC (net10.0), Bootstrap 5.3.3, JavaScript sin dependencias, xUnit y `node:test` (corre dentro de `dotnet test`).

**Spec:** `docs\superpowers\specs\2026-12-01-pantallas-tecnico-herramientas-terminadas-design.md` (aprobada por David el 2026-12-01). Receta y lecciones: memoria `pantallas-web-por-rol`.

## Global Constraints

Rutas relativas a `C:\Users\chich\source\proyectos\SistemaSolicitudesWeb\`; la Web es `SistemaSolicitudesWeb\`, las pruebas `SistemaSolicitudes.Tests\`.

- Todo texto de la API se escribe con `textContent`; nunca `innerHTML`, `outerHTML`, `insertAdjacentHTML` ni `document.write`.
- Ningún script de vista usa `bootstrap` mientras se carga (`bootstrap.Modal.getOrCreateInstance` solo dentro de funciones).
- Ningún botón que pueda tener el foco usa `disabled`: `aria-disabled="true"` + clase `disabled`, y el listener ignora el clic.
- Dentro del guard `Resolucion.unaALaVez` solo va esperada la petición de la acción; las recargas van sin `await`.
- Tras un 404/409 se muestra el mensaje de la API y se recargan lista y opciones (`Resolucion.debeRecargar(status)`).
- Errores de carga con "Reintentar": `AvisoError.mostrarError(caja, mensaje, reintentar, { enfocar })` y `AvisoError.ocultarError(caja, destino)` de `js\Solicitante\aviso.js`.
- Navegador mínimo: Chrome o Edge actuales. Sin scroll horizontal a 360, 768 y 1280 px; objetivos táctiles de 40 px (44 con `pointer: coarse`, variable `--sol-objetivo`).
- Contratos de la API (JSON en camelCase). `GET api/Prestamos?estado=&pagina=&tamanoPagina=` (máx. 50; solo los del técnico, de más reciente a más antiguo) devuelve `{ pagina, tamanoPagina, total, datos: [{ id, numControl, codHerramientas, herramienta, cantidad, fechaPrestamo, fechaDevolucion, estado, observaciones, montoCobrado, fechaCobro }] }`, con `estado` en `Solicitada | Prestada | Devuelta | Perdida | Cobrada | Rechazada`. `GET api/Herramientas` devuelve una lista `[{ id, nombre, marca, numeroSerie, cantidad, prestadas, disponibles, estado, ... }]` (`estado` es el nombre; las pedibles son `"Activa"`). `POST api/Prestamos { numControl, codHerramientas, cantidad }` (cantidad 1 a 1000; solo órdenes internas propias en `Asignada`, `EnDiagnostico`, `EnProceso` o `EnPausa`; 409 si la orden ya no admite herramientas, si no hay piezas o si ya hay una petición igual pendiente).
- Mensajes de commit en español, sin línea `Co-Authored-By`. Nunca incluir `.vscode\` ni `Scripts\crear-perfil-vscode.ps1`. No hacer push.
- Pruebas: `dotnet test SistemaSolicitudes.Tests --filter "FullyQualifiedName~<Clase>"`; JavaScript: `node --test SistemaSolicitudes.Tests/Web/Js`; al cerrar cada tarea la suite completa. Parar la API y la Web antes de compilar.

## Review Focus

1. Doble clic o Enter repetido en "Enviar pedido": una sola petición. (Task 4: `unaALaVez`.)
2. Cantidad vacía, 0, negativa, decimal, `1e2`, mayor a las piezas disponibles o a 1000: no sale petición y el mensaje dice por qué. (Task 2: `validarPedido`.)
3. 409 al pedir (la orden ya no admite herramientas, se acabaron las piezas o la petición ya existe): se ve el mensaje de la API, el formulario conserva lo elegido y las opciones se recargan. (Task 4.)
4. Técnico sin órdenes abiertas o sin herramientas disponibles: el modal lo dice y no deja enviar. (Task 4.)
5. Texto con HTML en nombre de herramienta, motivo de rechazo u orden se ve literal; una respuesta tardía de un filtro anterior no pisa a la actual. (Tasks 3 y 4: `sinInnerHTML` cubre `js\Tecnico`; `AbortController` por carga.)

---

### Task 1: "Terminadas" del técnico (acción, subtítulo compartido, menú)

**Files:**
- Modify: `SistemaSolicitudesWeb\Controllers\Tecnico\TecnicoController.cs`
- Modify: `SistemaSolicitudesWeb\Views\JefeOficina\Terminadas.cshtml:13` (el subtítulo)
- Modify: `SistemaSolicitudesWeb\Services\Menu\MenuPorRol.cs` (`OpcionesTecnico` y su comentario)
- Test: `SistemaSolicitudes.Tests\Web\MenuPorRolTests.cs`, `SistemaSolicitudes.Tests\Web\IntegracionWebTests.cs`

**Interfaces:**
- Produces: acción `TecnicoController.Terminadas()` (GET `/Tecnico/Terminadas`); `ViewData["Subtitulo"]` (string, opcional) en `Views\JefeOficina\Terminadas.cshtml`.

- [ ] **Step 1: Escribir las pruebas que fallan**
  - `MenuPorRolTests`: renombrar `ElTecnicoVeMisOrdenesYCambiarContrasenaSinBuscador` a `ElTecnicoVeSusPantallasYCambiarContrasenaSinBuscador`; espera `["Mis órdenes", "Terminadas", "Cambiar contraseña"]` y `("Tecnico", "Terminadas")` en `Opciones[1]`.
  - `IntegracionWebTests`: `UnTecnicoAbreTerminadasConSuTablaYSuSubtitulo` (200; contiene `id="vistaTerminadas"`, `id="tbodyTerminadas"`, `id="modalDetalle"`, el texto `Tus órdenes cerradas` y no `Las órdenes que el jefe ejecutor ya cerró`; las tres `<script>` previas `Solicitante/aviso`, `Solicitante/paginacion`, `Solicitante/avance` antes de `JefeOficina/Terminadas.js`, como en `UnJefeDeOficinaAbreTerminadasConSuTablaYSuDetalle`); `UnJefeDeOficinaSigueViendoSuSubtituloEnTerminadas` (contiene `Las órdenes que el jefe ejecutor ya cerró`); agregar `[InlineData("/JefeOficina/Terminadas")]` a `UnTecnicoNoEntraALasPantallasDeOtrosRoles`; `LosDemasRolesNoEntranATerminadasDelTecnico` (`Theory` con los siete roles de `LosDemasRolesNoEntranAMisOrdenes`, GET `/Tecnico/Terminadas` → 302 a `/Login/Index`).

- [ ] **Step 2: Ejecutar y ver que fallan**

Run: `dotnet test SistemaSolicitudes.Tests --filter "FullyQualifiedName~MenuPorRolTests|FullyQualifiedName~IntegracionWebTests"`
Expected: FAIL (la opción y la ruta no existen).

- [ ] **Step 3: Implementar**
  - `TecnicoController.Terminadas()`: `[HttpGet]`, pone `ViewData["Subtitulo"] = "Tus órdenes cerradas, de la más reciente a la más antigua."` y devuelve `VistaPantalla("~/Views/JefeOficina/Terminadas.cshtml")` (sin `[Authorize]` propio: lo exige la clase).
  - `Terminadas.cshtml`: el `<p>` del subtítulo usa `@(ViewData["Subtitulo"] ?? "Las órdenes que el jefe ejecutor ya cerró, de la más reciente a la más antigua.")`.
  - `MenuPorRol.OpcionesTecnico`: agregar `new("Terminadas", "bi-check2-circle", "Tecnico", "Terminadas")` después de "Mis órdenes"; el comentario dice ahora que "Mis herramientas" llega con su pantalla.

- [ ] **Step 4: Ejecutar y ver que pasan**

Run: `dotnet test SistemaSolicitudes.Tests`
Expected: PASS toda la suite (incluida `NingunaOpcionApuntaAUnaAccionInexistente`).

- [ ] **Step 5: Commit**

```bash
git add SistemaSolicitudesWeb/Controllers/Tecnico/TecnicoController.cs SistemaSolicitudesWeb/Views/JefeOficina/Terminadas.cshtml SistemaSolicitudesWeb/Services/Menu/MenuPorRol.cs SistemaSolicitudes.Tests/Web/MenuPorRolTests.cs SistemaSolicitudes.Tests/Web/IntegracionWebTests.cs
git commit -m "Técnico: pantalla Terminadas (reutiliza la del jefe de oficina)"
```

### Task 2: Lógica pura de "Mis herramientas"

**Files:**
- Create: `SistemaSolicitudesWeb\wwwroot\js\Tecnico\herramientas.js`
- Test: `SistemaSolicitudes.Tests\Web\Js\herramientas.test.js`

**Interfaces:**
- Produces (`window.Herramientas` y `module.exports`, mismo patrón que `trabajo.js`):
  - `textoEstado(estado: string): string`
  - `notaDe(prestamo: { estado, observaciones, montoCobrado }): string`
  - `opcionesHerramientas(lista: HerramientaDto[]): { id: number, texto: string, disponibles: number }[]`
  - `opcionesOrdenes(lista: { numControl, tipoServicio }[]): { numControl: number, texto: string }[]`
  - `validarPedido({ numControl, codHerramientas, cantidad, disponibles }): string | null` (`cantidad` llega como texto del input)
  - `cuerpoPedido({ numControl, codHerramientas, cantidad }): { numControl: number, codHerramientas: number, cantidad: number }`
  - `MAXIMO_CANTIDAD = 1000`

- [ ] **Step 1: Escribir las pruebas que fallan** (`herramientas.test.js`, con `node:test`, como `trabajo.test.js`)
  - `textoEstado`: `Solicitada` → `Pedida, esperando al almacén`; `Prestada` → `En uso`; `Devuelta`, `Rechazada`, `Perdida`, `Cobrada` → su nombre; `undefined`, `null`, `''`, `'Nuevo'` y `'constructor'` → `En seguimiento`.
  - `notaDe`: `Rechazada` con observaciones `En reparación` → `Motivo: En reparación`; `Rechazada` sin observaciones → `''`; `Cobrada` y `Perdida` con `montoCobrado: 1500.5` → `Cobrado: $1,500.50`; `Cobrada` con `montoCobrado: null` → `''`; `Prestada` con observaciones → `''`.
  - `opcionesHerramientas`: de tres herramientas (`Activa` con 3 disponibles, `Activa` con 0, `Baja` con 2) deja solo la primera, con `texto` `Taladro (Bosch) · 3 disponibles` (sin la marca y sin paréntesis si la marca está vacía; `1 disponible` en singular) y `disponibles: 3`; una lista vacía o `null` da `[]`.
  - `opcionesOrdenes`: `{ numControl: 12, tipoServicio: 'Aire' }` → `{ numControl: 12, texto: '#12 · Aire' }`; sin `tipoServicio` → `#12`.
  - `validarPedido` devuelve `null` con `cantidad: '2'` y `disponibles: 3`, y estos mensajes exactos: sin orden (`numControl` vacío o 0) → `Elige la orden para la que pides la herramienta.`; sin herramienta → `Elige la herramienta.`; cantidad `''`, `'0'`, `'-1'`, `'2.5'`, `'1e2'`, `'abc'` → `La cantidad debe ser un número entero mayor a cero.`; `'4'` con `disponibles: 3` → `Solo hay 3 pieza(s) disponibles.`; `'1001'` con `disponibles: 5000` → `La cantidad no puede pasar de 1000.`
  - `cuerpoPedido({ numControl: '12', codHerramientas: '5', cantidad: ' 2 ' })` → `{ numControl: 12, codHerramientas: 5, cantidad: 2 }`.

- [ ] **Step 2: Ejecutar y ver que fallan**

Run: `node --test SistemaSolicitudes.Tests/Web/Js/herramientas.test.js`
Expected: FAIL (`Cannot find module .../herramientas.js`).

- [ ] **Step 3: Implementar `herramientas.js`** con las firmas de arriba. `textoEstado` busca con `Object.hasOwn` (no con `in`) para que `'constructor'` caiga en el valor por defecto; la cantidad se valida con `/^\d+$/` tras `trim()`; el monto se da formato con `Number(m).toLocaleString('es-MX', { style: 'currency', currency: 'MXN' })`.

- [ ] **Step 4: Ejecutar y ver que pasan**

Run: `node --test SistemaSolicitudes.Tests/Web/Js`
Expected: PASS.

- [ ] **Step 5: Commit**

```bash
git add SistemaSolicitudesWeb/wwwroot/js/Tecnico/herramientas.js SistemaSolicitudes.Tests/Web/Js/herramientas.test.js
git commit -m "Técnico: lógica pura de Mis herramientas (estados, opciones y validación del pedido)"
```

### Task 3: "Mis herramientas": vista, lista, chips de estado y paginación

**Files:**
- Modify: `SistemaSolicitudesWeb\Controllers\Tecnico\TecnicoController.cs`, `SistemaSolicitudesWeb\Services\Menu\MenuPorRol.cs`, `SistemaSolicitudesWeb\wwwroot\css\Tecnico\Tecnico.css`
- Create: `SistemaSolicitudesWeb\Views\Tecnico\MisHerramientas.cshtml`, `SistemaSolicitudesWeb\wwwroot\js\Tecnico\MisHerramientas.js`
- Test: `SistemaSolicitudes.Tests\Web\MenuPorRolTests.cs`, `SistemaSolicitudes.Tests\Web\IntegracionWebTests.cs`

**Interfaces:**
- Consumes: `Herramientas.textoEstado`, `Herramientas.notaDe` (Task 2); `Paginacion.estado(respuesta, 'préstamos', 'préstamo')`; `AvisoError`; `Resolucion.debeRecargar`.
- Produces: acción `TecnicoController.MisHerramientas()`; ids de la vista: `vistaMisHerramientas`, `avisoError`, `avisoResultado`, `tbodyPrestamos`, `estadoLista`, `paginacion`, `paginacionTexto`, `btnAnterior`, `btnSiguiente`; chips `.Sol-Filtro[data-estado]` dentro de `.Sol-Barra`. `MisHerramientas.js` expone `window.MisHerramientasLista = { recargar(): void, mostrarResultado(texto: string): void }` para el modal (Task 4).

- [ ] **Step 1: Escribir las pruebas que fallan**
  - `MenuPorRolTests`: la prueba del técnico espera ahora `["Mis órdenes", "Mis herramientas", "Terminadas", "Cambiar contraseña"]` y `("Tecnico", "MisHerramientas")` en `Opciones[1]`.
  - `IntegracionWebTests`: `UnTecnicoAbreMisHerramientasConSusControles` (200; contiene los ids de arriba y `data-estado=""`, `data-estado="Solicitada"`, `data-estado="Prestada"`, `data-estado="Rechazada"`; `<table role="table"`, `<caption`; scripts `Solicitante/aviso`, `Solicitante/paginacion`, `JefeArea/resolucion`, `Tecnico/herramientas` antes de `Tecnico/MisHerramientas.js`); `LosDemasRolesNoEntranAMisHerramientas` (los siete roles, 302 a `/Login/Index`); agregar `/Tecnico/MisHerramientas` a las rutas que el jefe de oficina y los demás no abren (la `Theory` nueva basta).

- [ ] **Step 2: Ejecutar y ver que fallan**

Run: `dotnet test SistemaSolicitudes.Tests --filter "FullyQualifiedName~MenuPorRolTests|FullyQualifiedName~IntegracionWebTests"`
Expected: FAIL.

- [ ] **Step 3: Implementar la vista, el controlador y el menú**
  - `TecnicoController.MisHerramientas()`: `[HttpGet]`, `VistaPantalla()`.
  - `MenuPorRol.OpcionesTecnico`: "Mis herramientas" (`bi-tools`) entre "Mis órdenes" y "Terminadas"; actualizar el comentario (el rol queda completo).
  - `MisHerramientas.cshtml`: misma estructura que `Views\Solicitante\MisSolicitudes.cshtml` y `Views\JefeOficina\Terminadas.cshtml`: encabezado "Mis herramientas" con el texto "Lo que has pedido y tienes prestado del almacén. El Encargado entrega y recibe en persona.", chips (Todas, Pedidas = `Solicitada`, En uso = `Prestada`, Devueltas = `Devuelta`, Rechazadas = `Rechazada`, Perdidas = `Perdida`, Cobradas = `Cobrada`; `aria-pressed`), `#avisoError`, `#avisoResultado` (región viva visible y vacía), tabla con columnas Herramienta (`th scope="row"`), Cantidad, Orden, Fecha, Estado, `#estadoLista` y el paginador. Cargar `Solicitante.css` y `Tecnico.css`.
  - `Tecnico.css`: estilos de la nota bajo el estado y del distintivo de cada estado (decide el constructor), sin desbordes a 360 px.

- [ ] **Step 4: Implementar `MisHerramientas.js`**

`GET /Proxy/Prestamos` con `{ pagina, tamanoPagina: 10, estado }` (sin `estado` cuando el chip es "Todas"), la misma estructura de `Terminadas.js` (nodos tomados de `#vistaMisHerramientas`, `window.__misHerramientasCancelar` que aborta la visita anterior, `AbortController` por carga que ignora respuestas tardías, error con "Reintentar", paginador con `aria-disabled`, mensaje vacío distinto con y sin filtro: `Todavía no has pedido herramientas.` / `No tienes herramientas en este estado.`) y chips como en `MisSolicitudes.js` (al cambiar de chip vuelve a la página 1). Cada fila: herramienta, cantidad, `#numControl`, `fechaPrestamo` con `toLocaleDateString('es-MX')`, `Herramientas.textoEstado(estado)` y, debajo, `Herramientas.notaDe(prestamo)` si no está vacía. Expone `window.MisHerramientasLista` (ver Interfaces); `mostrarResultado` escribe en `#avisoResultado`.

- [ ] **Step 5: Ejecutar y ver que pasan**

Run: `dotnet test SistemaSolicitudes.Tests`
Expected: PASS toda la suite (incluye `sinInnerHTML` y `sinBootstrapAlCargar` sobre los archivos nuevos).

- [ ] **Step 6: Commit**

```bash
git add SistemaSolicitudesWeb/Controllers/Tecnico SistemaSolicitudesWeb/Services/Menu SistemaSolicitudesWeb/Views/Tecnico/MisHerramientas.cshtml SistemaSolicitudesWeb/wwwroot/js/Tecnico/MisHerramientas.js SistemaSolicitudesWeb/wwwroot/css/Tecnico/Tecnico.css SistemaSolicitudes.Tests/Web
git commit -m "Técnico: pantalla Mis herramientas (lista de préstamos con estados, filtro y paginación)"
```

### Task 4: Pedir herramienta (modal)

**Files:**
- Modify: `SistemaSolicitudesWeb\Views\Tecnico\MisHerramientas.cshtml` (botón y modal), `SistemaSolicitudesWeb\wwwroot\css\Tecnico\Tecnico.css`
- Create: `SistemaSolicitudesWeb\wwwroot\js\Tecnico\PedirHerramienta.js`
- Test: `SistemaSolicitudes.Tests\Web\IntegracionWebTests.cs`

**Interfaces:**
- Consumes: `Herramientas.opcionesOrdenes`, `opcionesHerramientas`, `validarPedido`, `cuerpoPedido`, `MAXIMO_CANTIDAD` (Task 2); `Resolucion.unaALaVez`, `Resolucion.debeRecargar`; `window.MisHerramientasLista.recargar()` y `.mostrarResultado(texto)` (Task 3); `apiClient.get/post`.
- Produces: ids `btnPedir`, `modalPedir`, `modalPedirTitulo`, `formPedir`, `pedOrden`, `pedHerramienta`, `pedCantidad`, `pedDisponibles`, `pedCargando`, `errPedido`, `btnEnviarPedido`. `PedirHerramienta.js` se carga antes que `MisHerramientas.js` y se engancha por sí solo al botón (no define API pública).

- [ ] **Step 1: Escribir la prueba que falla**

En `IntegracionWebTests`: `UnTecnicoVeElModalParaPedirHerramienta` (GET `/Tecnico/MisHerramientas`: contiene los ids de arriba; `pedCantidad` con `type="number"`, `min="1"` y `step="1"`; `pedOrden` y `pedHerramienta` con `required`; el `<script>` `Tecnico/PedirHerramienta.js` aparece antes que `Tecnico/MisHerramientas.js`).

- [ ] **Step 2: Ejecutar y ver que falla**

Run: `dotnet test SistemaSolicitudes.Tests --filter "FullyQualifiedName~UnTecnicoVeElModalParaPedirHerramienta"`
Expected: FAIL.

- [ ] **Step 3: Implementar el marcado**

`btnPedir` en la cabecera de la vista (clase `btn btn-primary Sol-Boton`, `type="button"`, sin `data-bs-toggle`: el modal lo abre el script para poder cargar antes las opciones). `modalPedir` como el de `Terminadas.cshtml` (`modal fade`, `aria-labelledby`, título con `tabindex="-1"`): `pedCargando` (`role="status"`), `formPedir` con `select#pedOrden`, `select#pedHerramienta` (con `pedDisponibles` como texto de ayuda, `aria-describedby`), `input#pedCantidad` y `#errPedido` (`role="alert"`), y `#btnEnviarPedido` (`type="submit"`).

- [ ] **Step 4: Implementar `PedirHerramienta.js`**

Reglas (cada una se verifica a mano en la Task 5, salvo la validación que ya probó la Task 2):
  - Al pulsar `btnPedir`: abrir el modal (`bootstrap` solo dentro de la función) y cargar sin `await` en serie: `GET /Proxy/Ordenes` con `{ estado: 'Asignada,EnDiagnostico,EnProceso,EnPausa', tamanoPagina: 50, orden: 'antiguas' }` y `GET /Proxy/Herramientas`, con un `AbortController` por apertura que se aborta al cerrar. Comentario `shortcut: primeras 50 órdenes abiertas (tope de la API); subir si un técnico llega a tener más`.
  - Llenar los `<select>` con `<option>` creadas con `textContent` (`opcionesOrdenes`, `opcionesHerramientas`). Sin órdenes: texto `No tienes órdenes abiertas para pedir herramientas.`; sin herramientas: `No hay herramientas disponibles por ahora.`; en cualquiera de los dos casos `btnEnviarPedido` queda `aria-disabled="true"` y el clic se ignora. Error de carga: `#errPedido` con el mensaje de la API y un botón "Reintentar".
  - Al elegir herramienta: `pedDisponibles` dice `N disponibles` y `pedCantidad.max` toma ese valor.
  - Enviar (submit del formulario, protegido con `Resolucion.unaALaVez`): `validarPedido` con el `disponibles` de la herramienta elegida; si hay mensaje, va a `#errPedido` y no sale petición. Si no, `await apiClient.post('/Proxy/Prestamos', Herramientas.cuerpoPedido(...))`.
  - Éxito: cerrar el modal, vaciar el formulario, `MisHerramientasLista.mostrarResultado('Petición enviada. El Encargado la entregará.')`, `MisHerramientasLista.recargar()` sin `await`, foco en `btnPedir`.
  - Error: mensaje de la API en `#errPedido`, el formulario conserva lo elegido; con 404/409 (`debeRecargar`) se recargan sin `await` las opciones de herramientas y órdenes conservando la selección si sigue existiendo.

- [ ] **Step 5: Ejecutar y ver que pasan**

Run: `dotnet test SistemaSolicitudes.Tests`
Expected: PASS toda la suite.

- [ ] **Step 6: Commit**

```bash
git add SistemaSolicitudesWeb/Views/Tecnico/MisHerramientas.cshtml SistemaSolicitudesWeb/wwwroot/js/Tecnico/PedirHerramienta.js SistemaSolicitudesWeb/wwwroot/css/Tecnico/Tecnico.css SistemaSolicitudes.Tests/Web/IntegracionWebTests.cs
git commit -m "Técnico: pedir herramienta desde Mis herramientas"
```

### Task 5: Verificación en navegador y revisor

**Files:** ninguno nuevo (los arreglos que salgan van en su archivo, con su prueba si es lógica).

- [ ] **Step 1: Levantar API y Web y preparar datos**

Seguir "Cómo probar en navegador" de la memoria `pantallas-web-por-rol` (API `https://localhost:7286`, Web `https://localhost:7086`, `ASPNETCORE_ENVIRONMENT=Development`). Con un script de Python en el scratchpad y la API real: préstamos de `tecnico.perez@sistemas.edu.mx` en cada estado (el técnico pide; `encargado@sistemas.edu.mx` entrega con `PUT api/Prestamos/{id}/Entrega`, rechaza con `.../Rechazo` y motivo, recibe con `.../Devolucion`, y registra `.../Perdida` y `.../Cobro`), y órdenes cerradas del técnico.

- [ ] **Step 2: Recorrer "Mis herramientas"**

Esperado en cada punto: los seis estados con su texto y la nota (`Motivo: ...`, monto); cada chip filtra y vuelve a la página 1; paginación con más de 10 préstamos; pedir con éxito (aviso, fila nueva "Pedida, esperando al almacén", foco en el botón); doble clic en "Enviar pedido" (una sola petición en la red); cantidad `0`, `2.5`, mayor a las disponibles (sin petición); pedir la misma herramienta y orden dos veces (409 con su mensaje y el formulario intacto); técnico sin órdenes abiertas (modal avisa y no envía); nombre de herramienta con `<b>x</b>` visible literal.

- [ ] **Step 3: Recorrer "Terminadas"**

Esperado: solo las cerradas del técnico (no las de otro), de la más reciente a la más antigua, detalle en el modal con foco devuelto al cerrar, subtítulo del técnico, mensaje `Todavía no hay órdenes cerradas.` con un técnico sin cerradas (`tecnico.torres@sistemas.edu.mx`).

- [ ] **Step 4: Anchos y teclado**

Cargar ambas pantallas a 360, 768 y 1280 px (iframe de mismo origen, ver la memoria) y comprobar sin scroll horizontal; recorrer el modal solo con teclado (Tab, Enter, Esc) y confirmar que el foco nunca cae en `<body>`.

- [ ] **Step 5: Revisor y suite final**

Run: `dotnet test SistemaSolicitudes.Tests`
Expected: PASS (1511 pruebas más las nuevas).
Despachar al revisor habitual sobre los commits de este plan, corregir lo que encuentre (con la prueba que lo pruebe) y volver a revisar hasta que no haya hallazgos.

- [ ] **Step 6: Commit de los arreglos del revisor** (si los hubo)

```bash
git add <archivos corregidos>
git commit -m "Técnico: arreglos del revisor en Mis herramientas y Terminadas"
```
