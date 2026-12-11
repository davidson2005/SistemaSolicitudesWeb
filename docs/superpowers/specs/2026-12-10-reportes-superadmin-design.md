# Reportes (SUPER_ADMIN), vista sin conectar — Diseño

Fecha: 2026-12-10. Encargo de David: terminar todas las vistas que faltan, sin conectar, con lo que un administrador agradecería tener.

## Para qué

El profesor pidió reportes por edificio (revisión del 2026-12-08). La API ya tiene `api/Reportes/{Ordenes|Prestamos|Materiales}` (RF-019) para SUPER_ADMIN y JefeEjecutor, con JSON o `formato=pdf`. Falta la pantalla.

## Qué hace

- Tres reportes en pestañas: **Órdenes de trabajo**, **Préstamos de herramientas** y **Consumo de materiales**.
- Filtros: desde, hasta, estado (los de `EstadoOrden` para órdenes y materiales; los de `EstadoPrestamo` para préstamos), técnico, área, edificio y lugar (la lista de lugares es la del edificio elegido; sin edificio, deshabilitada).
- **Atajos de rango** (extra): "Últimos 30 días", "Este mes", "Mes pasado" y "Este año" (del 1 de enero a hoy).
- "Generar reporte" muestra: título, periodo, filtros aplicados (como chips), quién y cuándo lo generó, **totales en tarjetas** y la tabla con las columnas del reporte.
- **Buscar dentro del reporte** (extra), sin volver a pedirlo.
- **Exportar CSV** (extra, en el cliente, mismas reglas anti fórmula que Inventario) e **Imprimir** (hoja de estilos de impresión: solo el reporte).
- **Descargar PDF**: en la vista de muestra queda deshabilitado con la nota "Se activa al conectar con la API" (`CONECTAR: GET api/Reportes/{tipo}?...&formato=pdf`).
- "Limpiar filtros" vuelve a los últimos 30 días sin filtros.

## Reglas copiadas de ReporteService

- Sin fechas: hasta = hoy; desde = hasta − 30 días. Sin "desde" con "hasta": desde = hasta − 30.
- "La fecha inicial no puede ser posterior a la final."
- "El rango no puede pasar de 366 días." (diferencia en días > 366).
- "El estado no es válido." (no alcanzable con la lista, pero la fuente lo valida).
- Edificio y lugar a la vez: "El lugar no es de ese edificio."
- Más de 2000 filas: "El reporte tiene {n} filas y el máximo es 2000. Acota el rango de fechas o agrega un filtro."
- Columnas, filas (fechas dd/MM/yyyy, dinero es-MX, "—", "Sin asignar") y totales con el mismo texto que el servicio.
- Nombre del PDF: `reporte-{titulo sin acentos ni "reporte-de-"}-{yyyyMMdd}-{yyyyMMdd}.pdf`; el CSV usa el mismo nombre con `.csv`.

## Fuera

Conectar a la API; gráficas; guardar reportes favoritos.

## Hecho a mi criterio

Pestañas en vez de un selector (son tres y se cambian seguido); el reporte se genera al pulsar el botón, no al cambiar cada filtro (como la API, que es costosa); los atajos llenan las fechas y generan.
