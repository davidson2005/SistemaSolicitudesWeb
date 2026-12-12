# Pantallas del jefe de área: plan de implementación

> **Para quien ejecute:** SUB-SKILL REQUERIDA: usar superpowers:subagent-driven-development (recomendado) o superpowers:executing-plans para implementar este plan tarea por tarea. Los pasos usan casillas (`- [ ]`) para llevar el avance.

**Meta:** el rol `JEFE_AREA_SOLICITANTE` entra a la Web, ve las solicitudes de su área por aprobar, las aprueba o rechaza (con motivo), consulta su historial y puede crear solicitudes.

**Arquitectura:** controlador mínimo `JefeAreaController` (solo devuelve vistas) y vistas, JavaScript y CSS propios sobre el proxy `/Proxy/...` ya hecho, igual que el solicitante. La lógica pura va en `resolucion.js` (probada con `node:test`); lo que toca el DOM se verifica a mano en el navegador.

**Pila:** ASP.NET Core MVC (net10.0), Bootstrap 5.3.3, JavaScript sin dependencias, xUnit y `node:test` (corre dentro de `dotnet test`).

**Spec:** `docs\superpowers\specs\2026-11-29-pantallas-jefe-area-design.md` (aprobada por David el 2026-11-29). Receta y decisiones previas: memoria `pantallas-web-por-rol`.

## Restricciones globales

Rutas relativas a `C:\Users\chich\source\proyectos\SistemaSolicitudesWeb\`; la Web es `SistemaSolicitudesWeb\`, las pruebas `SistemaSolicitudes.Tests\`.

- Todo texto que venga de la API se escribe con `textContent`; nunca `innerHTML`, `outerHTML`, `insertAdjacentHTML` ni `document.write`.
- Ningún script de vista usa `bootstrap` mientras se carga (el layout carga `bootstrap.bundle` al final); se toma dentro de una función, al abrir: `bootstrap.Modal.getOrCreateInstance(el)`.
- Ningún botón que pueda tener el foco usa `disabled`: se usa `aria-disabled="true"` + clase `disabled` y el listener ignora el clic.
- Navegador mínimo: Chrome o Edge 120. Sin scroll horizontal a 360, 768 y 1280 px; objetivos táctiles de 40 px (44 con `pointer: coarse`, variable `--sol-objetivo`).
- Rechazar: motivo obligatorio, máximo 250 caracteres (`RechazarSolicitudDto`); el texto del botón y la ayuda dicen que la persona tendrá que crear otra solicitud.
- Los mensajes de error de la API se muestran tal cual (`e.message` de `apiClient`).
- Estados de la API llegan como nombre del enum: solicitud `PorAprobar`, `Pendiente`, `Aceptada`, `Rechazada`, `Cancelada`. El texto legible lo da `js\Solicitante\avance.js` (`Avance.calcular(estado, estadoOrden)`).
- Mensajes de commit en español, sin línea `Co-Authored-By`. Nunca incluir `.vscode\` ni `Scripts\crear-perfil-vscode.ps1`. No hacer push.
- Pruebas: `dotnet test SistemaSolicitudes.Tests --filter "FullyQualifiedName~<Clase>"`; JavaScript: `node --test SistemaSolicitudes.Tests/Web/Js`. Parar la API y la Web antes de compilar (bloquean los DLL).

## Review Focus

Modos de fallo que la spec implica y que ninguna tarea cubriría por sí sola; cada línea tiene su prueba en la tarea indicada.

1. Doble clic (o Enter repetido) en Aprobar o Rechazar manda dos peticiones: la segunda responde conflicto y se muestra como error aunque la primera funcionó. Se espera una sola petición por acción. (Tarea 3: `unaALaVez`.)
2. Motivo de solo espacios o de más de 250 caracteres se manda a la API. Se espera que no salga ninguna petición. (Tarea 3: `cuerpoRechazo`.)
3. Se resuelve el último folio de la lista: el detalle queda mostrando un folio que ya no existe. Se espera pasar al siguiente o, sin más, al estado vacío "No hay solicitudes por aprobar." (Tarea 3: `siguienteFolio`, `textoPendientes`.)
4. Otro jefe o SUPER_ADMIN ya resolvió la solicitud (404 o 409): se espera mostrar el mensaje de la API y recargar la lista para que desaparezca. (Tarea 3: `debeRecargar`.)
5. Texto de la API con HTML (descripción, motivo, nombre) se interpreta como marcado. Se espera verlo literal. (Tarea 3: prueba `sinInnerHTML` sobre los scripts de `js\JefeArea\` y `js\Solicitante\`.)

---

### Tarea 1: Habilitar el rol (destino, menú, controlador, vistas esqueleto)

**Archivos:**
- Modificar: `SistemaSolicitudesWeb\Constantes\Roles.cs` (`Destinos`, y el comentario sobre qué roles siguen fuera)
- Modificar: `SistemaSolicitudesWeb\Services\Menu\MenuPorRol.cs`
- Crear: `SistemaSolicitudesWeb\Controllers\JefeArea\JefeAreaController.cs`
- Crear: `SistemaSolicitudesWeb\Views\JefeArea\_ViewStart.cshtml` (igual que `Views\Solicitante\_ViewStart.cshtml`), `PorAprobar.cshtml`, `Historial.cshtml` (esqueletos: `<h2>` con el título y `ViewData["Title"]`)
- Probar: `SistemaSolicitudes.Tests\Web\MenuPorRolTests.cs`, `SistemaSolicitudes.Tests\Web\IntegracionWebTests.cs`

**Interfaces:**
- Produce: `Roles.Destinos[Roles.JefeAreaSolicitante] == ("PorAprobar", "JefeArea")`; `JefeAreaController.PorAprobar()` y `.Historial()` (GET, `IActionResult`, `VistaPantalla()`); menú con `Controlador`/`Accion`: `("JefeArea","PorAprobar")`, `("JefeArea","Historial")`, `("Solicitante","NuevaSolicitud")`, más `CambiarContrasena`.

- [ ] **Paso 1: escribir las pruebas que fallan**
  - En `MenuPorRolTests`: `ElJefeDeAreaVePorAprobarHistorialNuevaSolicitudYCambiarContrasenaSinBuscador` (textos `"Por aprobar"`, `"Historial"`, `"Nueva solicitud"`, `"Cambiar contraseña"`; `Buscador == false`; los `Controlador`/`Accion` de arriba) y `ElJefeDeAreaTienePantallaYSuControladorExigeSoloEseRol` (misma forma que la del solicitante: `TienePantalla`, `Destinos`, hereda de `ControladorPantalla`, un solo `[Authorize]` con `Roles == Roles.JefeAreaSolicitante`).
  - En `IntegracionWebTests`: `[Theory] UnJefeDeAreaAbreSusPantallas` (`/JefeArea/PorAprobar`, `/JefeArea/Historial` → 200 con `WebDePrueba(rolConSesion: Roles.JefeAreaSolicitante)`); `[Theory] UnJefeDeAreaNoEntraAAdminNiAMisSolicitudes` (`/Admin/Solicitudes`, `/Solicitante/MisSolicitudes` → 302 a `/Login/Index`, como `UnSolicitanteNoEntraALasPantallasDeAdmin`); `[Theory] UnSolicitanteNoEntraALasPantallasDelJefeDeArea` (las dos rutas de `JefeArea` → 302 a `/Login/Index`).
- [ ] **Paso 2: correr y ver que fallan.** `dotnet test SistemaSolicitudes.Tests --filter "FullyQualifiedName~MenuPorRolTests|FullyQualifiedName~IntegracionWebTests"` → FALLA (no existe `JefeAreaController`).
- [ ] **Paso 3: implementar.** `JefeAreaController : ControladorPantalla` con `[Authorize(Roles = Roles.JefeAreaSolicitante)]` y las dos acciones; `Destinos` y `MenuPorRol.Para` (`Roles.JefeAreaSolicitante`, `Buscador: false`, íconos `bi-inbox`, `bi-clock-history`, `bi-plus-circle`); vistas esqueleto.
- [ ] **Paso 4: correr y ver que pasan** las mismas pruebas, más `NingunaOpcionApuntaAUnaAccionInexistente` (ya existe: exige que las acciones del menú existan).
- [ ] **Paso 5: commit.** `git add SistemaSolicitudesWeb SistemaSolicitudes.Tests` y `git commit -m "Jefe de área: rol habilitado con su menú, controlador y pantallas vacías"`.

### Tarea 2: Nueva solicitud también para el jefe de área

**Archivos:**
- Modificar: `SistemaSolicitudesWeb\Controllers\Solicitante\SolicitanteController.cs`
- Modificar: `SistemaSolicitudesWeb\Views\Solicitante\NuevaSolicitud.cshtml` (el `data-url-mis-solicitudes` sale de `ViewData["UrlVolver"]`)
- Probar: `SistemaSolicitudes.Tests\Web\MenuPorRolTests.cs` (actualizar `ElSolicitanteTieneP...`), `SistemaSolicitudes.Tests\Web\IntegracionWebTests.cs`

**Interfaces:**
- Consume: Tarea 1 (`JefeArea/Historial`).
- Produce: `GET /Solicitante/NuevaSolicitud` abre para `SOLICITANTE` y `JEFE_AREA_SOLICITANTE`; `ViewData["UrlVolver"]` = `Url.Action("Historial","JefeArea")` para el jefe y `Url.Action("MisSolicitudes","Solicitante")` para el solicitante.

- [ ] **Paso 1: escribir las pruebas que fallan.** En `IntegracionWebTests`: `UnJefeDeAreaAbreNuevaSolicitudYVuelveASuHistorial` (200; el HTML contiene `data-url-mis-solicitudes="/JefeArea/Historial"`); `UnSolicitanteAbreNuevaSolicitudYVuelveAMisSolicitudes` (contiene `"/Solicitante/MisSolicitudes"`). Actualizar en `MenuPorRolTests` la prueba del solicitante: el `[Authorize]` de clase de `SolicitanteController` pasa a ser `Roles.Solicitante + "," + Roles.JefeAreaSolicitante`, y `MisSolicitudes` conserva un `[Authorize(Roles = Roles.Solicitante)]` propio (MVC suma clase y acción, así que la acción reduce el grupo). Añadir a la prueba que `MisSolicitudes` exige solo `SOLICITANTE`.
- [ ] **Paso 2: correr y ver que fallan** (`/Solicitante/NuevaSolicitud` da 302 para el jefe).
- [ ] **Paso 3: implementar** el cambio de atributos y `ViewData["UrlVolver"]` en `NuevaSolicitud()` (`User.IsInRole`).
- [ ] **Paso 4: correr** `FullyQualifiedName~MenuPorRolTests|FullyQualifiedName~IntegracionWebTests` → pasan, incluidas `UnJefeDeAreaNoEntraAAdminNiAMisSolicitudes` y `UnSuperAdminNoEntraAMisSolicitudes`.
- [ ] **Paso 5: commit.** `"Nueva solicitud: también la abre el jefe de área y vuelve a su historial"`.

### Tarea 3: Lógica pura de resolución (`resolucion.js`) y vigilancia de `innerHTML`

**Archivos:**
- Crear: `SistemaSolicitudesWeb\wwwroot\js\JefeArea\resolucion.js` (patrón de `js\Solicitante\avance.js`: IIFE, `window.Resolucion` y `module.exports`)
- Probar: `SistemaSolicitudes.Tests\Web\Js\resolucion.test.js`, `SistemaSolicitudes.Tests\Web\Js\sinInnerHTML.test.js`

**Interfaces (producen, lo usan las Tareas 4 y 5):**
- `cuerpoRechazo(motivo: string): { motivo: string } | null`: recorta; `null` si queda vacío o pasa de 250 caracteres.
- `textoResultado(accion: 'aprobar' | 'rechazar', folio: string): string`: `"Solicitud SOL-26-001 aprobada. Ya pasó a mantenimiento."` / `"Solicitud SOL-26-001 rechazada. La persona verá tu motivo."`
- `siguienteFolio(folios: string[], resuelto: string): string | null`: el folio que queda en la posición del resuelto; si era el último, el nuevo último; sin más, `null`; si `resuelto` no está, el primero (o `null`).
- `textoPendientes(total: number): string`: `0` → `"No hay solicitudes por aprobar."`, `1` → `"1 solicitud por aprobar"`, `n` → `"n solicitudes por aprobar"`.
- `debeRecargar(status: number | undefined): boolean`: `true` para 404 y 409.
- `unaALaVez<T>(accion: () => Promise<T>): () => Promise<T | undefined>`: mientras la llamada anterior no termina (resuelta o rechazada), las demás devuelven `undefined` sin ejecutar `accion`; al terminar vuelve a permitir.

- [ ] **Paso 1: escribir las pruebas que fallan** (`node:test`, con los valores de arriba): una por función y, además, `cuerpoRechazo('   ')`, `cuerpoRechazo('a'.repeat(251))` → `null` y `cuerpoRechazo('a'.repeat(250))` válido; `siguienteFolio(['A','B','C'],'B') === 'C'`, `('C') === 'B'`, `(['A'],'A') === null`, `(['A','B'],'Z') === 'A'`; `debeRecargar(404/409) === true`, `(400/500/undefined) === false`; `unaALaVez`: dos llamadas seguidas ejecutan `accion` una vez, y tras resolverse una tercera la ejecuta de nuevo (también tras un rechazo). `sinInnerHTML.test.js`: lee todos los `.js` de `wwwroot\js\JefeArea` y `wwwroot\js\Solicitante` y falla si alguno contiene `innerHTML`, `outerHTML`, `insertAdjacentHTML` o `document.write` fuera de comentarios; incluye una comprobación de que el detector sí encuentra el patrón en un texto de ejemplo.
- [ ] **Paso 2: correr y ver que fallan.** `node --test SistemaSolicitudes.Tests/Web/Js` → FALLA (no existe `resolucion.js`).
- [ ] **Paso 3: implementar** `resolucion.js` con esas firmas.
- [ ] **Paso 4: correr** `node --test SistemaSolicitudes.Tests/Web/Js` → todo pasa (incluidas las pruebas anteriores de la carpeta).
- [ ] **Paso 5: commit.** `"Jefe de área: lógica de resolución probada y vigilancia de innerHTML"`.

### Tarea 4: Pantalla "Por aprobar"

**Archivos:**
- Modificar: `SistemaSolicitudesWeb\Views\JefeArea\PorAprobar.cshtml`
- Crear: `SistemaSolicitudesWeb\wwwroot\js\JefeArea\PorAprobar.js`, `SistemaSolicitudesWeb\wwwroot\css\JefeArea\JefeArea.css`
- Modificar: `SistemaSolicitudes.Tests\Web\Js\sinBootstrapAlCargar.test.js` (que revise también `wwwroot\js\JefeArea\`; agregar `Resolucion: global` al entorno comodín)
- Probar: `SistemaSolicitudes.Tests\Web\IntegracionWebTests.cs`

**Interfaces:**
- Consume: `Resolucion.*` (Tarea 3), `AvisoError.mostrarError(caja, mensaje, reintentar, opciones)` / `ocultarError(caja, destino)` de `js\Solicitante\aviso.js`, `Paginacion.estado(respuesta)` de `js\Solicitante\paginacion.js`, `apiClient.get/put` (`PUT` ya existe).
- Produce: vista con estos ids: `vistaPorAprobar` (raíz, `data-vista="lista"|"detalle"`), `resumenPendientes` (`role="status"`), `listaPorAprobar`, `estadoLista`, `avisoError`, `avisoResultado` (`role="status"`, presente y vacío desde el inicio), `detalleVacio`, `detalleContenido`, `detFolio`, `detSolicitante`, `detLugar`, `detDescripcion`, `detEjecucion`, `detFecha`, `btnVolverLista`, `formRechazo` con `motivo` (`<textarea required maxlength="250" data-error="errMotivo">`, contador, ayuda "La persona verá tu motivo y tendrá que crear otra solicitud"), `btnAprobar`, `btnRechazar`, `errMotivo`.

- [ ] **Paso 1: escribir la prueba de integración que falla.** `UnJefeDeAreaAbrePorAprobarConSusControles`: el HTML contiene los ids de arriba, `maxlength="250"` y `required` en `motivo`, `data-error="errMotivo"`, `role="status"` en `avisoResultado` sin `d-none`, y los `<script src>` de `aviso.js`, `paginacion.js`, `avance.js`, `resolucion.js` aparecen antes que el de `PorAprobar.js`. Extender `sinBootstrapAlCargar.test.js` para revisar también `js\JefeArea` (sin la vista aún, pasa; sirve de red desde ya).
- [ ] **Paso 2: correr y ver que falla** (la vista es un esqueleto).
- [ ] **Paso 3: implementar la vista, el CSS y `PorAprobar.js`** con esta conducta:
  - Carga: `GET /Proxy/Solicitudes` con `{ pagina: 1, tamanoPagina: 20, estado: 'PorAprobar', orden: 'antiguas' }`; valida la forma de la respuesta (`Array.isArray(datos)`, `Number.isInteger(pagina)`) con un mensaje en español como `MisSolicitudes.js`; el encabezado `resumenPendientes` usa `Resolucion.textoPendientes(total)`.
  - Lista: un `<button>` por folio (folio, descripción, quién pidió, fecha); seleccionar uno pide `GET /Proxy/Solicitudes/{folio}` (un `AbortController` por selección, con la guarda `vigente()` de `MisSolicitudes.js`) y llena el detalle con `textContent`.
  - Disposición: contenedor con `container-type: inline-size`; a partir de 56rem lista y detalle van lado a lado; por debajo, `data-vista` alterna entre lista y detalle con `btnVolverLista`, y el foco pasa al encabezado del detalle y regresa al folio elegido al volver (no hay modal).
  - Aprobar: `Resolucion.unaALaVez` alrededor de `apiClient.put('/Proxy/Solicitudes/{folio}/Aprobar')`; éxito: quita el folio, elige `Resolucion.siguienteFolio` (o muestra `detalleVacio`), actualiza el encabezado y escribe `Resolucion.textoResultado` en `avisoResultado`.
  - Rechazar: `Resolucion.cuerpoRechazo(motivo)` (si es `null`, no hay petición: el campo queda inválido con el mensaje de `errMotivo`, usando `FormularioSolicitud.exigirTexto` de `js\Solicitante\formulario.js`; cárgalo antes); envía `PUT /Proxy/Solicitudes/{folio}/Rechazar` con ese cuerpo; mismo tratamiento de éxito.
  - Error de la API: se muestra `e.message` en `avisoError`; si `Resolucion.debeRecargar(e.status)`, se recarga la lista.
  - Mientras una acción está en vuelo los dos botones llevan `aria-disabled="true"` + clase `disabled`.
  - Errores de carga con "Reintentar" vía `AvisoError`; el reintento no pierde el foco.
- [ ] **Paso 4: correr** `FullyQualifiedName~IntegracionWebTests` y `node --test SistemaSolicitudes.Tests/Web/Js` → pasan.
- [ ] **Paso 5: commit.** `"Jefe de área: pantalla Por aprobar con aprobar y rechazar con motivo"`.

### Tarea 5: Pantalla "Historial"

**Archivos:**
- Modificar: `SistemaSolicitudesWeb\Views\JefeArea\Historial.cshtml`
- Crear: `SistemaSolicitudesWeb\wwwroot\js\JefeArea\Historial.js`
- Modificar: `SistemaSolicitudesWeb\wwwroot\css\JefeArea\JefeArea.css` (la tabla responsiva con `@container`; copia el patrón de `css\Solicitante\Solicitante.css`, sin tocar ese archivo)
- Probar: `SistemaSolicitudes.Tests\Web\IntegracionWebTests.cs`

**Interfaces:**
- Consume: `AvisoError`, `Paginacion`, `Avance` (`calcular`, `textoOrden`, `textoDias`) de `js\Solicitante\`, `apiClient.get`.
- Produce: vista con `vistaHistorial`, filtros `.JA-Filtro` con `data-estado` (`""` Todas, `Pendiente` En trámite, `Aceptada` Aceptadas, `Rechazada` Rechazadas, `Cancelada` Canceladas), `avisoCreada` (`role="status"`, visible y vacío), `avisoError`, tabla con `<caption>` y roles explícitos (como `MisSolicitudes.cshtml`), `paginacion`, `modalDetalle`.

- [ ] **Paso 1: escribir la prueba de integración que falla.** `UnJefeDeAreaAbreHistorialConSusFiltros`: el HTML contiene `<caption`, los cinco `data-estado`, `avisoCreada` con `role="status"` sin `d-none`, `<table role="table"`, `role="columnheader"` y los `<script src>` de `aviso.js`, `paginacion.js`, `avance.js` antes del de `Historial.js`.
- [ ] **Paso 2: correr y ver que falla.**
- [ ] **Paso 3: implementar** siguiendo `MisSolicitudes.js` (carga con `GET /Proxy/Solicitudes`, página 10, estado del filtro, orden "recientes"; columnas Folio, Quién pidió, Servicio, Fecha, Estado con `Avance.calcular`; el detalle abre en un modal con motivo de rechazo y datos de la orden; `?creada=folio` se avisa una vez: "Solicitud X enviada."; mismas reglas de foco, `aria-disabled` en el paginador y modal tomado con `getOrCreateInstance` al abrir). Cuando haya dos pantallas con el mismo código de tabla, no extraer nada en este tramo: se anota como deuda.
- [ ] **Paso 4: correr** `FullyQualifiedName~IntegracionWebTests` y `node --test SistemaSolicitudes.Tests/Web/Js` → pasan (`sinBootstrapAlCargar` y `sinInnerHTML` cubren los nuevos scripts).
- [ ] **Paso 5: commit.** `"Jefe de área: pantalla Historial con filtros y detalle"`.

### Tarea 6: Usuario de prueba y verificación en el navegador

**Archivos:** sin código nuevo salvo lo que corrija la verificación. Datos de prueba en la base local `SistemaSolicitudes` (no van en commits).

- [ ] **Paso 1: crear los datos.** Con `sqlcmd` (`-S localhost -d SistemaSolicitudes -E -C`): un usuario `jefe.prueba@sistemas.edu.mx` con rol `JEFE_AREA_SOLICITANTE`, `AreaId` = el del solicitante de prueba `agarcia@sistemas.edu.mx`, contraseña de prueba en texto plano (la API la convierte a hash al arrancar, como `Scripts\DatosPrueba.sql`) y `DebeCambiarContrasena = 0`; `UPDATE Areas SET JefeId = <su Id>` para esa área. No repetir la contraseña en el chat.
- [ ] **Paso 2: levantar la API (`https://localhost:7286`) y la Web (`https://localhost:7086`)** con `dotnet run --no-launch-profile` y `ASPNETCORE_URLS`, y esperar a que respondan.
- [ ] **Paso 3: crear 3 solicitudes como `agarcia`** desde la pantalla Nueva solicitud (quedan `PorAprobar`).
- [ ] **Paso 4: recorrer como el jefe**, con capturas (no solo medidas) a 360, 768 y 1280 px usando un `<iframe>` de ese ancho: lista y detalle, aprobar una, rechazar una con motivo (y sin motivo: no sale petición), ver el Historial con la rechazada y su motivo, crear una solicitud como jefe y volver al Historial, consola sin errores. Comprobar con `javascript_tool` que el foco no cae a `<body>` tras aprobar/rechazar ni tras un error de carga simulado (`window.fetch` rechazado) y que dos clics rápidos en Aprobar mandan una sola petición.
- [ ] **Paso 5: corregir lo que salga**, con prueba primero cuando sea lógica pura, y volver a verificar.
- [ ] **Paso 6: parar la API y la Web.** Commit solo si hubo correcciones: `"Jefe de área: correcciones de la prueba en navegador"`.

### Tarea 7: Revisor, suite completa y memoria

- [ ] **Paso 1:** `dotnet test SistemaSolicitudes.Tests` completo → 0 fallos (hoy 1409 pruebas más las nuevas).
- [ ] **Paso 2:** lanzar `caveman:cavecrew-reviewer` en solo lectura (permitir solo Read, Grep, Glob y Bash con `git show/diff/log/status`; prohibir el resto de Bash) sobre el rango del tramo; resolver los bugs reales y los riesgos, con prueba primero cuando sea lógica pura; una ronda de re-revisión sobre las correcciones.
- [ ] **Paso 3:** actualizar la memoria (`pantallas-web-por-rol`, `estado-sesion-2026-11-18`, `MEMORY.md`): jefe de área hecho, archivos, decisiones (Rechazar incluido; "Mi personal" fuera; lista y detalle sin modal en teléfono), usuario de prueba y cómo recrearlo, deuda (código de tabla repetido entre Mis solicitudes e Historial).
- [ ] **Paso 4:** commit final si quedó algo. El push lo hace David.

## Autocomprobación

- **Cobertura de la spec:** metas 1 (T1), 2 (T3, T4), 3 (T5), 4 (T2), 5 (T1), 6 (T4, T5, T6); no metas respetadas (no hay Mi personal, fotos, buscador, contador); restricciones de proxy y reglas del proyecto en "Restricciones globales".
- **Cambio frente a la spec (llamada del plan):** en teléfono el detalle de "Por aprobar" no es un modal a pantalla completa sino una vista que alterna con la lista (`data-vista`) y un botón "Volver a la lista"; la spec dejaba la disposición exacta al constructor. Una sola copia del detalle, sin tomar `bootstrap` al cargar y con manejo de foco más simple.
- **Consistencia de tipos:** `Resolucion.*` se define en la Tarea 3 y se usa con esos nombres en las Tareas 4 y 5; los ids de la Tarea 4 son los que verifica su prueba de integración.
