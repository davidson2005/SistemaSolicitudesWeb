# Pantallas del técnico, tramo 1 "Mis órdenes": diseño corto

Fecha: 2026-11-29. Cuarto rol de las pantallas (después del solicitante, el jefe de área y el jefe de oficina). Alcance de este tramo: solo `TECNICO` y solo "Mis órdenes", el trabajo completo de una orden. "Mis herramientas" y "Terminadas" son el tramo 2 (David aprobó la división el 2026-11-29). David aprobó este diseño el 2026-11-29. No hace falta cambiar la API.

## Intención

Un técnico recibe órdenes internas asignadas por el jefe de oficina (o el jefe ejecutor) y las lleva de principio a fin desde la Web: empieza el diagnóstico, emite el dictamen con fotos, ejecuta el trabajo (pausa y reanuda si hace falta) y lo termina declarando el trabajo realizado y el material del almacén que usó. Se toma del canvas "Pantallas por rol" la pantalla "Técnico: Mis órdenes", ajustada a lo que la API permite. La Web es multidispositivo: el técnico trabaja con teléfono en el sitio.

## Metas

1. `TECNICO` entra por el login y llega a "Mis órdenes" (`/Tecnico/MisOrdenes`).
2. Lista de sus órdenes abiertas (`GET api/Ordenes?estado=Asignada,EnDiagnostico,EnProceso,EnPausa,FinalizadaTecnico`, de la más antigua a la más reciente; la API ya solo devuelve las suyas) con el estado en palabras: Por empezar, En diagnóstico, En proceso, En pausa y Esperando el cierre. Al elegir una se ve su detalle (`GET api/Ordenes/{n}`: trabajo a realizar, servicio, tipo de mantenimiento, prioridad, lugar, quién pidió, qué reportó).
3. Lo que toca hacer según el estado, en el mismo detalle:
   - **Asignada:** "Empezar diagnóstico" (`PUT api/Ordenes/{n}/Diagnostico`).
   - **EnDiagnostico sin dictamen** (`GET api/Ordenes/{n}/Dictamen` responde 404): formulario del dictamen (`POST api/Ordenes/{n}/Dictamen`, multipart): descripción (obligatoria, máx. 1000); cómo se resuelve ("Lo reparo con lo que hay" o "Necesita compra o proveedor"); con compra, costo estimado (mayor a cero, máx. 2 decimales, con punto) y refacciones (máx. 500); días estimados (1 a 365); y de 1 a 6 fotos JPG o PNG de hasta 5 MB. Todo se revisa en el navegador antes de mandar y el mensaje dice qué falta.
   - **EnDiagnostico con dictamen:** el dictamen en solo lectura con sus fotos (`GET api/Ordenes/{n}/Dictamen/Fotos/{id}`) y en qué paso de la autorización del gasto va (`GET api/Ordenes/{n}/Autorizacion`): por validar, visto bueno, presupuesto, autorizada o rechazada. Sin acciones.
   - **EnProceso:** "Pausar" con motivo (obligatorio, máx. 500; `PUT .../Pausa`) y "Terminar trabajo" (`PUT .../Finalizar`): trabajo realizado (obligatorio, máx. 1000) y material del almacén usado (opcional: hasta 30 líneas, cada una con material de `GET api/Materiales` y cantidad entera mayor a cero, sin repetir material y sin pasar de lo disponible).
   - **EnPausa:** "Reanudar" (`PUT .../Reanudar`).
   - **FinalizadaTecnico:** aviso "Terminaste este trabajo. El jefe ejecutor lo cierra" y el trabajo realizado.
4. Cuando existe, el dictamen se muestra en solo lectura en cualquier estado posterior a `EnDiagnostico`.
5. Menú del rol en este tramo: Mis órdenes, Cambiar contraseña, Cerrar sesión. Sin buscador.
6. Sin scroll horizontal a 360, 768 y 1280 px; controles táctiles de 40 px como mínimo (44 con puntero grueso).

## No metas

- "Mis herramientas" y "Terminadas" (tramo 2); "Guardar borrador" (la API no lo tiene); cotización en el dictamen (la sube Finanzas); material en el dictamen (se declara al terminar); tiempo promedio, conformidad firmada y devolver herramientas.
- Mostrar o tocar órdenes ajenas, externas ni cerradas.
- Cambios en la API o en las pantallas de otros roles.

## Antimetas

- Mandar una acción dos veces (doble clic, Enter repetido) o con datos inválidos.
- Perder lo escrito en el dictamen o en el informe final por un error de red o un conflicto: el formulario conserva sus campos y las fotos elegidas hasta que la acción termine bien.
- Subir un archivo que no es una foto, o más de 6, o de más de 5 MB (se rechaza en el navegador; la API vuelve a validar).
- Que el texto de la API (trabajo, nombres, motivos, materiales) se interprete como HTML.
- Que algo no se pueda usar en teléfono o con teclado.

## Restricciones

- Todo pasa por el proxy `/Proxy/{ruta}` (`Ordenes` y `Materiales` ya están permitidos; el proxy ya reenvía multipart e imágenes JPG y PNG); el controlador del rol solo devuelve vistas. `Roles.Destinos[Tecnico] = ("MisOrdenes", "Tecnico")`.
- Reglas del proyecto para las vistas (memoria `pantallas-web-por-rol`): todo texto de la API con `textContent`; ningún script de vista usa `bootstrap` al cargar; sin `disabled` en botones que pueden tener el foco (`aria-disabled`); dentro del guard `unaALaVez` solo va esperada la petición de la acción, las recargas van sin `await`; tras un 404/409 se vuelve a pedir lista y detalle (el 404 del detalle recarga la lista una sola vez); foco devuelto a un lugar vivo tras cada acción; errores de carga con "Reintentar" (`AvisoError`).
- Se reutilizan `js\Solicitante\{aviso,avance,formulario}.js`, `js\JefeArea\resolucion.js` (`unaALaVez`, `siguienteFolio`, `debeRecargar`), `css\Solicitante\Solicitante.css` y `css\JefeArea\JefeArea.css` (lista y detalle `JA-*`).
- Navegador mínimo: Chrome o Edge 120.

## Opciones

- **A. Una pantalla de lista y detalle con el panel de la acción que toca según el estado** (elegida; igual que Por aprobar y Asignar técnico).
- **B. Una pantalla por acción** (diagnóstico, dictamen, ejecución): obliga a navegar más y a repetir el detalle. No conviene.

## Diseño

Rutas dentro de `SistemaSolicitudesWeb\`.

- `Controllers\Tecnico\TecnicoController.cs`: hereda de `ControladorPantalla`, `[Authorize(Roles = Roles.Tecnico)]`, acción `MisOrdenes` (GET, devuelve vista). `Roles.Destinos` y `MenuPorRol` con "Mis órdenes".
- `Views\Tecnico\` (`_ViewStart.cshtml`, `MisOrdenes.cshtml`), `wwwroot\css\Tecnico\Tecnico.css` y `wwwroot\js\Tecnico\`:
  - `trabajo.js`: lógica pura probada con `node:test` (textos de estado y de autorización, qué panel toca, validaciones del dictamen, de las fotos, de la pausa y del informe final, y el armado del `FormData` y de los cuerpos).
  - `MisOrdenes.js`: lista, detalle, qué panel se muestra, carga del dictamen y la autorización, y el contrato con los paneles.
  - `PanelDictamen.js`: formulario del dictamen y subida de fotos.
  - `PanelEjecucion.js`: pausar, reanudar y terminar con material.
- Contrato entre `MisOrdenes.js` y los paneles: cada panel define `window.PanelX = { montar(ctx) }` y `MisOrdenes.js` lo llama una vez con `ctx = { raiz, $, orden() /* la orden abierta: { id, estado } o null */, enviar(accion) /* envuelve la acción con el guard de una sola vez, bloquea los botones y devuelve su resultado */, resuelta(texto) /* anuncia el éxito y recarga lista y detalle sin esperar */, error(mensaje, status) /* muestra el error de la API y, si es 404/409, recarga */ }`.
- Usuario y órdenes de prueba: `tecnico.perez@sistemas.edu.mx` (ya existe, `Tec123*`); las órdenes se crean con la API real (aceptar solicitudes, generar la orden interna y asignarla con el jefe de oficina) y los estados se avanzan desde la propia pantalla.

## Verificación

- Pruebas: menú del rol, `Roles.Destinos`, el controlador exige solo ese rol, integración con la Web en memoria (el técnico abre su pantalla y no las de otros roles; los demás roles no abren la suya, todos), lógica pura de JavaScript y las vigilancias `sinInnerHTML` y `sinBootstrapAlCargar` extendidas a `js\Tecnico`.
- A mano en el navegador con la API local: recorrer una orden completa (empezar, dictamen sin compra → en proceso → pausar → reanudar → terminar con material) y otra con compra (dictamen y ver la espera de autorización); dictamen sin fotos, con un archivo que no es foto y con costo inválido (sin petición); doble clic en cada acción (una petición); un 409 simulado; y 360, 768 y 1280 px con capturas. Después, el revisor habitual.

## Llamadas que hizo Claude (David puede corregirlas)

- Menú con solo "Mis órdenes" en este tramo.
- Foto desde la cámara o la galería: lo decide el navegador (sin `capture`).
- Material del almacén: se ofrecen solo los que tienen existencia.
- Las órdenes `FinalizadaTecnico` siguen en la lista como "Esperando el cierre", para que el técnico vea que su trabajo quedó registrado.
- Reutilizar `resolucion.js` y el CSS del jefe de área desde sus carpetas.

## Para el constructor

Decide él: textos de los avisos, estilos de las tarjetas y paneles, cómo se muestran las miniaturas de las fotos y los nombres internos de los archivos.
