# Cancelar una solicitud propia (pantalla "Mis solicitudes")

Fecha: 2026-12-10. Aprobado por David el mismo día ("si, conectado y con ese diseño").

## Intención

Que quien pidió un trabajo de mantenimiento pueda retirarlo si ya no lo necesita o se equivocó, sin pedírselo a nadie. Hasta ahora la pantalla del solicitante solo mostraba; la API ya permitía cancelar.

## Lo que ya existe (no se toca)

- `PUT api/Solicitudes/{folio}/Cancelar` (`SolicitudesApiWeb\Controllers\SolicitudesController.cs`, `SolicitudService.CancelarAsync`): solo el dueño (o `SUPER_ADMIN`), solo en `PorAprobar` o `Pendiente`; si no, 409 con "Solo se pueden cancelar solicitudes por aprobar o pendientes."; sin cuerpo y sin motivo; queda en bitácora.
- La Web ya reenvía `PUT` a `Solicitudes` por `/Proxy` (lo usa el jefe de área para Aprobar y Rechazar).
- "Mis solicitudes" ya tiene el filtro "Canceladas" y `Avance` ya muestra "Cancelada".

## Metas

- Botón **Cancelar solicitud** en el pie del modal de detalle, visible solo si el estado es `PorAprobar` o `Pendiente`.
- Confirmación dentro del mismo modal: "¿Cancelar la solicitud SOL-…? No se puede deshacer." con **No** y **Sí, cancelar**.
- Éxito: se cierra el modal, aviso en la región `#avisoCreada` ("Solicitud SOL-… cancelada.") y se recarga la lista.
- Fallo (409, 404, red): el mensaje de la API se muestra en el modal y se recargan el detalle y la lista; el botón vuelve a habilitarse si aplica.
- Conectado a la API real (decisión de David).

## Fuera

- Motivo de cancelación (la API no lo recibe).
- Botón por fila en la tabla y `confirm()` del navegador.
- El jefe de área cancelando las suyas (otra pantalla; queda para después).
- Cambios en la API.

## Enfoques considerados

1. **En el modal de detalle con confirmación en el mismo modal** (elegido): no ensucia la tabla ni las tarjetas en celular, evita clics accidentales, reutiliza el modal que ya carga el estado real.
2. Botón en cada fila con modal de confirmación: más visible, pero llena la tabla y es fácil pulsarlo sin querer.
3. `confirm()` del navegador: fuera de estilo y bloquea la página.

## Reglas de la casa que aplican

- Textos de la API con `textContent`; botón con `aria-disabled` + clase `disabled` (no `disabled`); una sola petición a la vez (patrón `unaALaVez`); no cerrar el modal mientras sale la petición (`hide.bs.modal` + `preventDefault`); foco: al pedir confirmación va a **No**, al volver a **Cancelar solicitud**, al cerrar regresa al folio (ya existe); `bootstrap` solo dentro de funciones.
- La lógica pura (¿se puede cancelar este estado?, texto de éxito) va en un archivo aparte con pruebas de `node --test`.
- Pruebas: integración de la vista (botón y región presentes, orden de scripts) y JavaScript; verificación en navegador con `agarcia@sistemas.edu.mx` a 360, 768 y 1280 px.

## Para quien construye

Nombres de archivos, clases CSS y textos exactos de los botones secundarios.
