# Pantallas del solicitante: plan de implementación

> **Para quien lo ejecute:** usar superpowers:subagent-driven-development (recomendado) o superpowers:executing-plans. Los pasos usan casillas (`- [ ]`).

**Meta:** que el rol `SOLICITANTE` entre a la Web, vea sus solicitudes con estado y avance, y cree solicitudes nuevas, en teléfono, tableta y escritorio.

**Arquitectura:** controlador mínimo `SolicitanteController` que solo devuelve vistas (heredado de `ControladorPantalla`); las vistas hablan con la API por el proxy `/Proxy/{ruta}` con `apiClient`. Se habilita el rol agregándolo a `Roles.Destinos` y a `MenuPorRol`. `Admin` no se toca.

**Tecnología:** ASP.NET Core 10 MVC (Razor), Bootstrap 5 de `wwwroot\lib`, JavaScript del navegador sin framework, xUnit, `node --test` para la lógica pura de JavaScript.

**Spec:** `docs/superpowers/specs/2026-11-28-pantallas-solicitante-design.md`

## Restricciones globales

- **Documentación al día (David lo pidió dos veces):** antes de escribir código que dependa de una API de .NET 10, ASP.NET Core, Bootstrap, JavaScript o HTML/CSS que no esté ya usada en el repo, consultar Context7 (`resolve-library-id` y luego `query-docs`, una consulta por concepto). Antes de cada vista, CSS o JavaScript de interfaz, consultar `modern-web-guidance` (`npx -y modern-web-guidance@latest search "<consulta>"` y `retrieve "<id>"`). En la respuesta final de cada tarea, decir qué se consultó. Guías ya recuperadas para este tramo: `responsive-table` y `validate-input-after-interaction`.
- Responsivo a 360, 768 y 1280 px, sin scroll horizontal; controles táctiles de al menos 40 px.
- El JWT nunca llega al JavaScript; todo va por `/Proxy/...` con `apiClient` (ya manda el token antiforgery).
- Español en textos, comentarios y nombres, como el resto del repo. Comentarios solo con el porqué.
- No se crea ni se cambia nada de `AdminController`, sus vistas ni su JavaScript.
- Commits en español, sin línea `Co-Authored-By`. Nunca incluir `.vscode\*` ni `Scripts\crear-perfil-vscode.ps1` (se quedan modificados a propósito). Sin push.
- Rutas desde `C:\Users\chich\source\proyectos\SistemaSolicitudesWeb`.

## Foco de revisión

Entradas o condiciones que el diseño implica y que ninguna tarea nueva cubriría sola; cada una tiene su prueba en la tarea indicada.

1. Un `SOLICITANTE` entra a `/Admin/Solicitudes` (la API lo bloquearía, pero la Web debe negarlo antes): tarea 2.
2. Una solicitud sin orden (`estadoOrden` nulo) o con estado desconocido: el avance no truena y muestra el estado tal cual: tarea 1.
3. Una solicitud rechazada o cancelada no muestra barra de avance corriendo como si siguiera viva: tarea 1.
4. La API responde 400 con `mensaje` al crear (por ejemplo el límite de solicitudes abiertas): el formulario muestra el mensaje y no se queda cargando: tarea 3.
5. Texto de la API con `<` o `&` (descripción de otra persona, motivo de rechazo): se escribe con `textContent`, nunca con `innerHTML`: tareas 2 y 3.

---

### Tarea 1: Lógica del avance (JavaScript puro, con prueba)

**Archivos:**
- Crear: `SistemaSolicitudesWeb\wwwroot\js\Solicitante\avance.js`
- Crear: `SistemaSolicitudes.Tests\Web\Js\avance.test.js`

**Interfaces:**
- Produce: `window.Avance.calcular(estado, estadoOrden)` devuelve `{ pasos: number, actual: number, texto: string, tono: 'ok' | 'espera' | 'info' | 'alto' }`. `pasos` es siempre 4. En Node se exporta con `module.exports = { calcular }` (el archivo se carga como script normal en el navegador).

Pasos de la barra: 1 Enviada, 2 Visto bueno, 3 En atención, 4 Cerrada. Antes de escribir la prueba, confirmar en `SistemaSolicitudesApplication\Solicitudes\SolicitudService.cs` (método `ListarAsync`) con qué texto llegan `estado` y `estadoOrden` (se espera el nombre del enum, como usa el filtro de `Views\Admin\Solicitudes.cshtml`) y ajustar la tabla si difiere. Tabla de decisión (`estado` es el nombre de `EstadoSolicitud` y `estadoOrden` el de `EstadoOrden` o `null`):

| estado | estadoOrden | actual | texto | tono |
|---|---|---|---|---|
| `PorAprobar` | cualquiera | 1 | `Esperando visto bueno de tu jefe de área` | `espera` |
| `Pendiente` | cualquiera | 2 | `Esperando a mantenimiento` | `espera` |
| `Aceptada` | `null` | 2 | `Aceptada, falta generar la orden` | `info` |
| `Aceptada` | `PorAsignar`, `Asignada`, `EnDiagnostico`, `EnProceso`, `EnPausa`, `FinalizadaTecnico` | 3 | `PorAsignar`: `Esperando técnico`; `Asignada`: `Técnico asignado`; `EnDiagnostico`: `Técnico en revisión`; `EnProceso`: `En reparación`; `EnPausa`: `En pausa`; `FinalizadaTecnico`: `Trabajo terminado, falta el cierre` | `info` |
| `Aceptada` | `Cerrada` | 4 | `Terminada` | `ok` |
| `Aceptada` | `Cancelada` | 0 | `Orden cancelada` | `alto` |
| `Rechazada` | cualquiera | 0 | `Rechazada` | `alto` |
| `Cancelada` | cualquiera | 0 | `Cancelada` | `alto` |
| otro valor | cualquiera | 0 | el `estado` recibido | `info` |

- [ ] **Paso 1: escribir la prueba que falla** en `avance.test.js` (CommonJS, `node:test` y `node:assert/strict`, `require('../../../SistemaSolicitudesWeb/wwwroot/js/Solicitante/avance.js')`). Una prueba por fila de la tabla, con estas aserciones como mínimo: `PorAprobar` da `actual 1` y `tono 'espera'`; `Aceptada` con `EnProceso` da `actual 3` y texto `En reparación`; `Aceptada` con `Cerrada` da `actual 4` y `tono 'ok'`; `Rechazada` y `Cancelada` dan `actual 0` y `tono 'alto'` aunque `estadoOrden` traiga `EnProceso`; `Aceptada` con `estadoOrden` nulo da `actual 2`; un estado `Raro` devuelve `texto 'Raro'` sin lanzar; `pasos` es 4 en todos.
- [ ] **Paso 2: correr y ver que falla.** Orden: `node --test SistemaSolicitudes.Tests/Web/Js`. Esperado: falla porque `avance.js` no existe.
- [ ] **Paso 3: implementar `calcular(estado, estadoOrden)` en `avance.js`.** Una tabla de textos por `estadoOrden` y un `switch` por `estado`; sin dependencias. Al final, `if (typeof window !== 'undefined') window.Avance = { calcular }; if (typeof module !== 'undefined') module.exports = { calcular };`.
- [ ] **Paso 4: correr y ver que pasa.** Misma orden. Esperado: todas pasan.
- [ ] **Paso 5: commit.** `git add SistemaSolicitudesWeb/wwwroot/js/Solicitante/avance.js SistemaSolicitudes.Tests/Web/Js/avance.test.js` y `git commit -m "Avance de la solicitud calculado con su estado y el de su orden"`.

---

### Tarea 2: Habilitar el rol y "Mis solicitudes"

**Archivos:**
- Crear: `SistemaSolicitudesWeb\Controllers\Solicitante\SolicitanteController.cs`
- Crear: `SistemaSolicitudesWeb\Views\Solicitante\_ViewStart.cshtml` (igual al de `Views\Cuenta`)
- Crear: `SistemaSolicitudesWeb\Views\Solicitante\MisSolicitudes.cshtml`
- Crear: `SistemaSolicitudesWeb\wwwroot\js\Solicitante\MisSolicitudes.js`
- Crear: `SistemaSolicitudesWeb\wwwroot\css\Solicitante\Solicitante.css`
- Modificar: `SistemaSolicitudesWeb\Constantes\Roles.cs` (`Destinos`)
- Modificar: `SistemaSolicitudesWeb\Services\Menu\MenuPorRol.cs`
- Probar: `SistemaSolicitudes.Tests\Web\MenuPorRolTests.cs`, `SistemaSolicitudes.Tests\Web\IntegracionWebTests.cs`

**Interfaces:**
- Consume: `ControladorPantalla.VistaPantalla(string? nombreVista = null, object? modelo = null)`; `Roles.Solicitante`; `apiClient.get(url, parametros)` (devuelve el JSON ya leído); `window.Avance.calcular` de la tarea 1.
- Produce: `SolicitanteController.MisSolicitudes()` (GET, `IActionResult`); en `Roles.Destinos`, `[Solicitante] = ("MisSolicitudes", "Solicitante")`; en `MenuPorRol`, las opciones `Mis solicitudes` (`bi-card-list`, `Solicitante`, `MisSolicitudes`) y `Nueva solicitud` (`bi-plus-circle`, `Solicitante`, `NuevaSolicitud`) delante de `Cambiar contraseña`, sin buscador. La acción `NuevaSolicitud` la crea la tarea 3, pero el menú y su prueba de "acción inexistente" la exigen: **en esta tarea solo se declara la opción `Mis solicitudes`**, y la tarea 3 agrega la otra.

- [ ] **Paso 1: pruebas que fallan.**
  - En `MenuPorRolTests`: `SolicitanteVeMisSolicitudesYCambiarContrasenaSinBuscador` (textos `["Mis solicitudes", "Cambiar contraseña"]`, `Buscador` falso). Ya existe la prueba que revisa que ninguna opción apunte a una acción inexistente: debe seguir pasando.
  - En `IntegracionWebTests`, generalizar `SesionTemporalFiltro` para recibir rol y bandera de contraseña temporal (hoy fija `SUPER_ADMIN` y temporal), sin cambiar el comportamiento de las pruebas actuales. Pruebas nuevas: `UnSolicitanteAbreMisSolicitudes` (GET `/Solicitante/MisSolicitudes` da 200, el HTML contiene el `<caption>` de la tabla y no contiene `Admin/Solicitudes`) y `UnSolicitanteNoEntraAAdmin` (GET `/Admin/Solicitudes` no da 200: la Web redirige a `/Login/Index`, por `AccessDeniedPath` de `Program.cs`).
  - Una prueba en `SistemaSolicitudes.Tests\Web` que revise por reflexión que `SolicitanteController` tiene `[Authorize(Roles = Roles.Solicitante)]` y hereda de `ControladorPantalla`, y que `Roles.TienePantalla(Roles.Solicitante)` es verdadero.
- [ ] **Paso 2: correr y ver que fallan.** `dotnet test SistemaSolicitudes.Tests --filter "FullyQualifiedName~Web"`. Esperado: fallan las nuevas.
- [ ] **Paso 3: implementar el controlador, el destino del rol y la opción de menú.** El controlador solo devuelve `VistaPantalla()`.
- [ ] **Paso 4: la vista `MisSolicitudes.cshtml` y su JavaScript.** Antes de escribir: consultar `modern-web-guidance` (`responsive-table` ya recuperada; buscar también `filter chips` o `tabs` si hace falta) y Context7 para Bootstrap 5 (modal y paginación) si se usa algo que `Views\Admin\Solicitudes.cshtml` no use ya. Contenido:
  - Encabezado "Mis solicitudes" con botón "Nueva solicitud" (enlace a `Solicitante/NuevaSolicitud` solo cuando la tarea 3 exista; hasta entonces, sin botón).
  - Filtros por estado como botones (`Todas`, `PorAprobar`, `Pendiente`, `Aceptada`, `Rechazada`, `Cancelada`), con `aria-pressed`, y selector de orden `recientes` o `antiguas`.
  - Tabla semántica con `<caption>`, contenedor `role="region"` con `tabindex="0"` y apilado con `@container (width < 600px)` y etiquetas por `::before`. Columnas: Folio, Servicio (`tipoServicio` o "Por definir"), Descripción, Fecha, Estado con la barra de avance de `Avance.calcular`. Datos de `GET /Proxy/Solicitudes?pagina=&tamanoPagina=10&estado=&orden=`; respuesta `{ pagina, tamanoPagina, total, datos[] }` con `folio`, `tipoServicio`, `descripcion`, `fecha`, `estado`, `estadoOrden`.
  - Paginación anterior/siguiente con texto "Mostrando X de N".
  - Detalle en modal de Bootstrap con `GET /Proxy/Solicitudes/{folio}`: estado, fecha, edificio y lugar, descripción, interno/externo, motivo de rechazo si lo hay y, si existe `orden`, técnico, estado y `diasEstimados`.
  - Todo texto que viene de la API se pone con `textContent`; sin `innerHTML` con datos. Errores de la API con su `mensaje`; estado vacío "Aún no tienes solicitudes".
  - Estilos en `Solicitante.css` (tonos del avance, apilado, controles de 40 px), enlazado desde la vista con `<link>` como hace `Solicitudes.cshtml`.
- [ ] **Paso 5: correr y ver que pasan.** `dotnet test SistemaSolicitudes.Tests --filter "FullyQualifiedName~Web"` y `node --test SistemaSolicitudes.Tests/Web/Js`. Esperado: todo en verde.
- [ ] **Paso 6: commit.** Agregar solo los archivos de esta tarea. `git commit -m "Pantalla Mis solicitudes del solicitante y habilitación del rol"`.

---

### Tarea 3: "Nueva solicitud"

**Archivos:**
- Crear: `SistemaSolicitudesWeb\Views\Solicitante\NuevaSolicitud.cshtml`
- Crear: `SistemaSolicitudesWeb\wwwroot\js\Solicitante\NuevaSolicitud.js`
- Modificar: `SistemaSolicitudesWeb\Controllers\Solicitante\SolicitanteController.cs` (acción `NuevaSolicitud`)
- Modificar: `SistemaSolicitudesWeb\Services\Menu\MenuPorRol.cs` (opción `Nueva solicitud`)
- Modificar: `SistemaSolicitudesWeb\Views\Solicitante\MisSolicitudes.cshtml` (botón "Nueva solicitud" y aviso con el folio)
- Modificar: `SistemaSolicitudesWeb\wwwroot\css\Solicitante\Solicitante.css`
- Probar: `SistemaSolicitudes.Tests\Web\MenuPorRolTests.cs`, `SistemaSolicitudes.Tests\Web\IntegracionWebTests.cs`

**Interfaces:**
- Consume: `apiClient.get('/Proxy/Catalogos/Edificios')` devuelve `[{ id, nombre }]`; `apiClient.post('/Proxy/Solicitudes', { edificioId, lugarFalla, descripcion, ejecucion })` devuelve `{ folio }` (el error lanza `Error` con `message` de la API); límites de la API: `lugarFalla` hasta 100, `descripcion` hasta 500, `ejecucion` `"Interno"` o `"Externo"`.
- Produce: `SolicitanteController.NuevaSolicitud()` (GET); al crear, el navegador va a `/Solicitante/MisSolicitudes?creada={folio}` y esa pantalla muestra "Solicitud {folio} enviada".

- [ ] **Paso 1: pruebas que fallan.** En `MenuPorRolTests`, ajustar `SolicitanteVeMisSolicitudesYCambiarContrasenaSinBuscador` a `["Mis solicitudes", "Nueva solicitud", "Cambiar contraseña"]`. En `IntegracionWebTests`, `UnSolicitanteAbreNuevaSolicitud` (200, contiene los campos `edificio`, `lugarFalla`, `descripcion`, y las opciones `Interno` y `Externo`, con `maxlength="100"` y `maxlength="500"`).
- [ ] **Paso 2: correr y ver que fallan.** `dotnet test SistemaSolicitudes.Tests --filter "FullyQualifiedName~Web"`.
- [ ] **Paso 3: implementar la acción, la opción de menú y el botón en "Mis solicitudes".**
- [ ] **Paso 4: la vista y su JavaScript.** Antes: consultar `modern-web-guidance` (`validate-input-after-interaction`, y `forms` y `form-factor-adaptation` si hace falta) y Context7 para HTML/Bootstrap de formularios. Contenido: edificio (select cargado de `Catalogos/Edificios` con estado "Cargando..." y error si falla), lugar, descripción con contador, Interno/Externo en botones de opción (`required`), validación nativa con `:user-invalid` y texto de error visible enlazado con `aria-describedby`, botón "Enviar" que se deshabilita mientras envía, mensaje de la API en un `role="alert"` cuando falla, y panel "Qué pasa después" con los 4 pasos del spec (revisa el jefe de área; la atiende mantenimiento; se autoriza el gasto si hace falta; el jefe ejecutor la cierra). Una columna en teléfono, dos en escritorio. Todo texto de la API con `textContent`.
- [ ] **Paso 5: correr y ver que pasan.** `dotnet test SistemaSolicitudes.Tests --filter "FullyQualifiedName~Web"`. Esperado: verde.
- [ ] **Paso 6: commit.** `git commit -m "Pantalla Nueva solicitud del solicitante"` (solo archivos de la tarea).

---

### Tarea 4: Verificación completa y memoria

**Archivos:**
- Modificar: memoria de la sesión (`estado-sesion-2026-11-18.md` y `MEMORY.md`), si David lo pide ("guarda todo").

- [ ] **Paso 1: suite completa.** `dotnet test` en la raíz. Esperado: todo en verde (eran 1398 más las nuevas). Si algo falla, decirlo con la salida; no declarar listo.
- [ ] **Paso 2: `node --test SistemaSolicitudes.Tests/Web/Js`.** Esperado: en verde.
- [ ] **Paso 3: prueba a mano con la API local.** Crear (o usar) un usuario `SOLICITANTE` de prueba con contraseña normal (por `api/Usuarios` con un `SUPER_ADMIN`, o `Scripts\DatosPrueba.sql`). Levantar API y Web. Comprobar: login y llegada a "Mis solicitudes"; crear una solicitud y ver su folio; verla en la lista con avance "Esperando visto bueno" o "Esperando a mantenimiento"; abrir su detalle; ver una rechazada con su motivo; error del límite de solicitudes abiertas visible; a 360, 768 y 1280 px sin scroll horizontal y con controles de 40 px (herramientas del navegador).
- [ ] **Paso 4: revisor.** Pedir una revisión del diff de las tres tareas con foco en el "Foco de revisión" y corregir lo que salga.
- [ ] **Paso 5: informar a David** qué quedó verificado (pruebas) y qué solo a mano, y qué se consultó en Context7 y `modern-web-guidance`.
