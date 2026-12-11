# Usuarios y técnicos (SUPER_ADMIN), vista sin conectar

Fecha: 2026-12-10. Aprobado por David el mismo día (opción B, lista y detalle; diseño "si").

## Intención

El profesor pidió (revisión del 2026-12-08) un catálogo de técnicos y poder agregar un técnico nuevo, y un menú del administrador para agregar usuarios. David decidió (2026-12-10) terminar primero el diseño de las vistas que faltan: **pantallas reales en la Web (Razor, CSS, JS) con datos de ejemplo, sin conectar a la API**; se conectan después. Esta es la primera del SUPER_ADMIN.

## Lo que la API ya ofrece (para que la vista no prometa nada más)

`api/Usuarios` (solo SUPER_ADMIN, `SolicitudesApiWeb\Controllers\UsuariosController.cs`, reglas en `SistemaSolicitudesApplication\Usuarios\UsuarioService.cs`):

- `GET ?texto=&activo=&rolId=` → `UsuarioDto { id, nombre, apellido, correo, activo, fechaCreacion, rolId, rol, areaId?, area? }`.
- `POST` alta: nombre (≤25), apellido (≤50), correo (≤50, formato válido, único sin distinguir mayúsculas), contraseña inicial (8 a 256; la persona debe cambiarla al entrar), rolId, areaId opcional.
- `PUT {id}` edición: los mismos datos sin contraseña.
- `PUT {id}/Desactivacion { motivo }` (obligatorio, ≤300) y `PUT {id}/Reactivacion`. Nunca se borra un usuario. Conflictos: el único administrador activo, la propia cuenta, un jefe de área que encabeza un área, un técnico con órdenes abiertas o herramientas sin resolver.
- `PUT {id}/Contrasena` → `{ contrasenaTemporal }` (12 caracteres, alfabeto sin 0/O/1/l/I), se muestra una sola vez.
- Roles con id fijo (semilla): 1 SUPER_ADMIN, 2 TECNICO, 3 JEFE_EJECUTOR, 4 SOLICITANTE, 5 JEFE_AREA_SOLICITANTE, 6 JEFE_OFICINA, 7 SUBDIR_ADMIN, 8 FINANZAS. Áreas: `GET api/Catalogos/Areas` (al conectar).

## Metas

- Opción de menú **"Usuarios"** del SUPER_ADMIN → `Admin/Usuarios`.
- Aviso visible y permanente: **"Vista de muestra: los cambios no se guardan."**
- Lista y detalle con el patrón `JA-*` (lista y detalle lado a lado si hay sitio, alternados si no).
- Filtros: buscador (nombre, apellido o correo, sin distinguir mayúsculas), rol (Todos + los 8) y estado (Activos por defecto, Inactivos, Todos). El catálogo de técnicos es el filtro de rol "Técnico".
- Detalle: nombre, correo, rol, área, fecha de alta, estado; acciones **Editar**, **Restablecer contraseña**, **Dar de baja** (activo) o **Reactivar** (inactivo).
- **Nuevo usuario** y **Editar** en un modal: nombre, apellido, correo, rol, área opcional y, solo en el alta, contraseña inicial con **Generar** (12 caracteres del mismo alfabeto que la API, con `crypto.getRandomValues`) y mostrar u ocultar; texto: "La persona la cambiará al entrar."
- Dar de baja: motivo obligatorio (≤300) y confirmación en el panel; "No" ocupa la caja del botón que reemplaza (lección de "Cancelar solicitud": un doble clic nunca confirma).
- Restablecer: confirmación; la contraseña temporal aparece una vez con **Copiar**.
- En memoria: las acciones cambian la lista de ejemplo y se ven al momento; recargar la página vuelve a los datos de ejemplo.
- Validaciones con los mismos límites y mensajes de la API, en lógica pura probada con `node --test`, para que al conectar solo cambie la fuente de datos.
- Reglas de conflicto de la API que se pueden simular con los datos de ejemplo, **en el mismo orden que `UsuarioService`** (decisión mía tras la revisión del diseño): correo repetido; al dar de baja, motivo → ya inactivo → propia cuenta → único administrador activo; al editar, no se cambia el rol del único administrador activo (cambiarse el propio rol habiendo otro administrador se permite, como en la API).
- Convención compartida con la vista del subdirector: cada lugar que llamará a la API lleva `// CONECTAR: <MÉTODO> <ruta>`. Diferencia aprobada: aquí las acciones sí cambian los datos en memoria (en el subdirector solo avisan "pendiente de conectar").

## Fuera

- Conexión a la API (después), estado "Con permiso" del canvas (no existe), avatares con iniciales, bitácora del usuario, paginación (la API no pagina esta lista), reglas que dependen de datos que la vista no tiene (órdenes abiertas, jefe de un área): las dirá la API al conectar.

## Enfoques considerados

- **A. Lista y formulario lateral (canvas)**: simple, pero sin lugar para editar, dar de baja, reactivar ni restablecer.
- **B. Lista y detalle con modal de alta y edición (elegido)**: reutiliza `JA-*` y su comportamiento angosto, cada acción tiene su lugar.

## Reglas de la casa

Textos con `textContent`; botones con `aria-disabled` + clase `disabled`; `bootstrap` solo dentro de funciones; la vista se reemplaza sin recargar (`Navegacion.js`): cada script toma sus nodos de su raíz y cancela lo anterior; región `role=status` presente y vacía desde el inicio; Context7 y modern-web-guidance antes de escribir interfaz.

## Para quien construye

Nombres de archivos y clases, textos secundarios y los datos de ejemplo (unos 12 usuarios, varios técnicos, al menos uno inactivo y uno por rol).
