# Catálogos (SUPER_ADMIN), vista sin conectar

Fecha: 2026-12-10. Aprobado por David el mismo día (opción A: una pantalla con pestañas; diseño "si").

## Intención

El profesor pidió elegir de catálogos en vez de escribir (revisión del 2026-12-08) y un menú del administrador para agregarlos. David decidió terminar primero las vistas que faltan, **reales en la Web con datos de ejemplo y sin conectar a la API** (2026-12-10). Esta es la segunda pantalla del SUPER_ADMIN, después de "Usuarios" (`5db7e27`), y sigue sus convenciones.

## Lo que la API ofrece (la vista no promete más)

`api/CatalogosAdmin/{catalogo}` con `catalogo` ∈ `edificios`, `lugares`, `tipos-servicio`, `categorias`, `condiciones`, `estados` (solo SUPER_ADMIN; `SolicitudesApiWeb\Controllers\CatalogosAdminController.cs`, reglas en `SistemaSolicitudesApplication\Catalogos\CatalogoAdminService.cs`):

- `GET` → `CatalogoItemDto[] { id, nombre, activo?, ubicacion?, descripcion?, edificioId?, edificio?, enUso }`. Orden: edificios, tipos, categorías, condiciones y estados por nombre; lugares por edificio y luego nombre.
- `POST` / `PUT {id}` con `GuardarCatalogoDto { nombre, activo?, ubicacion?, descripcion?, edificioId? }` → `CatalogoItemDto`. `DELETE {id}` → sin cuerpo.
- Validación en este orden: nombre obligatorio (`Escribe el nombre.`) y máximo por catálogo (edificios 50, lugares 100, tipos 50, categorías 50, condiciones 20, estados 20: `El nombre no puede pasar de N caracteres.`), ubicación y descripción ≤100 (`La ubicación no puede pasar de 100 caracteres.` / `La descripción …`), en lugares el edificio (`El edificio seleccionado no existe.`; al crear sin él `Selecciona el edificio del lugar.`; al editar sin él se queda el actual), nombre repetido sin distinguir mayúsculas (409 `Ya existe un elemento con ese nombre.`; los lugares solo dentro de su edificio).
- Al editar: 404 `No existe el elemento {id}.`; el estado `Activa` no se renombra (409 `El estado "Activa" no se puede renombrar: los préstamos dependen de él.`); un lugar en uso no cambia de edificio (409 `Lo usan N solicitud(es): no puede cambiar de edificio. Desactívalo y crea uno nuevo en el otro edificio.`).
- Al eliminar: `Activa` no (409 `El estado "Activa" no se puede eliminar: los préstamos dependen de él.`); en uso no (409: con activo `Lo usan N registro(s). Desactívalo en lugar de eliminarlo.`; edificios `Lo usan N registro(s) entre áreas, solicitudes y lugares. Cámbialos o elimínalos antes de eliminarlo.`; el resto `Lo usan N registro(s). Cámbialos antes de eliminarlo.`).
- Ubicación y descripción vacías se guardan como `null`; los textos se guardan recortados.

## Metas

- Opción de menú **"Catálogos"** del SUPER_ADMIN → `Admin/Catalogos`, después de "Usuarios".
- Aviso fijo: `Vista de muestra: los cambios no se guardan. Los datos son de ejemplo y vuelven a como estaban al recargar la página o al salir de esta pantalla.`
- Pestañas con `role="tablist"` y `focusgroup="tablist nomemory"` (flechas entre pestañas, selección al activar; guía `tabs` de modern-web-guidance, decidido al escribir el plan) para Edificios, Lugares, Tipos de servicio, Categorías, Condiciones de herramienta y Estados de herramienta; el botón de agregar dice "Agregar edificio", "Agregar lugar", etc.
- Buscador por nombre (sin distinguir mayúsculas); en Lugares, además, filtro por edificio.
- Tabla con `Sol-Tabla` (tarjetas en angosto) y columnas según el catálogo: Nombre; Ubicación y Descripción (edificios); Edificio (lugares); En uso; Estado (los que tienen activo); Acciones.
- Acciones por fila: **Editar**; **Desactivar/Activar** (lugares, tipos, categorías; sin confirmación, se puede deshacer); **Eliminar** solo si `enUso === 0` y no es el estado `Activa`, con modal de confirmación ("No" enfocado, "Sí, eliminar"); si está en uso, en lugar de Eliminar se ve el texto "No se puede eliminar: está en uso" (el estado `Activa`: "No se puede eliminar: los préstamos dependen de él"). Cambio del 2026-12-11: antes decía "En uso: N", que repetía el número de la columna "En uso".
- Modal de agregar y editar: nombre (límite del catálogo), ubicación y descripción (edificios), edificio (lugares; deshabilitado al editar si está en uso, con la explicación), nota en el estado `Activa` ("No se puede renombrar: los préstamos dependen de él") con el nombre de solo lectura.
- Datos de ejemplo en memoria con la forma de la API y marcas `// CONECTAR: <MÉTODO> <ruta>`; validaciones con los mismos mensajes y orden, en lógica pura probada con `node --test`.

## Fuera

Áreas y jefes (otra pantalla, `api/Areas`), paginación (la API no pagina), bitácora de cambios, conexión a la API.

## Enfoques considerados

- **A. Una pantalla con pestañas y tabla con acciones por fila (elegido)**: menú corto, los 6 catálogos se manejan igual; cada elemento tiene 1 a 3 campos, una tabla basta.
- B. Una opción de menú por catálogo: acceso directo, pero 6 opciones más en un menú que aún crecerá (Áreas, Inventario, Compras, Reportes, Bitácora).

## Reglas de la casa y lecciones de "Usuarios"

`textContent` siempre; `aria-disabled` + `disabled` en clase; `bootstrap` solo dentro de funciones; raíz propia y cancelación de la visita anterior (`Navegacion.js`); regiones `role=status`/`role=alert` presentes y vacías, con `tabindex="-1"` si se enfocan; sin `maxlength` donde la API recorta (el script valida con su mensaje); el modal no envía antes de `shown.bs.modal` ni durante su cierre; nombres de archivo que no difieran solo en mayúsculas (Windows); aviso verde limpio al empezar otra acción; tras cerrar un modal, foco a un destino visible.

## Para quien construye

Nombres de archivos y clases, y los datos de ejemplo (unos 4 edificios, 10 lugares, 6 tipos, 5 categorías, 4 condiciones, 4 estados con `Activa`, varios en uso y alguno inactivo).
