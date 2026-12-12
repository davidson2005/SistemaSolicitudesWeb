# Áreas y jefes (SUPER_ADMIN), vista sin conectar

Fecha: 2026-12-10. David pidió seguir por mi cuenta ("de aqui puedes continuar por tu cuenta", "ya me ire a dormir"): elegí la opción A que le recomendé (tabla con árbol, como el canvas). Las decisiones marcadas "(mía)" las tomé sin consultarlo.

## Intención

Que el administrador organice las áreas del instituto en su jerarquía, diga en qué edificio está cada una y quién es su jefe: ese jefe aprueba las solicitudes de su personal (pantalla "Por aprobar" del jefe de área). Pedido del profesor (menú del administrador para agregar áreas) y parte de las vistas que faltan, **reales en la Web con datos de ejemplo y sin conectar** (decisión de David del 2026-12-10). Sigue las convenciones de "Usuarios" (`5db7e27`) y "Catálogos" (`16342e2`).

## Lo que la API ofrece (la vista no promete más)

`api/Areas` (solo SUPER_ADMIN; `SolicitudesApiWeb\Controllers\AreasController.cs`, reglas en `SistemaSolicitudesApplication\Areas\AreaService.cs`):

- `GET` → `AreaDto[] { id, nombre, edificioId?, edificio?, areaPadreId?, jefeId?, jefe?, personas }`, lista plana ordenada por nombre; `personas` = usuarios ACTIVOS que pertenecen directamente al área.
- `POST` y `PUT {id}` con `GuardarAreaDto { nombre, edificioId?, areaPadreId? }` → `AreaDto`. En `PUT` primero 404 `No existe el área {id}.` y luego la validación.
- Validación, en orden: `Escribe el nombre del área.`; `El nombre no puede pasar de 50 caracteres.` (medido recortado); `El edificio elegido no existe.`; `El área superior no existe.`; si el área superior no cambia, nada más; `Un área no puede quedar dentro de ella misma ni de sus subáreas.` (409); `La jerarquía no puede tener más de 20 niveles.` (409); al mover un área, si un jefe de un área que hoy lo contiene quedaría fuera: `Con este cambio {jefe} dejaría de pertenecer a «{área}», de la que es jefe. Cambia o quita primero al jefe de esa área.` (409). No hay regla de nombre repetido.
- `PUT {id}/Jefe { jefeId? }` → `AreaDto`; `null` quita al jefe. Orden: 404; `El usuario elegido no existe.` (400); `El usuario elegido está inactivo.` (400); `El jefe debe pertenecer al área o a una de sus subáreas.` (409). No exige un rol en particular.
- No hay eliminar. Los candidatos a jefe salen de `GET api/Usuarios` (activos con `areaId` dentro del subárbol).

## Metas

- Opción de menú **"Áreas y jefes"** del SUPER_ADMIN → `Admin/Areas`, después de "Catálogos".
- Aviso fijo de vista de muestra (mismo texto que Catálogos).
- Tabla `Sol-Tabla` (tarjetas en angosto) con el árbol: cada fila con sangría según su nivel y, para lectores de pantalla, el texto "Nivel N" y el área superior (mía: en una tabla no se usa el patrón ARIA `tree`; la sangría es visual y el área superior va en texto). Columnas: Área, Área superior, Jefe ("Sin jefe" si no tiene), Edificio ("Sin edificio"), Personas, Acciones.
- Orden: recorrido en profundidad del árbol, hermanos por nombre (`localeCompare('es')`) (mía). Un área cuyo padre no aparece se muestra como raíz (protege contra datos rotos).
- Buscador por nombre del área o del jefe; al filtrar, se muestran las coincidencias con su ruta ("Dirección General › Laboratorio de Redes") en lugar de la sangría (mía).
- Acciones por fila: **Editar** (modal: nombre, edificio opcional, área superior opcional sin el área ni sus subáreas en la lista), **Jefe** (modal: lista de candidatos = personas activas del área o de sus subáreas, con su rol y su área; opción "Sin jefe"; aviso si el elegido no tiene el rol "Jefe de área"), **Agregar subárea** (modal de agregar con el área superior ya elegida).
- Botón **Agregar área** (raíz por defecto).
- Validaciones con los mismos mensajes y orden de la API, en lógica pura probada con `node --test`.
- Datos de ejemplo en memoria con la forma de la API (áreas, edificios y personas para los candidatos) y marcas `// CONECTAR: <MÉTODO> <ruta>`.

## Fuera

Eliminar áreas (la API no lo tiene), la columna "Tipo" del canvas (Solicita/Ejecuta: no existe), paginación, conexión a la API, la lista completa del personal de cada área (se ve en "Usuarios").

## Enfoques considerados

- **A. Tabla con árbol, como el canvas (elegido, mío)**: todo el árbol de un vistazo, igual que Catálogos; el personal solo aparece al elegir jefe.
- B. Lista y detalle como Usuarios: muestra el personal de cada área, pero un área a la vez y más pantalla.

## Reglas de la casa y lecciones

Las de Catálogos: `textContent`; `aria-disabled`; `bootstrap` dentro de funciones; raíz propia y cancelación (`Navegacion.js`); regiones `role=status`/`role=alert` presentes y vacías, `tabindex="-1"` si se enfocan; sin `maxlength` donde la API recorta; modales que no envían antes de `shown.bs.modal` ni durante el cierre; `Resolucion.unaALaVez` NO pasa argumentos; nombres de archivo que no difieran solo en mayúsculas (`areas.js` / `PantallaAreas.js`); `aria-describedby` solo con lo que aplica; tras cerrar un modal, foco a un destino visible; aviso verde limpio al empezar otra acción; edición sin mandar datos viejos que la API no necesita.

## Para quien construye

Nombres de archivos y clases y los datos de ejemplo: unas 9 áreas en 3 niveles con los mismos nombres de área y edificio que el ejemplo de Usuarios y Catálogos, jefes que pertenecen a su área, un área sin jefe, una sin edificio, y unas 14 personas (al menos una inactiva y una cuyo rol no es "Jefe de área" que sí puede ser jefe).
