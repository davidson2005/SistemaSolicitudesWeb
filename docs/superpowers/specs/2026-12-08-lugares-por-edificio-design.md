# Lugares por edificio en "Nueva solicitud"

Fecha: 2026-12-08. Rama `mejoras-arquitectura`.

## Por qué

Al crear una solicitud, "Aula, laboratorio o lugar" es texto libre: se puede escribir un laboratorio que no está en el edificio elegido,
y el mismo lugar aparece escrito de muchas formas ("Lab 3", "laboratorio 3"). David quiere que, al elegir el edificio, la lista muestre
solo los lugares de ese edificio, y que exista "Otro" para escribir un lugar que no esté en la lista (por ejemplo, "pasillo junto a la cafetería").

## Metas

- Catálogo de lugares (aula, laboratorio, taller, etc.) donde cada lugar pertenece a un edificio.
- En "Nueva solicitud" (del solicitante y del modal del administrador): al elegir el edificio se cargan sus lugares, más la opción "Otro (escríbelo)".
- La API rechaza un lugar que no sea de ese edificio, que no exista o que esté inactivo.
- Lugares de ejemplo para los 3 edificios de prueba.

## Fuera de alcance

- La pantalla web para que el SUPER_ADMIN administre los lugares: llega con las pantallas del SUPER_ADMIN. Por ahora se administran por la API (`api/CatalogosAdmin/lugares`).
- Reportes por lugar: quedan posibles porque se guarda `LugarId`, pero no se hacen ahora.
- Cambiar cómo se muestra el lugar en las listas y en el PDF: siguen leyendo `LugarFalla` (texto).

## Lo que no puede pasar

- Que las solicitudes anteriores (16 en la base local, con `LugarFalla` de texto y sin `LugarId`) dejen de mostrarse o de cargarse.
- Que un cliente que todavía manda solo `lugarFalla` (pruebas, `Scripts\PruebaDeHumo.py`) deje de funcionar: el cambio en la API solo agrega.
- Que el formulario quede bloqueado por un campo oculto marcado como obligatorio.

## Formas consideradas

- **A. Catálogo + lista con "Otro" (elegida por David).** Tabla `Lugares` y `Solicitud.LugarId` opcional. La lista evita escoger un lugar de otro edificio, el nombre queda bien escrito y se pueden hacer reportes por lugar. Requiere una migración.
- **B. Sugerencias mientras se escribe (`datalist`).** Es más barata (sin cambiar la tabla de solicitudes), pero no impide escribir cualquier cosa ni deja que la API revise que el lugar sea del edificio. Descartada.
- **Usar `Areas` como lugares.** Descartada: las áreas son departamentos con su jefe y deciden quién aprueba.

## Diseño

### Datos (Core e Infrastructure)

- Entidad nueva `SistemaSolicitudesCore\Entidades\Catalogos\Lugar.cs`: `Id`, `Nombre` (nvarchar(100), igual que `LugarFalla`), `EdificioId` (obligatorio), `Edificio`, `Activo` (bool, por omisión `true`).
- Configuración `Configuraciones\Catalogos\LugarConfiguracion.cs`: índice único (`EdificioId`, `Nombre`); FK a `Edificios` con `Restrict`. Se agrega a `IAplicacionDbContext` y `AplicacionDbContext` como `Lugares`.
- `Solicitud` gana `LugarId int?` (setter privado) y su navegación `Lugar?`, con FK `Restrict`. `LugarFalla` se queda y siempre lleva el texto que se muestra: el nombre del lugar del catálogo o lo que se escribió en "Otro". `Solicitud.Crear` recibe `lugarId` opcional.
- Migración `LugaresPorEdificio`: tabla `Lugares`, columna `Solicitudes.LugarId` (nula) con su índice y FK. No toca los datos existentes.
- Renombrar un lugar no cambia las solicitudes anteriores: guardan el nombre que tenía cuando se crearon (como un documento en papel).

### API

- `GET api/Catalogos/Edificios/{id}/Lugares` en `CatalogosController`, con los mismos roles que `Edificios` (`Rol.CreanSolicitudes`). Devuelve `OpcionDto` (id y nombre) de los lugares **activos** del edificio, ordenados por nombre. Si el edificio no existe, devuelve lista vacía, igual que uno sin lugares. Se agrega a `PermisosDeControladoresTests`. El proxy ya la deja pasar (`Catalogos` está permitido y los segmentos son válidos).
- `CrearSolicitudDto`: agrega `LugarId int?`. `LugarFalla` deja de tener `[Required]` (el atributo responde 400 antes del servicio y bloquearía el camino con `lugarId`); se queda `[StringLength(100)]`. Reglas en `SolicitudService.CrearAsync`:
  - Con `lugarId`: el lugar debe existir, estar activo y ser del `EdificioId` enviado; si no, 400 con "El lugar seleccionado no es de ese edificio." o "El lugar seleccionado no existe o ya no está disponible.". Se guarda `LugarId` y `LugarFalla = Lugar.Nombre`; el texto que mande el cliente se ignora.
  - Sin `lugarId` ("Otro" y clientes anteriores): `LugarFalla` es obligatorio y tiene un máximo de 100 caracteres, igual que hoy.
- Administración: `api/CatalogosAdmin/lugares` en el servicio genérico `CatalogoAdminService`:
  - `CatalogoItemDto` y `GuardarCatalogoDto` agregan `EdificioId` ("solo lugares"); el listado incluye el nombre del edificio (`Edificio`) y `Activo`.
  - Crear exige un `EdificioId` que exista. El nombre no se repite **dentro del mismo edificio** (la regla general es global).
  - `EnUso` = solicitudes con ese `LugarId`. Un lugar en uso no se elimina: se desactiva (igual que tipos de servicio y categorías) y deja de salir en la lista.
  - El `EnUso` de un edificio también cuenta sus lugares, para que eliminarlo dé el mensaje amable en vez de chocar con la FK.
  - Al cambiar de edificio un lugar en uso, se rechaza (las solicitudes anteriores apuntan a él con su edificio).
  - El texto "El catálogo debe ser…" (repetido en el servicio y el controlador) incluye `lugares`.

### Web: solicitante (`Views\Solicitante\NuevaSolicitud.cshtml`, `wwwroot\js\Solicitante\NuevaSolicitud.js`)

- "Aula, laboratorio o lugar" pasa a ser un `<select id="lugar">` deshabilitado con "Primero selecciona el edificio" hasta que se elige uno.
- Al cambiar el edificio: se cancela la carga anterior (`AbortController`, igual que los edificios), se vacía el lugar y el texto de "Otro", se muestra "Cargando lugares..." y luego "Selecciona el lugar", los lugares y al final "Otro (escríbelo)".
- Edificio sin lugares: la lista muestra solo "Otro (escríbelo)", ya seleccionado, y aparece la caja de texto.
- Al elegir "Otro" aparece `<input id="lugarOtro">` (máximo 100); solo es obligatorio mientras está visible (se oculta con `hidden` y se quita `required`, para que un campo invisible no bloquee el envío). Usa `FormularioSolicitud.exigirTexto` como hoy.
- Si falla la carga de lugares: "No se pudieron cargar los lugares" y "Reintentar", con el mismo `AvisoError` que los edificios.
- Los campos nuevos entran en la sincronización de `aria-invalid` y `aria-describedby` (`sincronizar`) y usan `:user-invalid`.
- Al enviar: `lugarId` = número del lugar elegido, o `null` con "Otro"; `lugarFalla` = texto de "Otro" (o vacío).
- La lógica pura (armar las opciones y decidir qué se envía) va en una función de `formulario.js` con pruebas de `node:test`, como lo demás del solicitante.

### Web: modal del administrador (`Views\Admin\_ModalNuevaSolicitud.cshtml`, `wwwroot\js\Admin\NuevaSolicitud.js`)

- Mismo comportamiento con las clases de Bootstrap que ya usa el modal (`is-invalid`).
- `AdminController` agrega la acción `ObtenerLugares(int edificioId)`, que reenvía a `api/Catalogos/Edificios/{id}/Lugares`, y pasa `lugarId` en el cuerpo; `NuevaSolicitudPeticion` agrega `LugarId`. Sin esto, `lugarId` se perdería en silencio.

### Datos de ejemplo

- `Scripts\LugaresEjemplo.sql`: se puede correr varias veces (inserta solo lo que falta) y busca los edificios por nombre, como `Scripts\DatosPrueba.sql`. Ejemplos:
  - Edificio A - Dirección: Dirección, Sala de juntas, Recursos Humanos, Servicios Escolares.
  - Edificio B - Cómputo: Laboratorio de Redes, Centro de Cómputo 1, Centro de Cómputo 2, Aula B-101, Aula B-102.
  - Edificio C - Talleres: Taller de Electrónica, Taller de Máquinas y Herramientas, Almacén de talleres, Aula C-101.
- Los mismos se agregan a `Scripts\DatosPrueba.sql`.

### Documentación

`docs\diccionario-datos.md` (tabla `Lugares` y `Solicitudes.LugarId`), `docs\modelo-bd.sql` y el diagrama ER (24 tablas).

## Pasos previos al código (lo pidió David)

- Context7: EF Core 10 (índice único compuesto, FK opcional con `Restrict`, migración) y ASP.NET Core (rutas con parámetro en el controlador).
- modern-web-guidance: lista que depende de otra y campo condicional ("Otro") accesible.

## Pruebas

- Core: `Solicitud.Crear` guarda `LugarId`.
- Application: crear con lugar del edificio (guarda el nombre del catálogo), con lugar de otro edificio, inexistente o inactivo (400), sin `lugarId` y con texto (como hoy), sin ninguno de los dos (400); lista de lugares activos por edificio; administración de `lugares` (nombre repetido en el mismo edificio y permitido en otro, edificio que no existe, un lugar en uso no se elimina, `EnUso` del edificio cuenta sus lugares).
- Controladores: roles de la acción nueva.
- JS (`node:test`): opciones de la lista y qué se envía con lugar y con "Otro".
- Navegador: solicitante y administrador, edificio con lugares, sin lugares, "Otro" y cambio de edificio.

## A criterio de quien lo construya

Nombres internos de métodos, el orden de las tareas del plan y el texto exacto de los mensajes que no aparecen arriba.
