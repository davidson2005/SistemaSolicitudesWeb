# Pantallas del técnico, tramo 2 "Mis herramientas" y "Terminadas": diseño corto

Fecha: 2026-12-01. Cierra el rol `TECNICO` (el tramo 1 "Mis órdenes" quedó en `a10119b`). Alcance: dos pantallas nuevas en un solo plan, "Terminadas" primero y "Mis herramientas" después. David eligió el 2026-12-01 la opción A (seguimiento más botón de pedir) y confirmó que en la práctica el técnico pide al Encargado y la entrega y la recepción son en persona. Pendiente: su aprobación de este diseño. No hace falta cambiar la API.

## Intención

El técnico ve desde el teléfono qué herramientas ha pedido y tiene prestadas, pide las que necesita para una de sus órdenes abiertas y revisa sus órdenes ya cerradas. Se toma del canvas "Pantallas por rol" (`MisHerramientas.dc.html`, `TerminadasTecnico.dc.html`) lo que la API permite.

## Metas

1. **Terminadas** (`/Tecnico/Terminadas`): sus órdenes cerradas (`GET api/Ordenes?estado=Cerrada&orden=recientes`, paginadas de 10; la API ya solo devuelve las suyas), con el detalle en solo lectura (servicio, trabajo a realizar, trabajo realizado, quién pidió, lugar, fechas). Es la misma pantalla que "Terminadas" del jefe de oficina.
2. **Mis herramientas** (`/Tecnico/MisHerramientas`): lista de sus préstamos (`GET api/Prestamos`, la API ya solo devuelve los suyos, de más reciente a más antiguo, paginados de 10) con el estado en palabras:
   - Solicitada: "Pedida, esperando al almacén".
   - Prestada: "En uso".
   - Devuelta: "Devuelta".
   - Rechazada: "Rechazada" y el motivo del Encargado (`observaciones`).
   - Perdida y Cobrada: con el monto cobrado cuando existe.
   Cada fila muestra herramienta, cantidad, orden, fecha y estado. Un filtro por estado (`estado=` de la API).
3. **Pedir herramienta** (botón en la cabecera, abre un modal): orden (de sus órdenes en Asignada, En diagnóstico, En proceso o En pausa), herramienta (solo las `Activa` con piezas disponibles, con el número de disponibles a la vista) y cantidad (entera, de 1 hasta las disponibles). Envía `POST api/Prestamos {numControl, codHerramientas, cantidad}`. Tras el éxito: aviso "Petición enviada. El Encargado la entregará", la lista se recarga y el foco vuelve al botón.
4. Menú del técnico: Mis órdenes, Mis herramientas, Terminadas, Cambiar contraseña, Cerrar sesión. Sin buscador.
5. Sin scroll horizontal a 360, 768 y 1280 px; controles táctiles de 40 px como mínimo (44 con puntero grueso).

## No metas

- Devolver, rechazar, marcar perdida o cobrar: son del Encargado o el administrador (la API los reserva). El técnico solo ve el estado.
- Cancelar una petición propia (la API no lo tiene), la condición al recibir la herramienta, la firma de conformidad del solicitante, "Terminadas en el mes" y "Tiempo promedio" (no hay endpoint), buscador.
- Cambios en la API o en las pantallas de otros roles, salvo el subtítulo de la vista compartida de "Terminadas".

## Antimetas

- Mandar una petición dos veces (doble clic, Enter repetido) o con datos inválidos.
- Perder lo elegido en el modal por un error de red o un 409: el formulario conserva sus campos hasta que la acción salga bien.
- Que el texto de la API (herramienta, motivo, nombres) se interprete como HTML.
- Pedir sobre una orden que ya no admite herramientas o una herramienta sin piezas: se revisa en el navegador y la API vuelve a validar (su mensaje se muestra tal cual y se recargan las listas).
- Que algo no se pueda usar en teléfono o con teclado.

## Restricciones

- Todo pasa por el proxy `/Proxy/{ruta}` (`Ordenes`, `Prestamos` y `Herramientas` ya están en `RutaProxy.cs`); el controlador solo devuelve vistas.
- Reglas del proyecto para las vistas (memoria `pantallas-web-por-rol`): texto de la API con `textContent`; ningún script de vista usa `bootstrap` al cargar; sin `disabled` en botones que pueden tener el foco (`aria-disabled`); dentro de `unaALaVez` solo se espera la petición de la acción y las recargas van sin `await`; tras 404/409 se recargan listas; foco a un lugar vivo; errores de carga con "Reintentar" (`AvisoError`).
- Navegador mínimo: Chrome o Edge actuales.

## Opciones

- **A. Seguimiento más pedir** (elegida): la lista de préstamos y un modal para pedir. El Encargado ya tiene preparado lo que el técnico recogerá.
- **B. Solo seguimiento**: sin el botón de pedir; el Encargado registra el préstamo directo. Descartada: la API ya deja pedir al técnico y sin el botón no podría hacerlo desde el teléfono.
- Para "Terminadas": reutilizar la pantalla del jefe de oficina (elegida) o copiarla. Copiarla duplica unas 240 líneas que cambiarían juntas.

## Diseño

Rutas dentro de `SistemaSolicitudesWeb\`.

- `Controllers\Tecnico\TecnicoController.cs`: acciones `MisHerramientas` (`VistaPantalla()`) y `Terminadas` (pone `ViewData["Subtitulo"]` y devuelve `VistaPantalla("~/Views/JefeOficina/Terminadas.cshtml")`, el mismo patrón que `JefeAreaController.NuevaSolicitud`).
- `Views\JefeOficina\Terminadas.cshtml`: el subtítulo sale de `ViewData["Subtitulo"]` con el actual como valor por defecto. El JS (`js\JefeOficina\Terminadas.js`) no cambia.
- `Views\Tecnico\MisHerramientas.cshtml`, `wwwroot\js\Tecnico\herramientas.js` (lógica pura probada con `node:test`: texto de estado y nota, filtro, opciones de orden y herramienta, validación y cuerpo del pedido) y `wwwroot\js\Tecnico\MisHerramientas.js` (lista, filtro, paginador, modal). Se reutilizan `js\Solicitante\{aviso,paginacion}.js`, `js\JefeArea\resolucion.js` (`unaALaVez`), `css\Solicitante\Solicitante.css` y `css\Tecnico\Tecnico.css`.
- `Services\Menu\MenuPorRol.cs`: las dos opciones nuevas del técnico (la acción existe antes que la opción).

## Verificación

- Pruebas: menú del rol, el controlador sigue exigiendo solo `TECNICO`, integración con la Web en memoria (el técnico abre las dos pantallas y los demás roles no abren `MisHerramientas`), lógica pura de JavaScript y las vigilancias `sinInnerHTML` y `sinBootstrapAlCargar` (ya incluyen `js\Tecnico`).
- A mano en el navegador con la API local: un préstamo en cada estado (el Encargado entrega, rechaza o devuelve con `encargado@sistemas.edu.mx`), pedir con éxito, con orden sin herramientas (409) y con más piezas de las disponibles (sin petición), doble clic (una petición), el filtro, la paginación; "Terminadas" con y sin órdenes; 360, 768 y 1280 px con capturas. Después, el revisor habitual.

## Llamadas que hizo Claude (David puede corregirlas)

- Filtro por estado en la lista de préstamos y páginas de 10.
- "Terminadas" conserva la columna "Técnico" de la pantalla compartida (es la propia persona; no se cambia el JS).
- Las herramientas se ofrecen solo si están `Activa` y con piezas disponibles.

## Para el constructor

Decide él: textos de los avisos, estilos de las filas y del modal, y los nombres internos de los archivos.
