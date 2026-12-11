# Pantallas del subdirector administrativo (rol `SUBDIR_ADMIN`)

Fecha: 2026-12-10. Opciones elegidas por David el mismo día ("lo que recomendaste"): dos pantallas y botones con recorrido completo que terminan en "pendiente de conectar".

## Intención

El subdirector es el segundo de tres pasos para autorizar un gasto. Revisa lo que el técnico encontró y decide si el gasto sigue a Finanzas o se detiene. Hoy no tiene pantalla: la Web rechaza su inicio de sesión porque el rol no está en `Roles.Destinos`. David quiere primero **todas las vistas que faltan, con menú y datos de ejemplo, sin conectar a la API**, y conectarlas después. Este documento cubre solo al subdirector; Finanzas, el jefe ejecutor y `SUPER_ADMIN` vienen después, en ese orden.

## Lo que hace la API (no se toca en este trabajo)

- **Orden de la cadena:** jefe ejecutor (`PorValidar`) → **subdirector (`PorVoBo`)** → Finanzas (`PorPresupuesto`) → `Autorizada`, y la orden pasa sola a `EnProceso`. Una orden **externa** nace en `PorVoBo`: no pasa por el jefe ejecutor y no tiene dictamen (`AutorizacionService`, `OrdenesVisibles`).
- **Qué ve** (`SistemaSolicitudesApplication\Ordenes\OrdenesVisibles.cs`): las órdenes en `PorVoBo` y las que tienen alguna decisión en el paso `PorVoBo`, sea de quien sea (también de `SUPER_ADMIN`).
- **Lecturas:** `GET api/Ordenes` (`OrdenListaDto`), `GET api/Ordenes/{n}` (`OrdenDetalleDto`), `GET api/Ordenes/{n}/Dictamen` (`DictamenDto` con `fotos`), `GET api/Ordenes/{n}/Dictamen/Fotos/{id}`, `GET api/Ordenes/{n}/Autorizacion` (`AutorizacionDto`: `autorizacion`, `partida`, `montoAutorizado`, `costoEstimado`, `cotizacion`, `decisiones[]` con `paso`, `resolucion` [`Aprobada`, `Rechazada`, `Reabierta`, `Cancelada`], `usuario`, `fecha`, `motivo`) y `GET .../Autorizacion/Cotizacion`.
- **Acciones:** `PUT api/Ordenes/{n}/Autorizacion/VistoBueno` (sin cuerpo; `PorVoBo` → `PorPresupuesto`) y `PUT .../Autorizacion/Rechazar` con `{ motivo }` de 1 a 500 caracteres (`DecisionAutorizacion.MaximoMotivo`). Las dos solo funcionan con la orden en `EnDiagnostico` o `Asignada` y en `PorVoBo`; si no, 409. Un rechazo es definitivo para el subdirector: después, el jefe ejecutor reabre la orden (vuelve a `PorValidar` si es interna, a `PorVoBo` si es externa) o la cancela.
- **No existe en su paso:** cotización, partida ni monto autorizado (los pone Finanzas después). El único monto es `costoEstimado` del dictamen, y solo en las internas. La prioridad es `Normal` o `Urgente`. No hay "impacto", buscador ni "devolver".

## Metas

1. Habilitar el rol en la Web con la receta de siempre: `Roles.Destinos[SubdirAdmin] = ("PorVistoBueno", "Subdirector")`, opciones en `MenuPorRol`, `Controllers\Subdirector\SubdirectorController.cs` con `[Authorize(Roles = Roles.SubdirAdmin)]` que hereda de `ControladorPantalla`, `Views\Subdirector\_ViewStart.cshtml`.
2. Menú: **Por dar visto bueno** (`bi-inbox`), **Historial** (`bi-clock-history`) y Cambiar contraseña. Sin buscador.
3. Pantalla **Por dar visto bueno** (`/Subdirector/PorVistoBueno`): lista y detalle lado a lado si hay espacio y alternados si no, con las clases `JA-*` del jefe de área (`JefeArea.css`).
4. Pantalla **Historial** (`/Subdirector/Historial`): tabla responsiva con filtros y detalle en modal, como el historial del jefe de área.
5. Datos de ejemplo con la forma exacta del JSON de la API y cada lugar donde irá una llamada marcado con un comentario `// CONECTAR: <MÉTODO> <ruta>`, que se busca con `grep "CONECTAR:"`.
6. Franja fija arriba de cada pantalla (David, 2026-12-10, opción A): "Datos de ejemplo: esta pantalla todavía no está conectada al sistema." (`role=note`, texto y color, no solo color). Se quita al conectar; marcada con `CONECTAR:`. Las pruebas de integración comprueban que esté.
   **Cambio del 2026-12-11** (David pidió arreglar que la franja fuera distinta a la del SUPER_ADMIN): ahora va debajo del encabezado, con el texto "Vista de muestra: los cambios no se guardan. Los datos son de ejemplo y vuelven a como estaban al recargar la página o al salir de esta pantalla." y el mismo aspecto (`alert-warning` con ícono), igual que en las pantallas del SUPER_ADMIN; vale también para Finanzas y el jefe ejecutor (`Views\*\_FranjaEjemplo.cshtml`).
7. Se ve bien a 360, 768 y 1280 px en Chrome y Edge actuales.
8. Script `Scripts\DatosPruebaSubdirector.sql` para el usuario de prueba.

## Fuera

- Llamadas reales a la API y cambios en la API (los huecos se anotan abajo para cuando se conecte).
- Tarjetas de totales ("Total por autorizar", "Autorizado este mes"): necesitarían el costo de cada orden en la lista, que hoy no viene.
- Buscador, prioridad Alta/Media/Baja, "impacto" y una tercera pantalla de rechazadas (todo del canvas).

## Enfoques considerados

**Pantallas**
1. **Dos pantallas, como el jefe de área (elegido).** Reusa el maestro-detalle y la tabla del historial que ya funcionan a 360 px, y un subdirector ve el mismo patrón que los demás roles.
2. Tres pantallas como el canvas (pendientes, autorizadas y rechazadas). Divide en dos lo que es un filtro, y "Autorizadas" confunde: su visto bueno no autoriza el gasto; lo autoriza Finanzas.

**Botones sin conectar**
1. **Recorrido completo y aviso "pendiente de conectar" sin cambiar los datos (elegido).** Se prueba todo lo que verá la persona (confirmación, motivo, foco y doble clic) y no queda lógica de simulación que tirar.
2. Simular en memoria que la orden pasa al historial: se ve más real, pero es código que se borra al conectar y puede esconder diferencias con la API.

## Pantalla "Por dar visto bueno"

**Encabezado:** "Por dar visto bueno" y "Lo que el técnico encontró y cuánto costaría. Con tu visto bueno el gasto pasa a Finanzas." A la derecha, el resumen en una región `role=status` ("3 órdenes esperan tu visto bueno" o "No hay órdenes esperando tu visto bueno.").

**Lista** (un botón por orden, `aria-current` en la elegida). Solo campos de `OrdenListaDto`:
- Orden `numControl`, con la etiqueta **Urgente** si `prioridad === 'Urgente'` (texto y color, no solo color).
- `tipoServicio`.
- "Interna · técnico" o "Externa · `proveedorExterno`": es externa si `proveedorExterno` no es nulo.
- Fecha de la orden (`fechaRealizacion`, en formato `es-MX`).
- Orden: urgentes primero y después de la más antigua a la más reciente (en ejemplo se ordena en el cliente; ver huecos).

**Detalle**, en este orden:
1. Título "Orden N" (con `tabindex=-1`, recibe el foco al abrir) y la etiqueta Urgente si aplica.
2. **La solicitud** (`OrdenDetalleDto`): folio, quién pidió, área, edificio y lugar, qué falla (`descripcionSolicitud`), tipo de servicio y trabajo a realizar.
3. **Dictamen del técnico** (`DictamenDto`, solo internas): técnico y fecha, diagnóstico, costo estimado en pesos, refacciones, días estimados y de 1 a 6 fotos. En los datos de ejemplo las fotos son recuadros con el ícono `bi-image` y "Foto N"; al conectar se reemplazan por miniaturas enlazadas como las del técnico (`Tecnico\MisOrdenes.js`, `pintarDictamen`). **Externas:** en lugar del dictamen, el texto "Trabajo externo con *proveedor*. No lleva dictamen: el monto lo fija Finanzas con la cotización."
4. **Decisiones anteriores** (`AutorizacionDto.decisiones`): lista corta con paso, resolución, quién, fecha y motivo. Así se ve la validación del jefe ejecutor y, en una orden reabierta, el rechazo anterior y la nota con que se reabrió. Si está vacía (externa nueva) no se muestra.
5. **Acciones.**

**Acciones y su geometría** (lección del doble clic, 2026-12-10):

```
Estado 1                    Estado 2 (pidió rechazar)
[Dar visto bueno] [Rechazar]   [Dar visto bueno]* [No rechazar]
                               Motivo del rechazo (obligatorio)
                               [textarea, 500 máx.]  0 de 500
                               [Sí, rechazar la orden]
* bloqueado (aria-disabled) mientras el rechazo está abierto
```

- "Rechazar" y "No rechazar" ocupan **la misma ranura** (`.Sol-Ranura`, la que no toca con `.Sol-Oculto`). Un doble clic sobre "Rechazar" abre el bloque y el segundo clic se ignora (ver "Cambios durante la ejecución"); nunca rechaza.
- "Sí, rechazar la orden" queda **debajo** del cuadro de texto, nunca en la posición de un botón anterior. Al terminar, el bloque se cierra y lo que queda bajo el puntero es espacio vacío o el final del detalle, nunca "Dar visto bueno".
- "Dar visto bueno" va directo, sin confirmar: solo avanza, igual que "Aprobar" del jefe de área. Un doble clic manda una sola acción (`Resolucion.unaALaVez`).
- El motivo valida al enviar y después de tocar el campo (`:user-invalid`), con el error enlazado por `aria-describedby`. Contador "N de 500 caracteres". Enter en el cuadro de texto hace un salto de línea, no envía.
- **Foco:** al abrir el rechazo va al cuadro de texto; con "No rechazar" vuelve a "Rechazar"; tras una acción va al aviso de resultado.

**Mientras no se conecte:** "Dar visto bueno" y "Sí, rechazar la orden" hacen todo el recorrido (guarda de una vez, validación y foco). En vez de llamar a la API muestran en la región de resultado: "Pendiente de conectar: aquí se daría el visto bueno a la orden N." / "…se rechazaría la orden N con tu motivo." El bloque de rechazo se cierra y se limpia, pero la lista y el detalle no cambian.

**Ya conectado** (se deja escrito en los comentarios `CONECTAR:`): al salir bien, la orden sale de la lista y el detalle **no salta a la siguiente**: queda "Elige una orden de la lista." con el aviso. Así un clic de más no le da el visto bueno a otra orden; es distinto del jefe de área, que salta a la siguiente. Un 404 o 409 muestra el mensaje de la API y recarga la lista y el detalle, con las reglas de `pantallas-web-por-rol` (bandera para no ciclar y acciones bloqueadas hasta que recargue el detalle).

## Pantalla "Historial"

**Encabezado:** "Historial" y "Las órdenes que pasaron por el visto bueno y en qué van. Las que esperan tu decisión están en Por dar visto bueno." El texto no dice "las tuyas" porque la API también muestra las que decidió `SUPER_ADMIN`.

**Filtros** (`.Sol-Filtro`, `aria-pressed`): Todas · Con visto bueno · Rechazadas. Orden: más recientes o menos recientes. Paginación de 10 (`paginacion.js`).

**Una fila por orden**, con la **última decisión tomada en el paso `PorVoBo`**. Una orden rechazada, reabierta y otra vez en `PorVoBo` aparece en las dos pantallas: aquí con "Espera otra vez el visto bueno".

| Columna | Origen |
|---|---|
| Orden | `numControl` |
| Servicio | `tipoServicio` |
| Decisión | `resolucion` de esa decisión: "Visto bueno" o "Rechazada" |
| Fecha | `fecha` de esa decisión |
| Quién | `usuario` de esa decisión |
| Dónde va | `autorizacion` y `estado` actuales (tabla siguiente) |

| `autorizacion` / `estado` | Texto |
|---|---|
| `PorPresupuesto` | En Finanzas |
| `Autorizada` | Gasto autorizado · *estado de la orden* (En proceso, Cerrada…) |
| `Rechazada` y estado distinto de `Cancelada` | Rechazada: espera al jefe ejecutor |
| `PorValidar` (interna reabierta) | Reabierta: la revisa el jefe ejecutor |
| `PorVoBo` | Espera otra vez el visto bueno |
| estado `Cancelada` | Orden cancelada |

Si la orden está `Cancelada`, "Orden cancelada" gana sobre cualquier valor de `autorizacion`. En el paso `PorVoBo` una decisión solo puede ser `Aprobada` o `Rechazada`: la reapertura y la cancelación se guardan con el paso `Rechazada`, así que "Decisión" no necesita más textos.

**Detalle en modal:** los datos de la solicitud, el dictamen (o el texto de externa), todas las decisiones y, si está `Autorizada`, la partida, el monto autorizado y el botón "Ver cotización" (en ejemplo, aviso "pendiente de conectar"; al conectar, enlace a `/Proxy/Ordenes/{n}/Autorizacion/Cotizacion` en otra pestaña, con `aria-label` que lo dice).

## Datos de ejemplo

Archivo `wwwroot\js\Subdirector\datosEjemplo.js` (`window.DatosEjemploSubdirector`), con los nombres de campo del JSON real (camelCase) y fechas ISO. Regla: **todo lo que se muestra viene de un campo que ya existe en un DTO o está en la lista de huecos**.

- **Pendientes (6):** interna normal; interna urgente; externa (sin dictamen ni decisiones); interna reabierta (rechazo anterior y nota de reapertura); una con textos largos (descripción y diagnóstico de 500 caracteres, nombre de proveedor largo); una con 6 fotos.
- **Historial (12, para ver la paginación):** en `PorPresupuesto`; `Autorizada` con partida, monto y cotización, una `EnProceso` y otra `Cerrada`; rechazada esperando al jefe ejecutor; rechazada y cancelada; reabierta interna (`PorValidar`); reabierta externa (otra vez `PorVoBo`, también aparece en pendientes); una decidida por `SUPER_ADMIN`.
- Al menos un texto con `<b>` para comprobar que todo se pinta con `textContent`.

## Huecos de la API para cuando se conecte

1. `GET api/Ordenes` no filtra ni devuelve la autorización: hace falta `autorizacion=PorVoBo` (o el campo en `OrdenListaDto`) para la lista de pendientes. Sin eso habría que pedir `.../Autorizacion` de cada orden.
2. El historial necesita, por orden, la última decisión del paso `PorVoBo` (resolución, fecha y usuario) y la autorización actual. Hoy son N llamadas a `.../Autorizacion`: conviene un endpoint o un filtro que lo traiga junto.
3. El orden "urgentes primero" no lo da la API (`orden` solo acepta `recientes` o `antiguas`).

## Lógica pura y pruebas

- `wwwroot\js\Subdirector\vistoBueno.js` (`window.VistoBueno`), sin DOM: `MAXIMO_MOTIVO = 500` (propio; **no** reusar `Resolucion.cuerpoRechazo`, que tiene 250), `cuerpoRechazo`, `textoResultado`, `textoPendientes`, `esExterna`, `ordenarPendientes`, `ultimaDecisionDelPaso(decisiones, 'PorVoBo')`, `textoDecision`, `textoDondeVa(autorizacion, estado)`, `filtrarHistorial`, `textoMoneda`. Pruebas en `SistemaSolicitudes.Tests\Web\Js\vistoBueno.test.js`.
- Se reusan `Resolucion.unaALaVez` (`JefeArea\resolucion.js`), `AvisoError` (`Solicitante\aviso.js`), `paginacion.js` y `Trabajo.textoEstado` (`Tecnico\trabajo.js`) para el estado de la orden.
- **xUnit:** en `MenuPorRolTests.cs`, el menú del subdirector y `TienePantalla` con un controlador que exige solo ese rol. En `IntegracionWebTests.cs`, las dos pantallas responden al subdirector, los demás roles van al login y los `<script>` van en orden. Se agrega a lo que ya tienen (cancelar solicitud quedó en `c4c702b`), sin reescribir. Las pruebas que hoy usan `SubdirAdmin` como "otro rol" siguen valiendo (no entra a las pantallas de los demás). `LoginServiceTests.UnRolSinPantallaNoInicia` usa `FINANZAS`: sigue igual.
- **Vigilancias de JavaScript:** agregar la carpeta `Subdirector` a `CARPETAS` de `sinInnerHTML.test.js` y `sinBootstrapAlCargar.test.js` y sus globales al entorno `vm`.

## Usuario de prueba

`Scripts\DatosPruebaSubdirector.sql`, idempotente y con el mismo estilo que `DatosPruebaJefeOficina.sql`: crea `subdirector@sistemas.edu.mx` con el rol `SUBDIR_ADMIN` (Id 7, sembrado por la migración `RolesYJerarquiaAreas`), `AreaId` nulo (la columna lo permite) y `DebeCambiarContrasena = 0`. La contraseña de prueba va en texto plano y la API la convierte a hash al arrancar. Se agrega la fila a `docs\usuarios-de-prueba.md` (sin rastrear; tiene las claves). **No se corre contra la base local hasta que David lo diga.** Para la verificación en el navegador hace falta, así que se le pregunta al aprobar este diseño.

## Verificación

- `dotnet build`, las pruebas de xUnit del menú y de integración, y `node --test SistemaSolicitudes.Tests/Web/Js`.
- En el navegador con el usuario de prueba, a 360, 768 y 1280 px (iframe fijo, como en `pantallas-web-por-rol`): lista y detalle alternados y lado a lado, sin desbordes con los textos largos, la externa y la reabierta, las 6 fotos, el modal del historial y la paginación. **Doble clic** sobre cada botón: "Dar visto bueno", "Rechazar", "No rechazar" y "Sí, rechazar la orden". Foco con teclado en todo el recorrido.
- Revisor final `fable` de solo lectura sobre todo el cambio; lo importante se arregla con su prueba y los menores se le preguntan a David.

## Para quien construye

Textos secundarios exactos, nombres de las clases CSS nuevas (prefijo `SD-`), el reparto entre `PorVistoBueno.js` e `Historial.js` y las guías de modern-web-guidance que se consulten (decir cuáles al terminar). Antes de escribir HTML, CSS y JS: Context7 (Bootstrap 5 y ASP.NET Core MVC) y modern-web-guidance. Sin commits hasta que David lo pida.

## Cambios durante la ejecución (2026-12-10, por confirmar con David)

- **Espera de 600 ms tras cada cambio** (`VistoBueno.enfriamiento`): en el navegador, abrir el motivo con el foco desplazó la página y el segundo clic de un doble clic cayó junto a "Sí, rechazar"; al cerrarse el bloque, "Dar visto bueno" podía quedar bajo el puntero. Los cuatro botones del detalle ignoran clics 600 ms tras abrir o cerrar el motivo, abrir una orden, volver a la lista o terminar una acción. Por eso un doble clic en "Rechazar" deja el bloque abierto (ya no "abre y cierra"). También ignora un Enter de teclado muy rápido en ese lapso.
- **Motivo sin `maxlength`:** el navegador cortaría en silencio un motivo pegado; el script valida vacío y más de 500 con el texto de la API.
- **Aviso de la cotización dentro del modal** (`detAviso`), no en la región de la página: con el modal abierto, lo de fuera no se anuncia.
- **Estado de la orden con `VistoBueno.textoEstadoOrden`** (los 8 estados), no con `Trabajo.textoEstado`, que es del técnico y no conoce Cerrada ni Cancelada.
- **Las acciones de la fuente no devuelven nada** (como `apiClient.put` con respuesta sin cuerpo); la pantalla decide con `fuente.conectado`.
