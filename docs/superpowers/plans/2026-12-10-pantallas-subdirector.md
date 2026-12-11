# Pantallas del subdirector (SUBDIR_ADMIN) Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** El subdirector entra a la Web y ve dos pantallas reales ("Por dar visto bueno" e "Historial") con datos de ejemplo, sin llamar a la API.

**Architecture:** Lógica pura en `vistoBueno.js` (probada con `node:test`), una fuente de ejemplo `fuenteSubdirector.js` con la misma forma que tendrá el cliente de la API (cada método marcado `// CONECTAR:`), y dos pantallas Razor + JS + CSS que solo hablan con la fuente. El rol se habilita con la receta de siempre (`Roles.Destinos`, `MenuPorRol`, controlador con `[Authorize]`).

**Tech Stack:** ASP.NET Core MVC (Razor), Bootstrap 5 + Bootstrap Icons, JavaScript sin framework (IIFE con `window.X` y `module.exports`), xUnit, `node --test`.

**Spec:** `C:\Users\chich\source\proyectos\sistemaSolicitudesWeb\docs\superpowers\specs\2026-12-10-pantallas-subdirector-design.md`

## Global Constraints

- Sin llamadas a la API: toda lectura y acción pasa por `FuenteSubdirector`; cada lugar de una llamada futura lleva `// CONECTAR: <MÉTODO> <ruta>`.
- Franja fija en las dos pantallas, texto exacto: "Datos de ejemplo: esta pantalla todavía no está conectada al sistema." (`role="note"`).
- Motivo de rechazo: 1 a 500 caracteres tras `trim()` (`VistoBueno.MAXIMO_MOTIVO = 500`); NO usar `Resolucion.cuerpoRechazo` (250).
- Todo texto de datos con `textContent`, nunca `innerHTML` (vigilancia `sinInnerHTML.test.js`). `bootstrap` solo dentro de funciones (vigilancia `sinBootstrapAlCargar.test.js`).
- Botones de acción: `aria-disabled="true"` + clase `disabled`, nunca el atributo `disabled`.
- "Rechazar" y "No rechazar" en la misma `.Sol-Ranura`; el que no toca con `.Sol-Oculto`. "Sí, rechazar la orden" debajo del cuadro de texto.
- Tras una acción el detalle no salta a otra orden.
- Chrome y Edge actuales; 360, 768 y 1280 px sin desbordes.
- Antes de escribir HTML, CSS o JS: Context7 y modern-web-guidance; anotar las guías usadas en el ledger.
- Sin commits (David los pide). No tocar `.vscode\` ni `Scripts\crear-perfil-vscode.ps1`.
- **Otra sesión trabaja a la vez** (pantalla "Usuarios" del SUPER_ADMIN) y edita `MenuPorRol.cs`, `MenuPorRolTests.cs`, `IntegracionWebTests.cs`, `sinInnerHTML.test.js` y `sinBootstrapAlCargar.test.js`. Releer cada uno justo antes de editarlo, cambiar con `Edit` de anclas pequeñas (nunca `Write` sobre ellos) y no borrar líneas que no sean nuestras. Si `dotnet build` o `dotnet test` fallan por DLL bloqueados o por archivos de la otra pantalla a medio hacer, esperar y repetir; no "arreglar" código ajeno.

## Review Focus

1. **Doble clic en cada botón del detalle** (Dar visto bueno, Rechazar, No rechazar, Sí rechazar): una sola acción y nunca un rechazo o un visto bueno sin querer. Prueba: guarda `unaALaVez` en Task 3 y comprobación manual en Task 6.
2. **Textos largos y con `<b>`** (descripción y diagnóstico de 500, proveedor largo): sin desborde a 360 px y el `<b>` visible como texto. Prueba: datos de Task 2 y vigilancia `sinInnerHTML`; vista en Task 6.
3. **Orden externa** (sin dictamen ni decisiones): el detalle no muestra un dictamen vacío ni "—" de costo. Prueba en Task 1 (`esExterna`) y en Task 3 (paneles por `id`).
4. **Cambiar de orden con el rechazo abierto o con texto escrito:** el bloque se cierra y se limpia; el motivo de una orden no se queda en otra. Prueba manual en Task 6; el código en Task 3 (`limpiarRechazo()` en cada `seleccionar`).
5. **Navegación sin recargar** (`Navegacion.js`): entrar dos veces a la pantalla no duplica oyentes ni pisa la visita nueva. Patrón `window.__sdCancelar` en Tasks 3 y 4; comprobación en Task 6.

---

### Task 1: Lógica pura (`vistoBueno.js`)

**Files:**
- Create: `C:\Users\chich\source\proyectos\sistemaSolicitudesWeb\SistemaSolicitudesWeb\wwwroot\js\Subdirector\vistoBueno.js`
- Create: `C:\Users\chich\source\proyectos\sistemaSolicitudesWeb\SistemaSolicitudes.Tests\Web\Js\vistoBueno.test.js`

**Interfaces:**
- Produces `window.VistoBueno` / `module.exports`:
  - `MAXIMO_MOTIVO = 500`
  - `cuerpoRechazo(motivo: string|null|undefined): {motivo: string} | null`
  - `textoResultado(accion: 'vistoBueno'|'rechazo', numControl: number, conectado: boolean): string`
  - `textoPendientes(total: number): string`
  - `esExterna(orden: {proveedorExterno?: string|null}): boolean`
  - `ordenarPendientes(ordenes: OrdenListaDto[]): OrdenListaDto[]` (copia; no muta)
  - `ultimaDecisionDelPaso(decisiones: DecisionAutorizacionDto[], paso: string): DecisionAutorizacionDto | null`
  - `textoPaso(paso: string): string`, `textoResolucion(resolucion: string): string`, `textoDecision(resolucion: string): string`
  - `textoDondeVa(autorizacion: string, estado: string, textoEstado?: (e:string)=>string): string`
  - `filasHistorial(items: {orden, autorizacion}[], textoEstado?): FilaHistorial[]` con `FilaHistorial = { numControl, tipoServicio, resolucion, fecha, usuario, dondeVa }`
  - `filtrarHistorial(filas: FilaHistorial[], filtro: ''|'Aprobada'|'Rechazada'): FilaHistorial[]`
  - `ordenarHistorial(filas: FilaHistorial[], orden: 'recientes'|'antiguas'): FilaHistorial[]` (copia)
  - `textoMoneda(valor: number|null|undefined): string`, `textoFecha(iso: string|null|undefined): string`

- [ ] **Step 1: Pruebas que fallan** (`vistoBueno.test.js`, mismo estilo que `resolucion.test.js`):
  - `cuerpoRechazo('  Ya hay uno en almacén  ')` → `{ motivo: 'Ya hay uno en almacén' }`; `''`, `'   '`, `null`, `undefined` → `null`; 500 `'a'` → objeto; 501 → `null`.
  - `textoResultado('vistoBueno', 12, false)` → `'Pendiente de conectar: aquí se daría el visto bueno a la orden 12.'`; `('rechazo', 12, false)` → `'Pendiente de conectar: aquí se rechazaría la orden 12 con tu motivo.'`; `('vistoBueno', 12, true)` → `'Visto bueno dado a la orden 12. El gasto pasó a Finanzas.'`; `('rechazo', 12, true)` → `'Orden 12 rechazada. El jefe ejecutor verá tu motivo.'`
  - `textoPendientes(0)` → `'No hay órdenes esperando tu visto bueno.'`; `(1)` → `'1 orden espera tu visto bueno'`; `(3)` → `'3 órdenes esperan tu visto bueno'`.
  - `esExterna({proveedorExterno:'Refrigeración del Norte'})` → true; `null`, `''`, `undefined` → false.
  - `ordenarPendientes`: con [Normal 2026-12-01 n=5, Urgente 2026-12-03 n=7, Normal 2026-11-28 n=9, Urgente 2026-12-02 n=8] devuelve n = [8, 7, 9, 5]; empate de fecha ordena por `numControl`; el arreglo de entrada no cambia.
  - `ultimaDecisionDelPaso([{paso:'PorValidar'},{paso:'PorVoBo',resolucion:'Rechazada'},{paso:'Rechazada',resolucion:'Reabierta'},{paso:'PorVoBo',resolucion:'Aprobada'}], 'PorVoBo').resolucion` → `'Aprobada'`; sin coincidencias o `null`/`undefined` → `null`.
  - `textoPaso`: `PorValidar`→`'Validación del jefe ejecutor'`, `PorVoBo`→`'Visto bueno del subdirector'`, `PorPresupuesto`→`'Finanzas'`, `Rechazada`→`'Después del rechazo'`, otro → el mismo texto.
  - `textoResolucion`: `Aprobada`→`'Aprobada'`, `Rechazada`→`'Rechazada'`, `Reabierta`→`'Reabierta'`, `Cancelada`→`'Orden cancelada'`.
  - `textoDecision('Aprobada')` → `'Visto bueno'`; `('Rechazada')` → `'Rechazada'`.
  - `textoDondeVa`: `('PorPresupuesto','EnDiagnostico')`→`'En Finanzas'`; `('Autorizada','EnProceso', e => e === 'EnProceso' ? 'En proceso' : e)`→`'Gasto autorizado · En proceso'`; `('Rechazada','EnDiagnostico')`→`'Rechazada: espera al jefe ejecutor'`; `('PorValidar','EnDiagnostico')`→`'Reabierta: la revisa el jefe ejecutor'`; `('PorVoBo','Asignada')`→`'Espera otra vez el visto bueno'`; `('Rechazada','Cancelada')` y `('Autorizada','Cancelada')`→`'Orden cancelada'`.
  - `filasHistorial`: un item sin decisión `PorVoBo` se omite; uno con dos decisiones `PorVoBo` toma la última (resolución, fecha y usuario de esa).
  - `filtrarHistorial(filas,'')` devuelve todas; `'Aprobada'` y `'Rechazada'` filtran por `resolucion`.
  - `ordenarHistorial(filas,'recientes')` por `fecha` descendente, `'antiguas'` ascendente; no muta.
  - `textoMoneda(4850)` → `'$4,850.00'`; `(null)` → `''`. `textoFecha('2026-12-05T10:30:00')` → `'05/12/2026'`; `(null)` → `''`.
- [ ] **Step 2:** `node --test SistemaSolicitudes.Tests/Web/Js/vistoBueno.test.js` → FAIL (no existe el módulo).
- [ ] **Step 3:** Implementar `vistoBueno.js` (IIFE como `JefeArea\resolucion.js`; `textoMoneda` con `toLocaleString('es-MX', { style: 'currency', currency: 'MXN' })` y quitar el prefijo `MX` si lo agrega; `textoFecha` con `toLocaleDateString('es-MX', { day: '2-digit', month: '2-digit', year: 'numeric' })`).
- [ ] **Step 4:** `node --test SistemaSolicitudes.Tests/Web/Js` → PASS (todas, también las de la otra sesión que ya pasaban).

---

### Task 2: Fuente de ejemplo (`fuenteSubdirector.js`)

**Files:**
- Create: `C:\Users\chich\source\proyectos\sistemaSolicitudesWeb\SistemaSolicitudesWeb\wwwroot\js\Subdirector\fuenteSubdirector.js`
- Create: `C:\Users\chich\source\proyectos\sistemaSolicitudesWeb\SistemaSolicitudes.Tests\Web\Js\fuenteSubdirector.test.js`

**Interfaces:**
- Consumes: `VistoBueno.cuerpoRechazo` (Node: `require('./vistoBueno.js')`; navegador: `window.VistoBueno`).
- Produces `window.FuenteSubdirector = { crear }` / `module.exports = { crear, EJEMPLO }`. `crear()` devuelve una fuente con copia profunda (`structuredClone`) de `EJEMPLO`:
  - `conectado: false`
  - `async pendientes(): OrdenListaDto[]` — `// CONECTAR: GET api/Ordenes?autorizacion=PorVoBo (hueco 1 del diseño)`
  - `async detalle(n): OrdenDetalleDto` — `// CONECTAR: GET api/Ordenes/{n}`
  - `async dictamen(n): DictamenDto | null` (null en externas) — `// CONECTAR: GET api/Ordenes/{n}/Dictamen`
  - `async autorizacion(n): AutorizacionDto` — `// CONECTAR: GET api/Ordenes/{n}/Autorizacion`
  - `async historial(): {orden: OrdenListaDto, autorizacion: AutorizacionDto}[]` — `// CONECTAR: hueco 2 del diseño`
  - `async darVistoBueno(n): { conectado: false }` — `// CONECTAR: PUT api/Ordenes/{n}/Autorizacion/VistoBueno`
  - `async rechazar(n, motivo): { conectado: false }` — `// CONECTAR: PUT api/Ordenes/{n}/Autorizacion/Rechazar`
  - `urlFoto(n, id): null` — `// CONECTAR: GET api/Ordenes/{n}/Dictamen/Fotos/{id}` (al conectar, `'/Proxy/Ordenes/' + n + '/Dictamen/Fotos/' + id`)
  - `urlCotizacion(n): null` — `// CONECTAR: GET api/Ordenes/{n}/Autorizacion/Cotizacion`
  - Errores: `Error` con `.status` 404 y mensaje `'No existe la orden {n}.'`; `rechazar` con motivo inválido → `.status` 400 y `'Escribe el motivo del rechazo.'` (vacío) o `'El motivo no puede pasar de 500 caracteres.'`. Las acciones NO cambian los datos (decisión de David).
- `EJEMPLO = { ordenes: { [numControl]: { orden, detalle, dictamen, autorizacion } }, pendientes: number[], historial: number[] }` con los nombres de campo del JSON real (camelCase, fechas ISO sin zona). Nombres de personas y proveedores inventados; áreas y edificios del Tecnológico genéricos.

- [ ] **Step 1: Pruebas que fallan:**
  - Cobertura: `pendientes` tiene 6 y todas con `autorizacion.autorizacion === 'PorVoBo'` y `detalle.estado` en `EnDiagnostico`/`Asignada`; al menos una `Urgente`; una externa con `dictamen === null`, `ejecucion === 'Externo'`, `estado === 'Asignada'` y `decisiones` vacías; una con decisiones que incluyen `Rechazada` y `Reabierta`; una con `dictamen.fotos.length === 6`; una con `descripcionSolicitud.length === 500` y `dictamen.descripcion.length === 500`; algún texto contiene `<b>`.
  - `historial` tiene 12, cada uno con al menos una decisión `paso === 'PorVoBo'`, y cubre: `PorPresupuesto`; `Autorizada` con `partida` de 5 dígitos, `montoAutorizado` y `cotizacion` no nulos, en `EnProceso` y en `Cerrada`; `Rechazada` en `EnDiagnostico`; estado `Cancelada`; `PorValidar`; `PorVoBo` (y ese `numControl` está también en `pendientes`); al menos dos `usuario` distintos en las decisiones `PorVoBo`.
  - Consistencia: `ejecucion === 'Externo'` si y solo si `proveedorExterno` no es nulo, y entonces `tecnico` es nulo; `costoEstimado` de la autorización igual al del dictamen (o nulo en externas).
  - Dos fuentes no comparten datos; lo devuelto son copias (cambiarlo no cambia la fuente ni `EJEMPLO`).
  - `detalle(999)` rechaza `{status:404, message:'No existe la orden 999.'}`.
  - `darVistoBueno(n)` resuelve `{conectado:false}` y `pendientes()` sigue igual; `rechazar(n,'')` rechaza con 400; `rechazar(n,'a'.repeat(501))` rechaza con 400; `rechazar(n,'Motivo')` resuelve `{conectado:false}` y nada cambia.
  - `urlFoto` y `urlCotizacion` devuelven `null`.
- [ ] **Step 2:** `node --test SistemaSolicitudes.Tests/Web/Js/fuenteSubdirector.test.js` → FAIL.
- [ ] **Step 3:** Implementar.
- [ ] **Step 4:** `node --test SistemaSolicitudes.Tests/Web/Js` → PASS.

---

### Task 3: Habilitar el rol y la pantalla "Por dar visto bueno"

**Files:**
- Modify: `C:\Users\chich\source\proyectos\sistemaSolicitudesWeb\SistemaSolicitudesWeb\Constantes\Roles.cs` (`[SubdirAdmin] = ("PorVistoBueno", "Subdirector")` en `Destinos`; actualizar el comentario de la clase)
- Modify: `C:\Users\chich\source\proyectos\sistemaSolicitudesWeb\SistemaSolicitudesWeb\Services\Menu\MenuPorRol.cs` (`OpcionesSubdirector = { new("Por dar visto bueno", "bi-inbox", "Subdirector", "PorVistoBueno") }` y su caso en `Para`, sin buscador)
- Create: `C:\Users\chich\source\proyectos\sistemaSolicitudesWeb\SistemaSolicitudesWeb\Controllers\Subdirector\SubdirectorController.cs` (`[Authorize(Roles = Roles.SubdirAdmin)]`, hereda `ControladorPantalla`, `[HttpGet] PorVistoBueno() => VistaPantalla()`)
- Create: `C:\Users\chich\source\proyectos\sistemaSolicitudesWeb\SistemaSolicitudesWeb\Views\Subdirector\_ViewStart.cshtml` (`Layout = "_LayoutApp"`)
- Create: `C:\Users\chich\source\proyectos\sistemaSolicitudesWeb\SistemaSolicitudesWeb\Views\Subdirector\PorVistoBueno.cshtml`
- Create: `C:\Users\chich\source\proyectos\sistemaSolicitudesWeb\SistemaSolicitudesWeb\wwwroot\js\Subdirector\PorVistoBueno.js`
- Create: `C:\Users\chich\source\proyectos\sistemaSolicitudesWeb\SistemaSolicitudesWeb\wwwroot\css\Subdirector\Subdirector.css`
- Modify: `C:\Users\chich\source\proyectos\sistemaSolicitudesWeb\SistemaSolicitudes.Tests\Web\MenuPorRolTests.cs`, `...\Web\IntegracionWebTests.cs`, `...\Web\Js\sinInnerHTML.test.js`, `...\Web\Js\sinBootstrapAlCargar.test.js`

**Interfaces:**
- Consumes: Task 1 (`VistoBueno.*`), Task 2 (`FuenteSubdirector.crear()`), `Resolucion.unaALaVez` (`JefeArea\resolucion.js`), `AvisoError.mostrarError` (`Solicitante\aviso.js`), `Trabajo.textoEstado` (`Tecnico\trabajo.js`).
- Produces: clases CSS `SD-Franja`, `SD-Urgente`, `SD-Fotos`, `SD-FotoEjemplo`, `SD-Decisiones`, `SD-Rechazo` (Task 4 reusa las cuatro primeras); el parcial `Views\Subdirector\_FranjaEjemplo.cshtml` con la franja (Task 4 lo incluye).

**Ids de la vista** (la prueba de integración los exige): `vistaVistoBueno` (raíz, `data-vista="lista"`), `franjaEjemplo`, `resumenPendientes` (`role=status`), `avisoError`, `avisoResultado` (`role=status`, visible y vacío), `listaPendientes`, `estadoLista`, `btnVolverLista`, `detalleVacio`, `detalleContenido`, `detTitulo` (`tabindex=-1`), `detNumero`, `detUrgente`, `detFolio`, `detSolicitante`, `detArea`, `detLugar`, `detDescripcion`, `detServicio`, `detTrabajo`, `panelDictamen`, `dicTecnico`, `dicFecha`, `dicDescripcion`, `dicCosto`, `dicRefacciones`, `dicDias`, `dicFotos`, `panelExterna`, `extProveedor`, `panelDecisiones`, `listaDecisiones`, `btnVistoBueno`, `ranuraRechazo` (`.Sol-Ranura`), `btnRechazar`, `btnNoRechazar` (`.Sol-Oculto` al inicio), `bloqueRechazo` (`hidden`), `formRechazo`, `motivo` (`maxlength=500`, `required`, `aria-describedby="ayudaRechazo"`), `ayudaRechazo`, `contador`, `errMotivo`, `btnConfirmarRechazo`. Scripts en este orden: `Solicitante/aviso`, `Tecnico/trabajo`, `JefeArea/resolucion`, `Subdirector/vistoBueno`, `Subdirector/fuenteSubdirector`, `Subdirector/PorVistoBueno`. CSS: `Solicitante.css`, `JefeArea.css`, `Subdirector.css`.

- [ ] **Step 1: Documentación al día.** modern-web-guidance (`npx -y modern-web-guidance@latest search "<consulta>" --skill-version 2026_11_10-47b4c80e` y `retrieve`): "master detail list accessible", "textarea character counter", "confirm destructive action", "image gallery thumbnails lazy". Context7: Bootstrap 5.3 (`btn`, `visually-hidden`, `alert`) y ASP.NET Core MVC (`[Authorize(Roles)]`, `PartialAsync`). Anotar en el ledger qué guías cambiaron el código.
- [ ] **Step 2: Pruebas xUnit que fallan:**
  - `MenuPorRolTests.ElSubdirectorVeSusPantallasYCambiarContrasenaSinBuscador`: textos `{"Por dar visto bueno", "Cambiar contraseña"}`, primera opción `("Subdirector","PorVistoBueno")`, `Buscador == false`. (Task 4 agrega "Historial".)
  - `MenuPorRolTests.ElSubdirectorTienePantallaYSuControladorExigeSoloEseRol`: copia de la del jefe de oficina con `Roles.SubdirAdmin`, `("PorVistoBueno","Subdirector")` y `SubdirectorController`.
  - `IntegracionWebTests.UnSubdirectorAbrePorVistoBuenoConSusControles`: 200; todos los ids de arriba; `WebUtility.HtmlDecode(html)` contiene la franja exacta; `avisoResultado` con `role="status"` y sin `d-none`; `btnNoRechazar` lleva `Sol-Oculto`; `bloqueRechazo` lleva `hidden`; orden de los `<script>` como arriba (regex como `UnJefeDeOficinaAbreAsignarTecnicoConSusControles`).
  - `IntegracionWebTests.LosDemasRolesNoEntranAPorVistoBueno` (`[Theory]` con los otros 7 roles) → redirección a `/Login/Index`.
  - `IntegracionWebTests`: al iniciar sesión, el subdirector aterriza en `/Subdirector/PorVistoBueno` (seguir el patrón de la prueba existente de destinos por rol, si la hay; si no, comprobar `Roles.Destinos` basta con la prueba de `MenuPorRolTests`).
- [ ] **Step 3:** Agregar `'Subdirector'` a `CARPETAS` en `sinInnerHTML.test.js` y `sinBootstrapAlCargar.test.js`, y `VistoBueno: global, FuenteSubdirector: global` al `entorno` del segundo (releer antes: la otra sesión también los edita).
- [ ] **Step 4:** Parar los servidores de David si están corriendo (avisarle), `dotnet build` y `dotnet test --filter "FullyQualifiedName~MenuPorRolTests|FullyQualifiedName~IntegracionWebTests"` → FAIL por lo nuevo.
- [ ] **Step 5: Implementar** `Roles.cs`, `MenuPorRol.cs`, el controlador, `_ViewStart`, `_FranjaEjemplo.cshtml` (`<p class="SD-Franja" id="franjaEjemplo" role="note"><i class="bi bi-info-circle" aria-hidden="true"></i> Datos de ejemplo: …</p>` con su comentario `CONECTAR: quitar al conectar`), la vista, el CSS y `PorVistoBueno.js`:
  - Encabezado: `<h2>` "Por dar visto bueno" y "Lo que el técnico encontró y cuánto costaría. Con tu visto bueno el gasto pasa a Finanzas."; `resumenPendientes` = `VistoBueno.textoPendientes(total)`.
  - Estructura de `PorAprobar.js` (raíz propia, `$` por id, `window.__sdCancelar` para la visita anterior, lista con `aria-current`, `data-vista` lista/detalle, `esAncho()`, foco al título al abrir, volver a la lista).
  - `const fuente = FuenteSubdirector.crear();` una vez por visita. Lista: `VistoBueno.ordenarPendientes(await fuente.pendientes())`; cada botón con número, etiqueta "Urgente" (`.SD-Urgente`, texto visible), `tipoServicio`, "Interna · *técnico*" o "Externa · *proveedor*" y `textoFecha(fechaRealizacion)`.
  - `seleccionar(n)`: llama `limpiarRechazo()`; pide `detalle`, `dictamen` y `autorizacion` en paralelo con guarda de vigencia (la última selección gana); pinta datos con `textContent` (`'—'` si vacío); `panelDictamen` solo si hay dictamen, `panelExterna` solo si `esExterna`; fotos: si `fuente.urlFoto()` es `null`, un `<li class="SD-FotoEjemplo">` con `bi-image` y "Foto N", si no la miniatura enlazada como `Tecnico\MisOrdenes.js` (`pintarDictamen`); `panelDecisiones` solo con decisiones, cada `<li>` = `textoPaso · textoResolucion · usuario · textoFecha` y el motivo en un segundo renglón.
  - Rechazo: `btnRechazar` → quita `hidden` a `bloqueRechazo`, cambia `.Sol-Oculto` entre los dos botones de la ranura, bloquea `btnVistoBueno` (`aria-disabled`), enfoca `motivo`. `btnNoRechazar` → `limpiarRechazo()` (cierra, `formRechazo.reset()`, contador a "0 de 500 caracteres", desbloquea) y enfoca `btnRechazar`. Contador `"{n} de 500 caracteres"` en `input`. Error con `:user-invalid` + `errMotivo` como `PorAprobar.js` (`sincronizar`). Enter en el `textarea` no envía (es `textarea`: solo verificar que no haya `keydown` que envíe).
  - Acciones: `const lanzar = Resolucion.unaALaVez(async accion => …)`; `btnVistoBueno` (si no `aria-disabled`) → `fuente.darVistoBueno(n)`; `formRechazo` `submit` con `preventDefault` → si `!formRechazo.checkValidity()` muestra error y enfoca `motivo`; si no, `fuente.rechazar(n, motivo.value)`. Al resolver: `avisoResultado.textContent = VistoBueno.textoResultado(accion, n, r.conectado)`, `limpiarRechazo()`, foco a `avisoResultado` (`tabindex=-1`). Si `r.conectado` (al conectar): quitar la orden, vaciar el detalle ("Elige una orden de la lista.") sin seleccionar otra y recargar la lista sin `await`. Errores con `.status` 404/409: mensaje en `avisoError` y recargar lista y detalle (comentario `CONECTAR:` con las reglas de `pantallas-web-por-rol`).
  - CSS en `Subdirector.css` (anidado, sin respaldo): franja con borde izquierdo y fondo amarillo claro y texto oscuro; `.SD-Urgente` píldora con texto; `.SD-Fotos` cuadrícula `repeat(auto-fill, minmax(5.5rem, 1fr))`; `.SD-FotoEjemplo` cuadro 4/3 con borde punteado; `.SD-Rechazo` separado arriba del bloque de botones; `overflow-wrap: anywhere` en descripciones y proveedor.
- [ ] **Step 6:** `dotnet build` y las pruebas del Step 4 → PASS; `node --test SistemaSolicitudes.Tests/Web/Js` → PASS.

---

### Task 4: Pantalla "Historial"

**Files:**
- Modify: `C:\Users\chich\source\proyectos\sistemaSolicitudesWeb\SistemaSolicitudesWeb\Services\Menu\MenuPorRol.cs` (agregar `new("Historial", "bi-clock-history", "Subdirector", "Historial")` después de "Por dar visto bueno")
- Modify: `C:\Users\chich\source\proyectos\sistemaSolicitudesWeb\SistemaSolicitudesWeb\Controllers\Subdirector\SubdirectorController.cs` (`[HttpGet] Historial() => VistaPantalla()`)
- Create: `C:\Users\chich\source\proyectos\sistemaSolicitudesWeb\SistemaSolicitudesWeb\Views\Subdirector\Historial.cshtml`
- Create: `C:\Users\chich\source\proyectos\sistemaSolicitudesWeb\SistemaSolicitudesWeb\wwwroot\js\Subdirector\Historial.js`
- Modify: `Subdirector.css` (solo si hace falta algo de la tabla), `MenuPorRolTests.cs`, `IntegracionWebTests.cs`

**Interfaces:**
- Consumes: Task 1 (`filasHistorial`, `filtrarHistorial`, `ordenarHistorial`, `textoDecision`, `textoPaso`, `textoResolucion`, `textoMoneda`, `textoFecha`, `esExterna`), Task 2 (`historial`, `detalle`, `dictamen`, `autorizacion`, `urlCotizacion`, `urlFoto`), `Paginacion` (`Solicitante\paginacion.js`), `Trabajo.textoEstado`, `_FranjaEjemplo.cshtml` y clases `SD-*` de Task 3.

**Ids:** `vistaHistorialSD`, `franjaEjemplo`, `avisoResultado` (`role=status`), filtros `.Sol-Filtro` con `data-filtro=""` (`aria-pressed="true"`), `"Aprobada"` ("Con visto bueno"), `"Rechazada"`; `ordenHistorial` (`recientes`/`antiguas`), `avisoError`, tabla `.Sol-Tabla` (`role=region`, `tabindex=0`) con columnas Orden, Servicio, Decisión, Fecha, Quién, Dónde va y `tbodyHistorial`; `estadoLista`, `paginacion`, `paginacionTexto`, `btnAnterior`, `btnSiguiente`; modal `modalDetalle` con `modalDetalleTitulo`, `detNumero`, `detCargando`, `detError`, `detDatos` (solicitud), `detDictamen` / `detExterna`, `detDecisiones`, `detGasto` (partida y monto), `btnCotizacion`. Scripts: `Solicitante/aviso`, `Solicitante/paginacion`, `Tecnico/trabajo`, `Subdirector/vistoBueno`, `Subdirector/fuenteSubdirector`, `Subdirector/Historial`.

- [ ] **Step 1: Pruebas que fallan:** actualizar `ElSubdirectorVeSusPantallas…` a `{"Por dar visto bueno", "Historial", "Cambiar contraseña"}` con la segunda opción `("Subdirector","Historial")`; `UnSubdirectorAbreElHistorialConSuTabla` (ids, franja, filtro "Todas" con `aria-pressed="true"`, orden de scripts); `LosDemasRolesNoEntranAlHistorialDelSubdirector` (`[Theory]`, 7 roles).
- [ ] **Step 2:** `dotnet test --filter …` → FAIL.
- [ ] **Step 3: Implementar.** Encabezado: "Historial" y "Las órdenes que pasaron por el visto bueno y en qué van. Las que esperan tu decisión están en Por dar visto bueno." Estructura de `JefeArea\Historial.js` (filtros con `aria-pressed`, orden, paginación de 10, filas que en angosto se apilan con `@container` como `Sol-Tabla`). Filas = `ordenarHistorial(filtrarHistorial(filasHistorial(await fuente.historial(), Trabajo.textoEstado), filtro), orden)`; el número de orden es un botón que abre el modal (`bootstrap.Modal.getOrCreateInstance` dentro de la función) y al cerrarlo el foco vuelve a ese botón. Modal: datos de la solicitud, dictamen o texto de externa, todas las decisiones, y `detGasto` + `btnCotizacion` solo si `autorizacion === 'Autorizada'`; `btnCotizacion`: si `urlCotizacion(n)` es `null`, aviso en `avisoResultado` "Pendiente de conectar: aquí se abriría la cotización de la orden N." (al conectar: enlace `target=_blank` con `aria-label` "… (se abre en otra pestaña)"). Lista vacía de un filtro: "No hay órdenes con ese filtro."
- [ ] **Step 4:** `dotnet build`, pruebas de menú e integración y `node --test` → PASS.

---

### Task 5: Usuario de prueba

**Files:**
- Create: `C:\Users\chich\source\proyectos\sistemaSolicitudesWeb\Scripts\DatosPruebaSubdirector.sql`
- Modify: `C:\Users\chich\source\proyectos\sistemaSolicitudesWeb\docs\usuarios-de-prueba.md` (sin rastrear; agregar la fila)

- [ ] **Step 1:** Escribir el script con el estilo de `DatosPruebaJefeOficina.sql`: guarda si falta el rol `SUBDIR_ADMIN` (`THROW 50001`), `IF NOT EXISTS` por correo, inserta `N'Rosa', N'Medina', 'subdirector@sistemas.edu.mx', 'Subdir123*', activo 1, GETDATE(), rol, AreaId NULL, DebeCambiarContrasena 0`, y el `SELECT` final. Guardar con BOM UTF-8.
- [ ] **Step 2:** Correrlo (autorizado por David el 2026-12-10): `sqlcmd -S localhost -d SistemaSolicitudes -E -C -i "C:\Users\chich\source\proyectos\sistemaSolicitudesWeb\Scripts\DatosPruebaSubdirector.sql"` → una fila con `SUBDIR_ADMIN`. Correrlo otra vez → la misma fila, sin duplicar.
- [ ] **Step 3:** Reiniciar la API (convierte la contraseña a hash al arrancar) y probar el login por la API: `POST api/Authenthi/Login` → 200 con rol `SUBDIR_ADMIN`.

---

### Task 6: Verificación en el navegador

**Files:** ninguno (un arreglo va con su prueba en la Task que corresponda).

- [ ] **Step 1:** Levantar API (`https://localhost:7286`) y Web (`https://localhost:7086`) como en `pantallas-web-por-rol` y entrar con `subdirector@sistemas.edu.mx`. Comprobar que aterriza en "Por dar visto bueno" y que el menú tiene las 3 opciones.
- [ ] **Step 2:** A 360, 768 y 1280 px (iframe fijo): lista y detalle alternados y lado a lado; la externa, la reabierta, la de 6 fotos y la de textos largos sin desborde; el `<b>` como texto; la franja visible; el historial apilado a 360 px, paginación y modal.
- [ ] **Step 3: Doble clic** sobre "Dar visto bueno", "Rechazar", "No rechazar" y "Sí, rechazar la orden" (con motivo y sin motivo): un solo aviso y nada bajo el puntero que confirme otra cosa. Cambiar de orden con el rechazo abierto y texto escrito: se limpia.
- [ ] **Step 4:** Solo teclado: Tab por la lista, Enter abre, foco al título, rechazo con foco al cuadro de texto, "No rechazar" devuelve el foco, el aviso recibe el foco tras la acción; el modal del historial devuelve el foco al número.
- [ ] **Step 5:** Navegar por el menú entre las dos pantallas varias veces y volver: sin oyentes duplicados (un clic = un aviso).
- [ ] **Step 6:** Parar mis servidores y avisarle a David que arranque los suyos.

---

### Task 7: Revisión final y cierre

**Files:** ninguno hasta que haya hallazgos.

- [ ] **Step 1:** `node --test SistemaSolicitudes.Tests/Web/Js` y `dotnet test` completo → PASS (anotar el conteo).
- [ ] **Step 2:** Revisor final con `fable`, solo lectura (Read, Grep, Glob y `git diff/status/log`), sobre los archivos de este plan; prohibido editar, compilar o usar MCP.
- [ ] **Step 3:** Arreglar lo importante con su prueba; re-revisar. Preguntar a David por los menores.
- [ ] **Step 4:** Actualizar la memoria (`pantallas-web-por-rol`, `rutas-del-proyecto`, estado de la sesión) y decirle a David qué guías de modern-web-guidance se usaron.
