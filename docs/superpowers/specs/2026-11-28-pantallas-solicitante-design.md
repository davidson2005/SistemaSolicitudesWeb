# Pantallas del solicitante: diseño corto

Fecha: 2026-11-28. Primer tramo de las pantallas por rol (orden del diseño base: solicitante, jefe de área, jefe de oficina y técnico, luego subdirector, finanzas y jefe ejecutor, al final `SUPER_ADMIN`). Alcance: solo el rol `SOLICITANTE`.

## Intención

Hoy solo entra `SUPER_ADMIN`. Un docente o empleado (`SOLICITANTE`) debe poder, desde el teléfono, la tableta o el escritorio, levantar una solicitud de mantenimiento y ver en qué va. Se toman del canvas "Pantallas por rol" las pantallas "Solicitante: Mis solicitudes" y "Solicitante: Nueva solicitud", ajustadas a lo que la API sí permite.

## Metas

1. `SOLICITANTE` entra por el login y llega a "Mis solicitudes".
2. "Mis solicitudes": lista de sus solicitudes (la API ya filtra por usuario), con estado, avance y detalle (lugar, descripción, motivo de rechazo, y la orden: técnico, estado y días estimados si existen).
3. "Nueva solicitud": edificio, lugar de la falla, descripción e interno o externo. Al enviar vuelve a "Mis solicitudes" con el folio creado.
4. Menú del rol: Mis solicitudes, Nueva solicitud, Cambiar contraseña, Cerrar sesión.
5. Sin scroll horizontal a 360, 768 y 1280 px; controles táctiles de 40 px como mínimo.

## No metas

- "Por firmar" y "Firmar de conformidad": la API no deja cerrar al solicitante (cierra el jefe ejecutor, decisión del 2026-11-26).
- Fotos: `CrearSolicitudDto` no recibe archivos.
- Buscador de la barra: `api/Busqueda` es solo `SUPER_ADMIN`; el menú del rol lo declara apagado.
- Campo "Tipo de servicio" del canvas: no existe en `CrearSolicitudDto` (lo fija quien genera la orden). En su lugar va Interno/Externo, igual que el modal de `Admin`.
- Cancelar una solicitud propia (la API lo permite; el canvas no lo muestra). Queda para después si lo quieres.
- Tocar `AdminController` o sus vistas.

## Antimetas

- Que un solicitante vea o pida solicitudes ajenas por la Web (la API decide con el JWT; la Web no filtra ni confía en el navegador).
- Que el JWT llegue al JavaScript.
- Que algo no se pueda usar en el teléfono.

## Restricciones

- Todo pasa por el proxy `/Proxy/{ruta}` ya hecho (`Solicitudes`, `Catalogos`); el controlador del rol solo devuelve vistas.
- `Roles.Destinos` es la única puerta: el rol se habilita al agregarlo ahí.
- Cambio hecho en la API para este tramo: `api/Catalogos/Edificios` ya se puede leer con los roles que crean solicitudes.

## Opciones

- **A. Reutilizar las vistas de `Admin`.** Están atadas a `AdminController` (`SUPER_ADMIN`) y a sus acciones; habría que condicionarlas por rol en cada paso. No conviene.
- **B. Vistas nuevas del solicitante sobre el proxy** (elegida, es la dirección que ya se fijó el 2026-11-28 para todos los roles). Controlador mínimo, vistas y JavaScript propios; `Admin` queda intacto.

## Diseño

Rutas dentro de `SistemaSolicitudesWeb\`.

- `Controllers\Solicitante\SolicitanteController.cs`: hereda de `ControladorPantalla`, `[Authorize(Roles = Roles.Solicitante)]`, acciones `MisSolicitudes` y `NuevaSolicitud` (GET, devuelven vista).
- `Views\Solicitante\MisSolicitudes.cshtml`, `NuevaSolicitud.cshtml` y `_ViewStart.cshtml` (layout `_LayoutApp`, igual que `Views\Cuenta`).
- `wwwroot\js\Solicitante\MisSolicitudes.js` y `NuevaSolicitud.js`, con `apiClient` (`GET /Proxy/Solicitudes`, `GET /Proxy/Solicitudes/{folio}`, `GET /Proxy/Catalogos/Edificios`, `POST /Proxy/Solicitudes`); `wwwroot\css\Solicitante\Solicitante.css`.
- `Constantes\Roles.cs`: `Destinos[Solicitante] = ("MisSolicitudes", "Solicitante")`.
- `Services\Menu\MenuPorRol.cs`: opciones del solicitante, sin buscador.
- "Mis solicitudes" en pantalla ancha es tabla; en teléfono, tarjetas apiladas. Filtros por estado (los de `EstadoSolicitud`) y paginación con los mismos parámetros que usa `Admin`. El detalle abre en un modal.
- Tabla responsiva según la guía `responsive-table` de modern-web-guidance: `<table>` semántica con `<caption>`, contenedor `role="region"` con `tabindex="0"` y nombre accesible, y en ancho angosto una disposición apilada con `@container (width < 600px)` (no `@media`), con `<thead>` oculto y etiquetas inyectadas con `::before`.
- Formulario según `validate-input-after-interaction`: atributos HTML nativos (`required`, `maxlength`) y `:user-invalid` para mostrar el error solo después de que la persona interactúa; texto de error visible y enlazado con `aria-describedby`; con el respaldo de JavaScript solo si el navegador no soporta `:user-invalid`.
- "Avance": barra de pasos calculada solo con el `Estado` de la solicitud y el `EstadoOrden` que ya devuelve la API, sin inventar estados.
- Errores de la API (por ejemplo el límite de solicitudes abiertas o campos inválidos) se muestran tal cual su `mensaje`.

## Verificación

- Pruebas: menú del rol (sin enlaces a acciones inexistentes ni buscador), `Roles.Destinos` incluye al solicitante, el controlador exige solo ese rol, y una prueba de integración con la Web en memoria (login de solicitante lleva a `MisSolicitudes`, `SUPER_ADMIN` sigue entrando a `Admin`, un solicitante recibe 403 en `Admin`).
- A mano con la API local y un `SOLICITANTE` de prueba: crear una solicitud, verla en la lista, ver su detalle, ver una rechazada con su motivo, y revisar 360, 768 y 1280 px.

## Llamadas que hizo Claude (David puede corregirlas)

- Interno/Externo como botones de opción, como en `Admin`, en vez del "Tipo de servicio" del canvas.
- Sin botón de cancelar en esta primera entrega.
- Los textos de "Qué pasa después" se ajustan al flujo real: revisa el jefe de área, la atiende mantenimiento, se autoriza el gasto si hace falta y el jefe ejecutor cierra (no el solicitante).

## Para el constructor

Decide él: nombres de los pasos de "Avance" a partir de los estados reales, estilos (reutilizar `Cuenta.css` y `Admin.css`), textos y tamaño de página.
