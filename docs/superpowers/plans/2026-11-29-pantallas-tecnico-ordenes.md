# Pantallas del técnico, tramo 1 "Mis órdenes": plan de implementación

> **Para quien ejecute:** SUB-SKILL REQUERIDA: usar superpowers:executing-plans (inline) para implementar este plan tarea por tarea. Los pasos usan casillas (`- [ ]`).

**Goal:** el rol `TECNICO` entra a la Web y lleva una orden de principio a fin: empezar el diagnóstico, emitir el dictamen con fotos, pausar, reanudar y terminar con el material usado.

**Architecture:** controlador mínimo `TecnicoController` (solo devuelve vistas) y una vista de lista y detalle con el panel de la acción que toca según el estado, sobre el proxy `/Proxy/...`. La lógica pura va en `trabajo.js` (probada con `node:test`); `MisOrdenes.js` orquesta y dos paneles (`PanelDictamen.js`, `PanelEjecucion.js`) se montan con un contexto. Lo que toca el DOM se verifica a mano en el navegador.

**Tech Stack:** ASP.NET Core MVC (net10.0), Bootstrap 5.3.3, JavaScript sin dependencias, xUnit y `node:test` (corre dentro de `dotnet test`).

**Spec:** `docs\superpowers\specs\2026-11-29-pantallas-tecnico-ordenes-design.md` (aprobada por David el 2026-11-29). Receta y lecciones: memoria `pantallas-web-por-rol`.

## Global Constraints

Rutas relativas a `C:\Users\chich\source\proyectos\SistemaSolicitudesWeb\`; la Web es `SistemaSolicitudesWeb\`, las pruebas `SistemaSolicitudes.Tests\`.

- Todo texto de la API se escribe con `textContent`; nunca `innerHTML`, `outerHTML`, `insertAdjacentHTML` ni `document.write`. Las fotos se muestran con un `<img>` cuyo `src` se arma con números (`Number(...)`), nunca con texto de la API.
- Ningún script de vista usa `bootstrap` mientras se carga.
- Ningún botón que pueda tener el foco usa `disabled`: `aria-disabled="true"` + clase `disabled`, y el listener ignora el clic.
- Dentro del guard `unaALaVez` solo va esperada la petición de la acción; las recargas (lista, detalle, materiales) van sin `await`.
- Tras un 404/409 se vuelve a pedir la lista y el detalle abierto; un 404 del detalle recarga la lista una sola vez (bandera) para no ciclar.
- Navegador mínimo: Chrome o Edge 120. Sin scroll horizontal a 360, 768 y 1280 px; objetivos táctiles de 40 px (44 con `pointer: coarse`, variable `--sol-objetivo`).
- Límites de la API que el navegador repite: descripción del dictamen ≤ 1000, refacciones ≤ 500, días 1 a 365, costo > 0 con máx. 2 decimales (punto decimal), 1 a 6 fotos JPG o PNG de ≤ 5 MB; motivo de la pausa ≤ 500; trabajo realizado ≤ 1000; hasta 30 líneas de material con cantidad entera > 0 y sin repetir material.
- Estados de la API como nombre del enum: `Asignada`, `EnDiagnostico`, `EnProceso`, `EnPausa`, `FinalizadaTecnico`; autorización: `NoRequiere`, `PorValidar`, `PorVoBo`, `PorPresupuesto`, `Autorizada`, `Rechazada`. JSON en camelCase: `OrdenListaDto` (`numControl`, `tipoServicio`, `tipoGestion`, `prioridad`, `fechaRealizacion`, `estado`), `OrdenDetalleDto` (`numControl`, `estado`, `tipoGestion`, `programa`, `prioridad`, `tipoServicio`, `trabajoARealizar`, `trabajoRealizado`, `edificio`, `lugarFalla`, `solicitante`, `area`, `descripcionSolicitud`, `diasEstimados`), `DictamenDto` (`descripcion`, `requiereCompra`, `costoEstimado`, `refacciones`, `diasEstimados`, `fotos[{id,tipoContenido,tamano}]`), `AutorizacionDto` (`autorizacion`, `decisiones[{paso,resolucion,usuario,fecha,motivo}]`), `MaterialDto` (`id`, `codigo`, `nombre`, `unidadMedida`, `cantidadDisponible`).
- Mensajes de commit en español, sin línea `Co-Authored-By`. Nunca incluir `.vscode\` ni `Scripts\crear-perfil-vscode.ps1`. No hacer push.
- Pruebas: `dotnet test SistemaSolicitudes.Tests --filter "FullyQualifiedName~<Clase>"`; JavaScript: `node --test SistemaSolicitudes.Tests/Web/Js`; al cerrar cada tarea la suite completa. Parar la API y la Web antes de compilar.

## Review Focus

1. Doble clic o Enter repetido en cualquier acción (empezar, enviar dictamen, pausar, reanudar, terminar): se espera una sola petición. (Task 3 `ctx.enviar`; verificado en el navegador en la Task 6.)
2. Dictamen sin fotos, con un archivo que no es JPG ni PNG, con más de 6 o de más de 5 MB: no sale ninguna petición y el mensaje dice cuál foto falla. (Task 2: `validarFotos`.)
3. Dictamen con compra y costo vacío, cero, negativo, con coma o con 3 decimales: no sale petición. (Task 2: `validarDictamen`.)
4. Terminar con material repetido, cantidad cero o decimal, o mayor a lo disponible: no sale petición. (Task 2: `validarFinalizar`.)
5. Otra persona cambió la orden (409/404) mientras el técnico la tenía abierta: mensaje de la API y lista y detalle al día. (Task 3.)
6. Error de red al subir el dictamen: el formulario conserva lo escrito y las fotos elegidas. (Task 4.)
7. Texto con HTML en trabajo, nombres, motivos o materiales se ve literal. (Task 2: `sinInnerHTML` cubre `js\Tecnico`.)

---

### Task 1: Habilitar el rol (destino, menú, controlador, vista esqueleto)

**Files:**
- Modify: `SistemaSolicitudesWeb\Constantes\Roles.cs` (`Destinos`, y el comentario sobre qué roles siguen fuera)
- Modify: `SistemaSolicitudesWeb\Services\Menu\MenuPorRol.cs`
- Create: `SistemaSolicitudesWeb\Controllers\Tecnico\TecnicoController.cs`
- Create: `SistemaSolicitudesWeb\Views\Tecnico\_ViewStart.cshtml` (igual que `Views\JefeOficina\_ViewStart.cshtml`) y `MisOrdenes.cshtml` (esqueleto con `<h2>` y `ViewData["Title"]`)
- Test: `SistemaSolicitudes.Tests\Web\MenuPorRolTests.cs`, `SistemaSolicitudes.Tests\Web\IntegracionWebTests.cs`

**Interfaces:**
- Produces: `Roles.Destinos[Roles.Tecnico] == ("MisOrdenes", "Tecnico")`; `TecnicoController.MisOrdenes()` (GET, `IActionResult`, `VistaPantalla()`); menú: `("Tecnico","MisOrdenes")` "Mis órdenes" (ícono `bi-wrench-adjustable`) más `CambiarContrasena`.

- [ ] **Step 1: escribir las pruebas que fallan.** `MenuPorRolTests`: `ElTecnicoVeMisOrdenesYCambiarContrasenaSinBuscador` y `ElTecnicoTienePantallaYSuControladorExigeSoloEseRol` (misma forma que las del jefe de oficina, incluida la comprobación de que ninguna acción propia lleva `[Authorize]`). `IntegracionWebTests` (con `WebDePrueba(rolConSesion: Roles.Tecnico)`): `UnTecnicoAbreMisOrdenes` (`/Tecnico/MisOrdenes` → 200); `[Theory] UnTecnicoNoEntraALasPantallasDeOtrosRoles` (`/Admin/Solicitudes`, `/Solicitante/MisSolicitudes`, `/JefeArea/PorAprobar`, `/JefeOficina/AsignarTecnico` → 302 a `/Login/Index`); y `[Theory] LosDemasRolesNoEntranAMisOrdenes` con `MemberData` sobre todos los roles menos `TECNICO` (`SUPER_ADMIN`, `JEFE_EJECUTOR`, `SOLICITANTE`, `JEFE_AREA_SOLICITANTE`, `JEFE_OFICINA`, `SUBDIR_ADMIN`, `FINANZAS`) → 302 a `/Login/Index`.
- [ ] **Step 2: correr y ver que fallan** (no existe `TecnicoController`). Expected: error de compilación o FALLA.
- [ ] **Step 3: implementar** `TecnicoController : ControladorPantalla` con `[Authorize(Roles = Roles.Tecnico)]`, `Destinos` (y actualizar el comentario de `Roles.cs`: `JEFE_EJECUTOR` es el único que sigue fuera), `MenuPorRol.Para` (`Buscador: false`) y la vista esqueleto.
- [ ] **Step 4: correr** `FullyQualifiedName~MenuPorRolTests|FullyQualifiedName~IntegracionWebTests` → pasan (incluida `NingunaOpcionApuntaAUnaAccionInexistente`).
- [ ] **Step 5: commit.** `git add SistemaSolicitudesWeb SistemaSolicitudes.Tests` y `git commit -m "Técnico: rol habilitado con su menú, controlador y pantalla vacía"`.

### Task 2: Lógica pura (`trabajo.js`) y vigilancias

**Files:**
- Create: `SistemaSolicitudesWeb\wwwroot\js\Tecnico\trabajo.js` (patrón de `js\JefeOficina\asignacion.js`: IIFE, `window.Trabajo` y `module.exports`)
- Test: `SistemaSolicitudes.Tests\Web\Js\trabajo.test.js`
- Modify: `SistemaSolicitudes.Tests\Web\Js\sinInnerHTML.test.js` y `sinBootstrapAlCargar.test.js` (agregar la carpeta `Tecnico`; en el segundo, `Trabajo: global` y `PanelDictamen: global`, `PanelEjecucion: global` al entorno comodín)

**Interfaces (producen; las usan las Tasks 3 a 5):**
- `textoEstado(estado: string): string`: `Asignada` → `"Por empezar"`, `EnDiagnostico` → `"En diagnóstico"`, `EnProceso` → `"En proceso"`, `EnPausa` → `"En pausa"`, `FinalizadaTecnico` → `"Esperando el cierre"`, otro valor (incluido `undefined`) → `"En seguimiento"`.
- `accionDe(estado: string, tieneDictamen: boolean): 'empezar' | 'dictamen' | 'esperarAutorizacion' | 'ejecutar' | 'reanudar' | 'esperarCierre' | 'ninguna'`: `Asignada` → `empezar`; `EnDiagnostico` → `esperarAutorizacion` si hay dictamen y `dictamen` si no; `EnProceso` → `ejecutar`; `EnPausa` → `reanudar`; `FinalizadaTecnico` → `esperarCierre`; el resto → `ninguna`.
- `textoAutorizacion(autorizacion: string): string`: `PorValidar` → `"Esperando la validación del jefe ejecutor"`, `PorVoBo` → `"Esperando el visto bueno del subdirector"`, `PorPresupuesto` → `"Esperando que Finanzas valide la partida"`, `Autorizada` → `"Gasto autorizado"`, `Rechazada` → `"El gasto fue rechazado: el jefe ejecutor decide cómo sigue"`, `NoRequiere` → `"No requiere gasto"`, otro → `"En revisión"`.
- `textoOrdenes(cantidad: number): string`: `0` → `"No tienes órdenes abiertas."`, `1` → `"1 orden abierta"`, `n` → `"n órdenes abiertas"`.
- `validarFotos(fotos: { name: string, type: string, size: number }[]): string | null`: `null` si todo está bien; si no, el primer mensaje: sin fotos `"Agrega al menos una foto del estado en que encontraste el equipo."`; más de 6 `"Un dictamen lleva como máximo 6 fotos."`; luego por foto, en orden: `size` 0 → `La foto "X" está vacía.`, tipo distinto de `image/jpeg` e `image/png` → `La foto "X" no es JPG ni PNG.`, `size` > 5 MB (5 × 1024 × 1024) → `La foto "X" pesa más de 5 MB.`
- `validarDictamen(d: { descripcion: string, requiereCompra: boolean, costo: string, refacciones: string, dias: string }): string | null`: el primer mensaje que aplique, en este orden: descripción vacía o de solo espacios `"Describe el diagnóstico."`; descripción recortada de más de 1000 `"La descripción no puede pasar de 1000 caracteres."`; `dias` que no sea un entero de 1 a 365 `"El tiempo estimado debe estar entre 1 y 365 días."`; con `requiereCompra`, costo recortado que no cumpla `/^\d+(\.\d{1,2})?$/` o sea 0 `"Escribe el costo estimado mayor a cero, con punto decimal y máximo 2 decimales (por ejemplo 1500.50)."`; refacciones recortadas de más de 500 `"Las refacciones no pueden pasar de 500 caracteres."`. Sin compra el costo no se revisa.
- `formularioDictamen(d, fotos: File[]): FormData`: campos `descripcion` (recortada), `requiereCompra` (`"true"`/`"false"`), `diasEstimados`, `refacciones` (recortada, solo si no está vacía), `costoEstimado` (recortado, solo si `requiereCompra`) y un campo `fotos` por cada archivo.
- `cuerpoPausa(motivo: string): { motivo: string } | null`: recortado; `null` si queda vacío o pasa de 500.
- `validarFinalizar(trabajo: string, lineas: { materialId: number, nombre: string, cantidad: number, disponible: number }[]): string | null`: el primer mensaje que aplique: trabajo recortado vacío `"Describe el trabajo realizado."`; de más de 1000 `"El trabajo realizado no puede pasar de 1000 caracteres."`; más de 30 líneas `"Una orden no puede declarar más de 30 materiales."`; alguna `cantidad` que no sea entero mayor a cero `"Cada material debe llevar una cantidad entera mayor a cero."`; un `materialId` repetido `"No repitas el mismo material: suma sus cantidades en una sola línea."`; una `cantidad` mayor a `disponible` `No hay suficiente NOMBRE: hay N.`
- `cuerpoFinalizar(trabajo: string, lineas): { trabajoRealizado: string, materiales: { materialId: number, cantidad: number }[] }`: el texto recortado y solo `materialId` y `cantidad` de cada línea.

- [ ] **Step 1: escribir las pruebas que fallan** (`node:test`, con los textos y valores de arriba): al menos una prueba por función y por cada rama de mensaje; casos límite: `validarFotos([])` y 7 fotos, una foto `image/gif`, una de `size` 0, una de 5 MB exactos (válida) y de 5 MB + 1 (inválida), 6 fotos válidas; `validarDictamen` con descripción de solo espacios, de 1000 y de 1001 caracteres, `dias` `''`, `'0'`, `'366'`, `'1.5'`, `'abc'`, `'1'`, `'365'`, costo `''`, `'0'`, `'-5'`, `'1500,50'`, `'1.234'`, `'1500.50'`, `'100'` con compra, y los mismos costos inválidos sin compra (válido); `formularioDictamen` con compra y sin compra (`costoEstimado` ausente), con 2 fotos (dos entradas `fotos`) y `refacciones` vacía (ausente); `cuerpoPausa('   ')`, de 500 y de 501; `validarFinalizar` con 0 líneas (válido), repetida, cantidad `0`, `1.5`, `-1`, mayor al disponible, y 31 líneas; `cuerpoFinalizar` no filtra de más. Extender las dos vigilancias a la carpeta nueva (fallan por no existir `js\Tecnico` hasta el paso 3).
- [ ] **Step 2: correr y ver que fallan.** `node --test SistemaSolicitudes.Tests/Web/Js` → FALLA (no existe `trabajo.js`).
- [ ] **Step 3: implementar** `trabajo.js` con esas firmas.
- [ ] **Step 4: correr** `node --test SistemaSolicitudes.Tests/Web/Js` → todo pasa.
- [ ] **Step 5: commit.** `"Técnico: lógica del trabajo de una orden probada y vigilancias extendidas"`.

### Task 3: "Mis órdenes": lista, detalle, empezar diagnóstico y estados de espera

**Files:**
- Modify: `SistemaSolicitudesWeb\Views\Tecnico\MisOrdenes.cshtml`
- Create: `SistemaSolicitudesWeb\wwwroot\js\Tecnico\MisOrdenes.js`, `SistemaSolicitudesWeb\wwwroot\css\Tecnico\Tecnico.css`
- Test: `SistemaSolicitudes.Tests\Web\IntegracionWebTests.cs`

**Interfaces:**
- Consume: `Trabajo.*` (Task 2); `Resolucion.unaALaVez`, `.siguienteFolio`, `.debeRecargar` de `js\JefeArea\resolucion.js`; `AvisoError`; `apiClient`.
- Produce: la vista con estos ids: `vistaMisOrdenes` (raíz, `data-vista="lista"|"detalle"`), `resumenOrdenes` (`role="status"`), `listaOrdenes`, `estadoLista` (`tabindex="-1"`), `avisoError`, `avisoResultado` (`role="status"`, presente y vacío), `detalleVacio` (`tabindex="-1"`), `detalleContenido`, `btnVolverLista`, `detTitulo` (`tabindex="-1"`), `detFolio`, `detEstado`, `detCargando`, `detError`, `detTrabajo`, `detServicio`, `detGestion`, `detPrioridad`, `detLugar`, `detSolicitante`, `detDescripcion`; paneles (todos con `d-none` salvo el que toca): `panelEmpezar` con `btnEmpezar`; `panelEspera` con `textoEspera`; `panelDictamenLeido` con `leDescripcion`, `leResolucion`, `leCosto`, `leRefacciones`, `leDias`, `leFotos`; `panelAutorizacion` con `textoAutorizacion` y `listaDecisiones`; `panelDictamen` (vacío: lo llena la Task 4); `panelEjecucion` (vacío: lo llena la Task 5); `panelInforme` con `leTrabajoRealizado`.
- Produce para los paneles: `MisOrdenes.js` llama `PanelDictamen.montar(ctx)` y `PanelEjecucion.montar(ctx)` si existen, con `ctx = { raiz, $, orden(), enviar(accion, textoExito), error(mensaje, status) }`, donde `orden()` devuelve `{ id, estado }` de la orden abierta o `null`; `enviar` ejecuta `accion()` (una función que devuelve la promesa de la petición) dentro del guard `unaALaVez` compartido, con `enviando = true` y los botones de acción en `aria-disabled`; al terminar bien anuncia `textoExito` en `avisoResultado` y recarga lista y detalle sin esperar; al fallar muestra `e.message` en `avisoError` y, si `Resolucion.debeRecargar(e.status)`, recarga lista y detalle (sin esperar) y deja el mensaje al final; devuelve una promesa que resuelve `true` si la acción tuvo éxito y `false` si falló (los paneles la usan para limpiar su formulario solo en éxito).

- [ ] **Step 1: escribir la prueba de integración que falla.** `UnTecnicoAbreMisOrdenesConSusControles`: el HTML contiene todos los ids de arriba; `role="status"` en `avisoResultado` sin `d-none`; y los `<script src>` de `js/Solicitante/aviso.js`, `js/Solicitante/avance.js`, `js/Solicitante/formulario.js`, `js/JefeArea/resolucion.js`, `js/Tecnico/trabajo.js`, `js/Tecnico/PanelDictamen.js` y `js/Tecnico/PanelEjecucion.js` aparecen antes que el de `js/Tecnico/MisOrdenes.js`.
- [ ] **Step 2: correr y ver que falla** (la vista es un esqueleto).
- [ ] **Step 3: implementar la vista, el CSS y `MisOrdenes.js`** (los scripts de los paneles ya existen como archivos con su `montar` vacío, creados en esta tarea para que la vista los cargue; las Tasks 4 y 5 los llenan) con esta conducta:
  - Lista: `GET /Proxy/Ordenes` con `{ pagina: 1, tamanoPagina: 50, estado: 'Asignada,EnDiagnostico,EnProceso,EnPausa,FinalizadaTecnico', orden: 'antiguas' }` con la validación de forma (`Array.isArray(datos)`, `Number.isInteger(total)`); cada fila: "Orden #N", servicio y tipo de mantenimiento, el estado con `Trabajo.textoEstado` y "Urgente" si lo es; `resumenOrdenes` con `Trabajo.textoOrdenes`.
  - Detalle: `GET /Proxy/Ordenes/{n}` con un `AbortController` por selección y la guarda `vigente()`; campos con `textContent`; falla: `AvisoError` con "Reintentar"; 404/409 del detalle recarga la lista una sola vez (bandera). Después pide, sin bloquear el detalle, `GET /Proxy/Ordenes/{n}/Dictamen` (404 = no hay) y, si hay dictamen, `GET /Proxy/Ordenes/{n}/Autorizacion`; con eso decide el panel con `Trabajo.accionDe(estado, tieneDictamen)`: `empezar` → `panelEmpezar`; `dictamen` → `panelDictamen`; `esperarAutorizacion` → `panelDictamenLeido` + `panelAutorizacion` (`Trabajo.textoAutorizacion` y las decisiones con usuario, resolución y motivo, todo con `textContent`) + `panelEspera`; `ejecutar` y `reanudar` → `panelDictamenLeido` + `panelEjecucion`; `esperarCierre` → `panelDictamenLeido` + `panelInforme` + `panelEspera` ("Terminaste este trabajo. El jefe ejecutor lo cierra."). El dictamen leído muestra sus fotos como `<img>` con `src="/Proxy/Ordenes/{n}/Dictamen/Fotos/{id}"` armado con números, `alt="Foto N del dictamen"` y `loading="lazy"`.
  - "Empezar diagnóstico": `ctx.enviar(() => apiClient.put('/Proxy/Ordenes/{n}/Diagnostico'), 'Diagnóstico iniciado en la orden N.')`.
  - Disposición, foco y respuestas viejas como `PorAprobar.js` y `AsignarTecnico.js` (lista y detalle lado a lado en ancho; alternan en teléfono con `btnVolverLista`; foco al título del detalle al abrir en teléfono y tras cada acción; `window.__misOrdenesCancelar` para `Navegacion.js`).
- [ ] **Step 4: correr** `FullyQualifiedName~IntegracionWebTests` y `node --test SistemaSolicitudes.Tests/Web/Js` → pasan (`sinBootstrapAlCargar` y `sinInnerHTML` cubren los scripts nuevos).
- [ ] **Step 5: commit.** `"Técnico: pantalla Mis órdenes con lista, detalle, empezar diagnóstico y estados de espera"`.

### Task 4: Panel del dictamen con fotos

**Files:**
- Modify: `SistemaSolicitudesWeb\Views\Tecnico\MisOrdenes.cshtml` (el `panelDictamen`), `SistemaSolicitudesWeb\wwwroot\css\Tecnico\Tecnico.css`
- Modify: `SistemaSolicitudesWeb\wwwroot\js\Tecnico\PanelDictamen.js`
- Test: `SistemaSolicitudes.Tests\Web\IntegracionWebTests.cs`

**Interfaces:**
- Consume: `Trabajo.validarDictamen`, `.validarFotos`, `.formularioDictamen`; `ctx` de la Task 3; `apiClient.postForm(url, FormData)`.
- Produce: dentro de `panelDictamen`, `formDictamen` con `dicDescripcion` (`<textarea required maxlength="1000" data-error="errDicDescripcion">`), contador, radios `dicCamino` (`value="sin"` marcado por omisión y `value="compra"`), `grupoCompra` (oculto con `hidden` mientras no sea compra) con `dicCosto` (`<input type="text" inputmode="decimal">`) y `dicRefacciones` (`maxlength="500"`), `dicDias` (`<input type="number" min="1" max="365" step="1" required>`), `dicFotos` (`<input type="file" multiple accept="image/jpeg,image/png">`), `listaFotosElegidas`, `errDicFotos` (`role="alert"`), `errDicFormulario` (mensaje de validación del navegador, `role="alert"`) y `btnDictamen`.

- [ ] **Step 1: escribir la prueba de integración que falla.** `UnTecnicoVeElFormularioDelDictamenConSusLimites`: el HTML contiene los ids de arriba, `maxlength="1000"` en `dicDescripcion`, `maxlength="500"` en `dicRefacciones`, `min="1"` y `max="365"` en `dicDias`, `accept="image/jpeg,image/png"` y `multiple` en `dicFotos`, y el texto "de 1 a 6 fotos".
- [ ] **Step 2: correr y ver que falla.**
- [ ] **Step 3: implementar** el HTML del panel y `PanelDictamen.montar(ctx)`: mostrar u ocultar `grupoCompra` según el radio (y exigir `dicCosto` solo con compra); lista de las fotos elegidas con su nombre y tamaño, que se actualiza al cambiar `dicFotos`; al enviar (`submit`), `Trabajo.validarDictamen` y `Trabajo.validarFotos`: si devuelven un mensaje se escribe en `errDicFormulario` o `errDicFotos` y no sale petición (el foco va al campo que falla); si no, `ctx.enviar(() => apiClient.postForm('/Proxy/Ordenes/{n}/Dictamen', Trabajo.formularioDictamen(datos, [...dicFotos.files])), 'Dictamen enviado en la orden N.')`; el formulario solo se limpia si `enviar` devuelve `true` (con un error conserva texto y fotos). Los límites y el `required` nativo con `:user-invalid` como en el motivo de "Por aprobar".
- [ ] **Step 4: correr** `FullyQualifiedName~IntegracionWebTests` y `node --test SistemaSolicitudes.Tests/Web/Js` → pasan.
- [ ] **Step 5: commit.** `"Técnico: panel del dictamen con fotos"`.

### Task 5: Panel de ejecución (pausar, reanudar, terminar con material)

**Files:**
- Modify: `SistemaSolicitudesWeb\Views\Tecnico\MisOrdenes.cshtml` (el `panelEjecucion` y su variante de reanudar), `SistemaSolicitudesWeb\wwwroot\css\Tecnico\Tecnico.css`
- Modify: `SistemaSolicitudesWeb\wwwroot\js\Tecnico\PanelEjecucion.js`
- Test: `SistemaSolicitudes.Tests\Web\IntegracionWebTests.cs`

**Interfaces:**
- Consume: `Trabajo.cuerpoPausa`, `.validarFinalizar`, `.cuerpoFinalizar`; `ctx`; `apiClient.get/put`.
- Produce: dentro de `panelEjecucion`: `formPausa` (`pausaMotivo` `required maxlength="500"`, `errPausa`, `btnPausar`), `formTerminar` (`terTrabajo` `required maxlength="1000"`, `terMaterial` (`<select>`), `terCantidad` (`<input type="number" min="1" step="1">`), `btnAgregarMaterial`, `listaMaterialesUsados`, `errTerminar` `role="alert"`, `btnTerminar`); y `panelReanudar` con `btnReanudar` (visible solo en `EnPausa`).

- [ ] **Step 1: escribir la prueba de integración que falla.** `UnTecnicoVeLosFormulariosDeEjecucion`: el HTML contiene los ids de arriba, `maxlength="500"` en `pausaMotivo`, `maxlength="1000"` en `terTrabajo` y `min="1"` en `terCantidad`.
- [ ] **Step 2: correr y ver que falla.**
- [ ] **Step 3: implementar** el HTML y `PanelEjecucion.montar(ctx)`: `EnProceso` muestra `formPausa` y `formTerminar`; `EnPausa` muestra `panelReanudar`. Materiales: `GET /Proxy/Materiales` una vez al abrir el panel (sin esperar), solo con `cantidadDisponible > 0`, por nombre; cada opción dice nombre, unidad y "hay N"; "Agregar material" suma la línea (con `disponible` del material) a `listaMaterialesUsados` con su botón "Quitar" (el foco pasa al select tras quitar); no se agrega un material repetido ni con cantidad inválida (mensaje en `errTerminar`). Pausar: `Trabajo.cuerpoPausa` (si es `null`, no sale petición y el campo queda marcado) y `ctx.enviar(() => apiClient.put('/Proxy/Ordenes/{n}/Pausa', cuerpo), 'Orden N en pausa.')`. Terminar: `Trabajo.validarFinalizar` (si devuelve mensaje, va a `errTerminar` y no sale petición) y `ctx.enviar(() => apiClient.put('/Proxy/Ordenes/{n}/Finalizar', Trabajo.cuerpoFinalizar(...)), 'Trabajo de la orden N terminado.')`. Reanudar: `ctx.enviar(() => apiClient.put('/Proxy/Ordenes/{n}/Reanudar'), 'Orden N reanudada.')`. Los formularios solo se limpian si `enviar` devuelve `true`. Si la carga de materiales falla, se avisa con "Reintentar" y se puede terminar sin material.
- [ ] **Step 4: correr** `FullyQualifiedName~IntegracionWebTests` y `node --test SistemaSolicitudes.Tests/Web/Js` → pasan.
- [ ] **Step 5: commit.** `"Técnico: panel de ejecución con pausa, reanudar y terminar con material"`.

### Task 6: Órdenes de prueba y verificación en el navegador

**Files:** sin código nuevo salvo lo que corrija la verificación. Datos de prueba en la base local `SistemaSolicitudes` (no van en commits).

- [ ] **Step 1: levantar la API (`https://localhost:7286`) y la Web (`https://localhost:7086`)** (`dotnet run --no-launch-profile` con `ASPNETCORE_URLS`) y esperar a que respondan.
- [ ] **Step 2: crear órdenes asignadas a `tecnico.perez@sistemas.edu.mx`** con la API real: crear 4 solicitudes como `agarcia`, aprobarlas con `jefe.area`, aceptarlas y generar su orden interna sin técnico con el jefe ejecutor, y asignarlas a Roberto Pérez con `jefe.oficina` (`PUT api/Ordenes/{n}/Tecnico`); una con prioridad `Urgente` y una con HTML en el trabajo a realizar. Las claves de prueba están en los scripts de `Scripts\`; no repetirlas en el chat.
- [ ] **Step 3: recorrer como el técnico** con capturas (no solo medidas) a 360, 768 y 1280 px con un `<iframe>` del ancho (con `transform: scale(...)` para ver el ancho completo): una orden completa (empezar → dictamen sin compra con 2 fotos reales JPG/PNG → en proceso → pausar → reanudar → terminar con material) y otra con compra (dictamen y ver "Esperando la validación del jefe ejecutor"); dictamen sin fotos, con un archivo que no es foto y con costo inválido (0 peticiones); doble clic en cada acción (una petición); un 409 simulado (mensaje y detalle al día); error de red simulado al subir el dictamen (conserva lo escrito y las fotos); foco tras cada acción; consola sin errores.
- [ ] **Step 4: corregir lo que salga**, con prueba primero cuando sea lógica pura, y volver a verificar.
- [ ] **Step 5: parar la API y la Web.** Commit con las correcciones: `"Técnico: correcciones de la prueba en navegador"` (si las hubo).

### Task 7: Revisor, suite completa y memoria

- [ ] **Step 1:** `dotnet test SistemaSolicitudes.Tests` completo → 0 fallos.
- [ ] **Step 2:** `caveman:cavecrew-reviewer` en solo lectura (solo Read, Grep, Glob y Bash con `git show/diff/log/status`) sobre el rango del tramo, con el Review Focus de este plan; resolver los bugs reales y los riesgos, con prueba primero cuando sea lógica pura.
- [ ] **Step 3:** memoria (`pantallas-web-por-rol`, `estado-sesion-2026-11-18`, `MEMORY.md`): técnico tramo 1 hecho, archivos, decisiones, cómo se recrean las órdenes de prueba, deuda y lo que falta del tramo 2.
- [ ] **Step 4:** commit final si quedó algo. El push lo hace David.

## Autocomprobación

- **Cobertura de la spec:** metas 1 y 5 (Task 1), 2 (Task 3), 3 y 4 (Tasks 3 a 5), 6 (Tasks 3, 4, 5 y 6); no metas respetadas (sin herramientas, borrador ni cotización); antimetas en el Review Focus y las tareas 2 a 6.
- **Consistencia de tipos:** `Trabajo.*` se define en la Task 2 con esos nombres y se usa igual en las Tasks 3 a 5; el contrato `ctx` de la Task 3 es el que consumen los paneles de las Tasks 4 y 5; los ids de cada tarea son los que verifica su prueba de integración.
