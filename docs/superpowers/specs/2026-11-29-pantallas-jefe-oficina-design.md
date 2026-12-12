# Pantallas del jefe de oficina: diseño corto

Fecha: 2026-11-29. Tercer tramo de las pantallas por rol (orden: solicitante, jefe de área, jefe de oficina y técnico, luego subdirector, finanzas y jefe ejecutor, al final `SUPER_ADMIN`). Alcance: solo `JEFE_OFICINA`. David aprobó este diseño el 2026-11-29. La API necesaria ya está hecha (`docs\superpowers\specs\2026-11-29-api-jefe-oficina-design.md`).

## Intención

El jefe de oficina recibe las órdenes internas que mantenimiento genera sin técnico (`PorAsignar`) y decide quién las atiende; también puede cambiar el técnico de una orden `Asignada` que aún no empieza. Para decidir necesita ver de qué trata la orden y cuánto trabajo tiene cada técnico. Además ve su equipo y las órdenes cerradas. Se toman del canvas "Pantallas por rol" las pantallas "Jefe de oficina: Asignar técnico", "Mi equipo" y "Terminadas", ajustadas a lo que la API permite. La Web es multidispositivo.

## Metas

1. `JEFE_OFICINA` entra por el login y llega a "Asignar técnico".
2. **Asignar técnico** (`/JefeOficina/AsignarTecnico`): lista de órdenes internas con filtros "Por asignar" (`estado=PorAsignar`, el predeterminado) y "Asignadas" (`estado=Asignada`, para cambiar de técnico), de la más antigua a la más reciente; al elegir una se ve su detalle (`GET api/Ordenes/{n}`: folio, trabajo a realizar, tipo de servicio, tipo de mantenimiento, prioridad, lugar, quién pidió, descripción de la solicitud) y la lista de técnicos con su carga (`GET api/Ordenes/CargaTecnicos`), de menos a más órdenes abiertas, con la etiqueta "Menos carga" en el primero. Se elige uno (si la orden ya tiene técnico, ese viene marcado) y "Asignar" manda `PUT api/Ordenes/{n}/Tecnico` con `{ tecnicoId }`.
3. **Mi equipo** (`/JefeOficina/MiEquipo`): tabla de los técnicos activos con sus órdenes abiertas (barra relativa al que más tiene, más el número).
4. **Terminadas** (`/JefeOficina/Terminadas`): tabla paginada de las órdenes cerradas (`estado=Cerrada`, más recientes primero) con detalle en un modal.
5. Menú del rol: Asignar técnico, Mi equipo, Terminadas, Cambiar contraseña, Cerrar sesión. Sin buscador.
6. Sin scroll horizontal a 360, 768 y 1280 px; controles táctiles de 40 px como mínimo (44 con puntero grueso).

## No metas

- Fecha de visita (la API no la recibe), herramientas prestadas por técnico (su rol no ve inventario), "Agregar técnico" (solo el administrador), conformidad firmada (cierra el jefe ejecutor) y "Descargar lista" (los reportes no son de su rol).
- Saber a qué "oficina" pertenece cada técnico u orden: la API no lo modela; el jefe de oficina ve todas las órdenes y todos los técnicos activos.
- Asignar a órdenes externas: la API responde que no llevan técnico; no se ofrecen.
- Descargar el PDF de la orden, un filtro de 30 días en Terminadas y buscador.
- Tocar `AdminController`, las pantallas del solicitante o las del jefe de área.

## Antimetas

- Asignar sin querer: "Asignar" exige elegir un técnico y un doble clic manda una sola petición.
- Mostrar una orden como asignada cuando la API la rechazó: se muestra el mensaje de la API; si la orden ya se movió (404 o 409) se recarga la lista.
- Que el texto de la API (nombres, trabajo a realizar, descripción) se interprete como HTML.
- Que algo no se pueda usar en teléfono o con teclado.

## Restricciones

- Todo pasa por el proxy `/Proxy/{ruta}` (`Ordenes` ya está permitido); el controlador del rol solo devuelve vistas. `Roles.Destinos[JefeOficina] = ("AsignarTecnico", "JefeOficina")`.
- Las reglas del proyecto para las vistas (memoria `pantallas-web-por-rol`): todo texto de la API con `textContent`; ningún script de vista usa `bootstrap` al cargar; sin `disabled` en botones que pueden tener el foco (se usa `aria-disabled`); foco devuelto a un lugar vivo tras cada acción; errores de carga con "Reintentar" (`AvisoError`); paginador con `aria-disabled`; un controlador de petición por selección para ignorar respuestas viejas.
- Se reutilizan `js\Solicitante\{aviso,paginacion,avance}.js`, `js\JefeArea\resolucion.js` (`unaALaVez`, `siguienteFolio`, `debeRecargar`), `css\Solicitante\Solicitante.css` y `css\JefeArea\JefeArea.css` (lista y detalle `JA-*`).
- Navegador mínimo: Chrome o Edge 120.

## Opciones

- **A. Vistas nuevas del jefe de oficina sobre el proxy** (elegida; la dirección de todos los roles).
- **B. Reutilizar las vistas de `Admin`:** atadas a `SUPER_ADMIN`. No conviene.

## Diseño

Rutas dentro de `SistemaSolicitudesWeb\`.

- `Controllers\JefeOficina\JefeOficinaController.cs`: hereda de `ControladorPantalla`, `[Authorize(Roles = Roles.JefeOficina)]`, acciones `AsignarTecnico`, `MiEquipo` y `Terminadas`.
- `Views\JefeOficina\` (`_ViewStart.cshtml`, `AsignarTecnico.cshtml`, `MiEquipo.cshtml`, `Terminadas.cshtml`), `wwwroot\js\JefeOficina\{asignacion,AsignarTecnico,MiEquipo,Terminadas}.js` y `wwwroot\css\JefeOficina\JefeOficina.css`.
- `asignacion.js` (lógica pura, probada con `node:test`): `esExterna`, `ordenarPorCarga`, `idsConMenosCarga`, `porcentajeDeCarga`, `textoAsignada`.
- "Asignar técnico": las órdenes externas (con `proveedorExterno`) se descartan de la lista en el navegador; la página es de 50 (el máximo de la API). Lista y detalle como "Por aprobar" (lado a lado en ancho, alternan en teléfono con "Volver a la lista"). Los técnicos van como grupo de botones de opción con `required` y el error con `:user-invalid`. Tras asignar una orden `PorAsignar` sale de la lista, se anuncia "Orden N asignada a X." y se elige la siguiente; en "Asignadas" se queda con el técnico nuevo. La carga se vuelve a pedir tras cada asignación.
- Usuario de prueba para el navegador: `Scripts\DatosPruebaJefeOficina.sql` (usuario `JEFE_OFICINA` con contraseña de prueba); las órdenes de prueba se crean con la API real (aceptar una solicitud y generar una orden interna sin técnico).

## Verificación

- Pruebas: menú del rol, `Roles.Destinos`, el controlador exige solo ese rol, integración con la Web en memoria (el jefe de oficina abre sus tres pantallas y no las de `Admin`, solicitante ni jefe de área; los demás roles no abren las suyas), lógica pura de JavaScript y las vigilancias `sinInnerHTML` y `sinBootstrapAlCargar` extendidas a `js\JefeOficina`.
- A mano en el navegador con la API local: asignar a una orden por asignar, cambiar el técnico de una asignada, asignar sin elegir (sin petición), doble clic (una petición), una orden movida por otro (mensaje y recarga), "Mi equipo", "Terminadas" con detalle, y 360, 768 y 1280 px con capturas. Después, el revisor habitual.

## Llamadas que hizo Claude (David puede corregirlas)

- Dos filtros en Asignar técnico ("Por asignar" y "Asignadas") en vez de una sola lista mezclada.
- "Menos carga" en el técnico con menos órdenes abiertas, sin etiqueta de "Saturado" (no hay un umbral definido).
- Las órdenes externas se descartan en el navegador y la lista toma las primeras 50 (si hay más, no se ven hasta que se asignen las primeras).
- Terminadas sin límite de 30 días ni descarga.
- Reutilizar `resolucion.js` y el CSS del jefe de área desde sus carpetas.

## Para el constructor

Decide él: tamaño de la página de Terminadas, textos de los avisos, estilos de las tarjetas de técnico y los nombres internos de los archivos.
