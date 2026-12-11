# Bitácora (SUPER_ADMIN), vista sin conectar — Diseño

Fecha: 2026-12-10. Encargo de David: terminar todas las vistas que faltan, sin conectar, con lo que un administrador agradecería tener.

## Para qué

La bitácora guarda quién hizo qué y cuándo (aprobaciones, rechazos, cierres, cambios de usuarios, inventario, compras). La API ya la expone en `GET api/Bitacora` (solo SUPER_ADMIN) y `POST api/Bitacora/Purga`. Falta la pantalla.

## Qué hace

- Lista paginada (50 por página), de lo más reciente a lo más antiguo, con fecha y hora, usuario, qué se tocó (entidad y clave), acción y detalle. Si el detalle es largo, se abre con "Ver más".
- Filtros: qué se tocó (entidad), acción (solo las de esa entidad), usuario, clave (folio o número exacto) y desde/hasta.
- **Atajos de periodo** (extra): Hoy, Últimos 7 días, Este mes.
- **Historial de un registro** (extra): pulsar la clave ("Orden 12") filtra por esa entidad y clave; pulsar el usuario filtra por lo que hizo esa persona. Un chip "Filtro: …" con "Quitar" lo deshace.
- **Exportar esta página (CSV)** (extra), con las reglas anti fórmula de Inventario.
- **Purgar lo de más de 2 años**: modal con la explicación, el motivo obligatorio (máximo 300, se recorta) y una casilla "Entiendo que se borran para siempre". Al terminar, anuncia cuántos registros se borraron.

## Reglas copiadas de la API

- "La fecha inicial no puede ser posterior a la final." (solo si vienen las dos).
- Entidad, clave y acción se comparan exactas tras recortar; desde incluye el día; hasta incluye todo el día.
- Página entre 1 y 100000; tamaño fuera de 1..100 usa 50; una página de más devuelve la lista vacía (no la última).
- Purga: "Escribe el motivo de la purga.", "El motivo no puede pasar de 300 caracteres."; borra solo lo de más de 2 años; devuelve `{ filas }`.
- Entidades: Solicitud, Orden, Usuario, Herramienta, Material, Compra, Catalogo. Acciones: las de `AccionBitacora`; los préstamos se anotan en la Orden.

## Fuera

Conectar a la API; editar o borrar registros sueltos (la bitácora solo agrega).

## Hecho a mi criterio

Los filtros se aplican al cambiar (es una consulta barata y paginada); el texto de "clave" se aplica al salir del campo o con Enter, porque es exacto; la casilla de confirmación en lugar de escribir una palabra, como en las otras pantallas que borran.
