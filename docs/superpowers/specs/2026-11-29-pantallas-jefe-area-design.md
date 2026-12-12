# Pantallas del jefe de área: diseño corto

Fecha: 2026-11-29. Segundo tramo de las pantallas por rol (orden del diseño base: solicitante, jefe de área, jefe de oficina y técnico, luego subdirector, finanzas y jefe ejecutor, al final `SUPER_ADMIN`). Alcance: solo el rol `JEFE_AREA_SOLICITANTE`. David aprobó este diseño el 2026-11-29.

## Intención

El jefe de un área (por ejemplo un jefe de departamento) debe ver lo que pidió su personal y dar el visto bueno antes de que la solicitud llegue a mantenimiento. Se toman del canvas "Pantallas por rol" las pantallas "Jefe de área: Por aprobar" e "Historial", ajustadas a lo que la API permite. La Web es multidispositivo (teléfono, tableta y escritorio).

## Metas

1. `JEFE_AREA_SOLICITANTE` entra por el login y llega a "Por aprobar".
2. "Por aprobar": solicitudes de su área y subáreas en estado `PorAprobar`, las más antiguas primero, con detalle (quién pidió, lugar, falla, tipo interno o externo) y dos acciones:
   - **Aprobar** (`PUT /Proxy/Solicitudes/{folio}/Aprobar`): pasa al departamento ejecutor. Sin confirmación previa; la solicitud sale de la lista.
   - **Rechazar** (`PUT /Proxy/Solicitudes/{folio}/Rechazar`, cuerpo `{ motivo }`): el motivo es obligatorio (máximo 250 caracteres, igual que `RechazarSolicitudDto`). El texto avisa: "La persona verá tu motivo y tendrá que crear otra solicitud". El rechazo es definitivo: la solicitud queda `Rechazada` con su motivo.
3. "Historial": tabla de todas las solicitudes del área con filtros (en trámite = `Pendiente`, aceptadas, rechazadas, canceladas), estado legible con `avance.js` y detalle con el motivo de rechazo.
4. "Nueva solicitud": reutiliza la pantalla del solicitante. Quien dirige el área crea directo en `Pendiente` (sin aprobación); al enviar vuelve a su Historial.
5. Menú del rol: Por aprobar, Historial, Nueva solicitud, Cambiar contraseña, Cerrar sesión. Sin buscador (la API de búsqueda es solo `SUPER_ADMIN`).
6. Sin scroll horizontal a 360, 768 y 1280 px; controles táctiles de 40 px como mínimo (44 con puntero grueso).

## No metas

- "Mi personal" del canvas: ningún endpoint da la lista de personal de un área a un jefe (`api/Usuarios` es solo `SUPER_ADMIN`).
- Fotos de evidencia: `CrearSolicitudDto` no recibe archivos.
- "Devolver al solicitante" para corregir: la API no lo tiene; lo que hay es el rechazo definitivo.
- Columna "Tu decisión" del Historial: la API no dice quién rechazó (la bitácora es solo `SUPER_ADMIN`); la columna es "Estado".
- Contador en el menú: sería una petición en cada página; el número va en el encabezado de "Por aprobar".
- Buscador y cualquier cambio a `AdminController` o sus vistas.

## Antimetas

- Que un jefe vea o apruebe solicitudes de otra área por la Web (la API decide con el JWT: su área y subáreas, y nunca las propias; la Web no filtra ni confía en el navegador).
- Que el JWT llegue al JavaScript.
- Aprobar o rechazar por error sin que se note: Rechazar exige motivo; tras cada acción se confirma en pantalla qué pasó con qué folio.
- Que algo no se pueda usar en el teléfono o con teclado.

## Restricciones

- Todo pasa por el proxy `/Proxy/{ruta}` ya hecho (`Solicitudes`, `Catalogos`); el controlador del rol solo devuelve vistas. `RutaProxy` ya permite ambos controladores.
- `Roles.Destinos` es la única puerta: el rol se habilita al agregarlo ahí.
- Casos de la API que la pantalla muestra con su mensaje y no oculta: el jefe no aprueba ni rechaza lo que él mismo creó (puede aparecer en su lista si creó en un área que no dirige), y una solicitud que otro ya resolvió responde conflicto.
- Reglas del proyecto para las vistas: todo texto de la API con `textContent`; ningún script de vista usa `bootstrap` al cargar (se toma al abrir un modal); sin `disabled` en botones que pueden tener el foco.
- Navegador mínimo: Chrome o Edge 120 (decisión del 2026-11-29).

## Opciones

- **A. Reutilizar las vistas de `Admin`.** Atadas a `AdminController` y a `SUPER_ADMIN`; habría que condicionarlas por rol en cada paso. No conviene.
- **B. Vistas nuevas del jefe de área sobre el proxy** (elegida, la dirección fijada el 2026-11-28 para todos los roles). Controlador mínimo, vistas y JavaScript propios; `Admin` y las pantallas del solicitante quedan intactos salvo lo indicado abajo.

## Diseño

Rutas dentro de `SistemaSolicitudesWeb\` salvo que se indique.

- `Controllers\JefeArea\JefeAreaController.cs`: hereda de `ControladorPantalla`, `[Authorize(Roles = Roles.JefeAreaSolicitante)]`, acciones `PorAprobar` e `Historial` (GET, devuelven vista).
- `Constantes\Roles.cs`: `Destinos[JefeAreaSolicitante] = ("PorAprobar", "JefeArea")`.
- `Services\Menu\MenuPorRol.cs`: opciones del rol, sin buscador.
- Vistas `Views\JefeArea\PorAprobar.cshtml`, `Historial.cshtml` y `_ViewStart.cshtml` (layout `_LayoutApp`); JavaScript en `wwwroot\js\JefeArea\`; CSS en `wwwroot\css\JefeArea\JefeArea.css`.
- "Por aprobar": `GET /Proxy/Solicitudes?estado=PorAprobar&orden=antiguas` paginado. En pantalla ancha es lista a la izquierda y detalle a la derecha; en teléfono, lista y el detalle en un modal a pantalla completa. Datos del detalle con `GET /Proxy/Solicitudes/{folio}`. Tras aprobar o rechazar se quita el folio de la lista, se actualiza el total del encabezado y se avisa con una región `role="status"`.
- "Historial": `GET /Proxy/Solicitudes` con `estado` según el filtro; tabla responsiva con `@container`, igual que "Mis solicitudes" (misma guía `responsive-table`). Reutiliza `js\Solicitante\avance.js`, `aviso.js` y `paginacion.js` tal como están (no se mueven de carpeta en este tramo).
- Formulario de rechazo según `validate-input-after-interaction`: `required`, `maxlength` y `:user-invalid`, con el error enlazado por `data-error` y `aria-describedby` solo mientras es inválido; el mensaje en el cliente es el de la API.
- "Nueva solicitud": `SolicitanteController.NuevaSolicitud` pasa a aceptar también `JEFE_AREA_SOLICITANTE`; la vista toma de `ViewData` a dónde volver (Historial del jefe en su caso, Mis solicitudes en el del solicitante). Las demás acciones del controlador siguen siendo solo del solicitante.
- Usuario de prueba para el navegador: un `JEFE_AREA_SOLICITANTE` en la base local, jefe (`Area.JefeId`) de un área con un solicitante que tenga solicitudes en `PorAprobar`, con contraseña de prueba creada con el mismo método de `Scripts\DatosPrueba.sql`.

## Verificación

- Pruebas: menú del rol (sin enlaces a acciones inexistentes ni buscador), `Roles.Destinos`, el controlador exige solo ese rol, integración con la Web en memoria (login del jefe de área lleva a `PorAprobar`; el jefe recibe 403 en `Admin` y en `Solicitante/MisSolicitudes`; el solicitante recibe 403 en `JefeArea`; el jefe abre `Solicitante/NuevaSolicitud` y el solicitante también), y pruebas de JavaScript para la lógica pura nueva.
- Pruebas de JavaScript existentes que siguen aplicando: `sinBootstrapAlCargar` debe cubrir también `wwwroot\js\JefeArea\`.
- A mano en el navegador con la API local y el jefe de prueba: aprobar, rechazar con y sin motivo, ver el Historial con una rechazada y su motivo, crear una solicitud como jefe, y revisar 360, 768 y 1280 px con capturas (no solo medidas). Después, el revisor habitual sobre el rango del tramo.

## Llamadas que hizo Claude (David puede corregirlas)

- Aprobar sin confirmación (alto volumen; el canvas lo muestra como un botón directo).
- Orden "más antiguas primero" en Por aprobar (las que más esperan, arriba).
- Estados de los filtros del Historial: en trámite, aceptadas, rechazadas, canceladas, más "Todas".
- El jefe que creó en un área que no dirige puede ver en su lista una solicitud propia que no puede aprobar; se muestra el mensaje de la API en lugar de filtrarla en el navegador.
- Los scripts compartidos (`avance.js`, `aviso.js`, `paginacion.js`) se cargan desde `js\Solicitante\`.

## Para el constructor

Decide él: tamaño de página, estilos (reutilizar `Solicitante.css` y `Cuenta.css` donde convenga), textos de los mensajes de éxito, disposición exacta del detalle y los nombres de archivos de JavaScript.
