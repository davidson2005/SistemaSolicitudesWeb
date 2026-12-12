# Inventario (SUPER_ADMIN), vista sin conectar

Fecha: 2026-12-10. David pidió terminar todas las vistas por mi cuenta y agregar las opciones que yo, como usuario, sentiría útiles. Las decisiones marcadas "(mía)" son mías.

## Intención

El profesor pidió un catálogo de herramientas y del inventario (número de artículo, descripción, cantidad), que el inventario se descuente y saber quién da de alta catálogo y existencias. La API ya lo hace (RF-006, RF-024); falta la pantalla del administrador. Vista **real en la Web con datos de ejemplo y sin conectar**, con las convenciones de Usuarios, Catálogos y Áreas.

## Lo que la API ofrece

`api/Herramientas` (ver: SUPER_ADMIN, JEFE_EJECUTOR, TÉCNICO; cambiar: SUPER_ADMIN; reglas en `HerramientaService.cs`):
- `GET ?texto=&areaId=&estadoId=` → `HerramientaDto { id, nombre, marca, numeroSerie?, cantidad, prestadas, disponibles, valorReposicion, fechaAdquisicion, condicionId, condicion, estadoId, estado, areaId?, area? (null = almacén general), categoriaId?, categoria? }`.
- `POST` alta: nombre (≤20, recortado), marca (≤20), número de serie (≤20; solo con una pieza: al crear exige `cantidad == 1` → `Una herramienta con número de serie se da de alta con su única pieza.`), cantidad 0 a 100 000 (sin serie puede nacer con 0), valor de reposición 0 a 99 999 999.99 (`El valor de reposición no es válido.`), fecha de adquisición no futura (`La fecha de adquisición no es válida.`), condición, estado, área y categoría que existan. Orden de mensajes de `ValidarAsync`: nombre, largo, marca, serie, cantidad, serie con varias piezas, valor, condición, estado, área, categoría; luego la regla de la serie al crear y la fecha.
- `PUT {id}` edición (sin cantidad ni fecha): 404 primero; mismas validaciones con la cantidad actual.
- `PUT {id}/Piezas { tipo: Entrada|Salida, cantidad 1..100 000, motivo ≤200 obligatorio }`: con serie no hay entradas (409 `Una herramienta con número de serie es una sola pieza. Da de alta otra herramienta.`); la salida no toca las prestadas (409 `Solo hay N pieza(s) sin prestar; las prestadas no se pueden dar de baja.`); total ≤100 000.

`api/Materiales` (mismos roles; reglas en `MaterialService.cs`):
- `GET ?texto=&estado=Disponible|PorAgotarse|Agotado` → `MaterialDto { id, codigo, nombre, unidadMedida, cantidadDisponible, cantidadMinima, estado, categoriaId?, categoria? }`; estado: `Agotado` si existencia ≤0, `PorAgotarse` si ≤ mínima, si no `Disponible`.
- `POST` alta: código obligatorio ≤20 (único sin distinguir mayúsculas, 409 `Ya existe un material con ese código.`), nombre ≤50, unidad ≤20, mínima 0 a 1 000 000, categoría que exista, cantidad inicial 0 a 1 000 000 (entra como movimiento). Orden: código, largo, nombre, unidad, mínima, categoría, inicial, repetido.
- `PUT {id}`: nombre, unidad, mínima, categoría (el código y la existencia no se editan).
- `POST {id}/Entradas { cantidad 1..1 000 000, observaciones ≤300 }`; la existencia no pasa de 1 000 000.
- No hay salida manual ni historial de movimientos en la API (hueco anotado).

## Metas

- Opción de menú **"Inventario"** del SUPER_ADMIN → `Admin/Inventario`, después de "Áreas y jefes".
- Aviso fijo de vista de muestra.
- **Tarjetas de resumen (mía, extra de usuario)**: "Materiales por agotarse" y "Agotados" (al hacer clic filtran Materiales por ese estado), "Piezas prestadas" (filtra Herramientas con préstamos) y "Valor de reposición" total de las herramientas (solo informativo). Botones con número grande y texto; se calculan en el cliente con las listas.
- Pestañas `tablist` (como Catálogos): **Herramientas** y **Materiales**.
- Herramientas: buscador (nombre, marca o serie), filtros por área (Todas, Almacén general, cada área) y estado de herramienta; tabla con Nombre (y debajo, en letra chica, marca y serie, y "Categoría: …"), Piezas ("8 de 10 disponibles", con "2 prestadas"), Condición, Estado, Área, Valor de reposición, Acciones (**Editar**, **Altas y bajas**). Cambio del 2026-12-11: marca, serie y categoría eran columnas propias; con 9 columnas la tabla pedía 1121 px y "Acciones" quedaba cortada en laptops de 1280 a 1488 px. Modal de alta y edición; modal de altas y bajas (Alta o Baja con radios, cantidad, motivo), con las reglas de la serie y de las prestadas explicadas antes de enviar.
- Materiales: buscador (código o nombre), chips de estado (Todos, Disponibles, Por agotarse, Agotados); tabla con Código, Nombre, Existencia (con unidad), Mínimo, Estado (texto, no solo color), Categoría, Acciones (**Editar**, **Registrar entrada**). Modal de alta y edición (código solo al crear); modal de entrada (cantidad, observaciones) que muestra la existencia actual y cómo quedará.
- **Exportar CSV (mía, extra de usuario)** de lo que se ve en la pestaña actual, con encabezados en español, separador coma, UTF-8 con BOM (Excel) y celdas que empiezan con `= + - @` precedidas de `'` (inyección de fórmulas).
- Validaciones con los mensajes y el orden de la API, en lógica pura probada con `node --test`; datos de ejemplo en memoria con marcas `// CONECTAR:`.

## Fuera

Préstamos (los gestiona el Encargado en su pantalla; el administrador la verá ahí), historial de movimientos y salida manual de material (la API no los tiene: hueco), compras recibidas (su propia pantalla), conexión.

## Enfoques considerados

- **A. Una pantalla con pestañas Herramientas/Materiales y tarjetas de resumen (elegido, mío)**: un solo lugar para el inventario, como Catálogos.
- B. Dos opciones de menú: más directo, pero el menú del administrador ya crece con Compras, Reportes y Bitácora.

## Reglas de la casa y lecciones

Las de Áreas y Catálogos (textContent, aria-disabled, bootstrap en funciones, raíz propia, regiones presentes y vacías con tabindex si se enfocan, sin maxlength donde la API recorta, modalListo/guardando, unaALaVez sin argumentos, nombres `inventario.js` / `PantallaInventario.js`, foco a destino visible, aviso limpio al empezar). Números y dinero con `toLocaleString('es-MX')`; `type="number"` con `inputmode` y `step` adecuados; fecha con `type="date"` y `max` = hoy.

## Para quien construye

Nombres de archivos y clases, y los datos de ejemplo: unas 10 herramientas (una con serie, alguna con piezas prestadas, una con 0 piezas, varias áreas y el almacén general) y unos 12 materiales (2 por agotarse, 1 agotado), con las categorías, condiciones, estados y áreas de los ejemplos de Catálogos y Áreas.
