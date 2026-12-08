# Compras recibidas y reportes por edificio y lugar

Fecha: 2026-12-08. Rama `mejoras-arquitectura`. Origen: revisión del proyecto con el profesor (audio del 2026-12-08) y decisión de David ("si") sobre la propuesta.

## Por qué

En la revisión, el profesor pidió que el inventario se alimente de las compras: "esa compra que registras es la que se agrega luego a tu inventario", con número de artículo, descripción y cantidad. También pidió poder sacar los reportes filtrando por edificio y lugar, que es la razón de usar catálogos en vez de texto libre.

Hoy, la existencia de un material solo sube con una "entrada" suelta (`POST api/Materiales/{id}/Entradas`: un material, cantidad y observaciones). No se guarda de qué proveedor ni con qué factura llegó, no se pueden recibir varios artículos a la vez y las herramientas no entran por compra (solo con altas de piezas con motivo). Los reportes filtran por fechas, estado, técnico y área, pero no por edificio ni por lugar.

## Qué es y qué no es

En el TecNM la compra la hace otro departamento. El instructivo de compras del Tecnológico de Durango (ITD-AD-IT-01) describe esta cadena: requisición, orden de compra al proveedor, recepción contra factura, entrada al almacén y pago por Recursos Financieros. El SRS v3.0 deja fuera "el proceso de compra, los contratos y los pagos a proveedores". La parte del gasto que sí le toca al sistema (validación, visto bueno y partida con monto y cotización) ya está hecha en la autorización de gastos.

Por eso el sistema **registra la compra cuando llega al almacén de Mantenimiento**: qué llegó, de qué proveedor, con qué factura y, si se sabe, con qué orden de compra y para qué orden de trabajo. Al registrarla sube el inventario.

## Metas

1. Registrar una compra recibida con varias partidas (materiales y herramientas del catálogo). Cada partida suma existencias (materiales) o piezas (herramientas) y deja su movimiento de inventario ligado a la compra, todo junto o nada.
2. Consultar las compras (lista con filtros y detalle con sus partidas).
3. Filtrar los tres reportes (`api/Reportes/Ordenes|Prestamos|Materiales`) por edificio y por lugar de la falla.

## Fuera de alcance

- Requisiciones, aprobación de la compra, órdenes de compra generadas por el sistema, contratos y pagos: los hace Recursos Materiales y Financieros (SRS).
- Editar, cancelar o borrar una compra registrada. Es evidencia de inventario, igual que los movimientos (RNF-010). Un error de captura se corrige con los movimientos que ya existen: baja de piezas con motivo para herramientas. Para materiales no hay salida manual hoy; se documenta como riesgo.
- Dar de alta artículos nuevos desde la compra. El artículo debe existir antes en el catálogo (materiales o herramientas), que administra el SUPER_ADMIN. El profesor separa "quién agrega ese catálogo" de "las existencias".
- Pantallas web: la de compras irá con las pantallas del SUPER_ADMIN (y del jefe ejecutor). Este tramo es solo de la API.
- Reporte de compras en PDF. Puede venir después; la lista con filtros cubre la consulta.

## Lo que no puede pasar

- Que una compra deje el inventario a medias (unas partidas aplicadas y otras no).
- Que dos registros simultáneos sobre el mismo material pierdan una suma (el material y la herramienta tienen `Version` como token de concurrencia).
- Que una compra se modifique o se borre después de registrada, ni desde la API ni con la cuenta de la base.
- Que cambie el comportamiento de las entradas sueltas que ya existen.

## Formas consideradas

- **A. Ampliar la entrada suelta** con proveedor y factura. Sigue siendo un artículo por entrada; recibir una factura de 10 artículos serían 10 capturas con los mismos datos repetidos. Descartada.
- **B. Compra recibida con partidas (elegida).** Encabezado con los datos del documento y partidas con artículo y cantidad. Es lo que se recibe en la realidad: una factura con varios artículos.
- **C. Proceso de compra completo** (requisición, aprobación, orden de compra). Es trabajo de otro departamento y el SRS lo excluye. Descartada.

## Diseño

### Datos (Core e Infrastructure)

- **`Compra`** (`SistemaSolicitudesCore\Entidades\Inventario\Compra.cs`), encapsulada como `MovimientoInventario`: constructor privado y fábrica `Crear`, solo de creación. Campos:
  - `Id`
  - `FechaRecepcion` (fecha, sin hora; no puede ser futura)
  - `Proveedor` (nvarchar(100), obligatorio)
  - `NumeroFactura` (nvarchar(30), obligatorio: factura o remisión)
  - `NumeroOrdenCompra` (nvarchar(30), opcional)
  - `Num_Control` (int?, FK a `OrdenesDeTrabajo`, opcional: la orden para la que se compró)
  - `Observaciones` (nvarchar(300), opcional)
  - `UsuarioId` (quién la registró, FK `Restrict`)
  - `FechaRegistro` (fecha y hora del registro)
  - `Partidas`
- **`CompraPartida`**: `Id`, `CompraId` (FK `Restrict`, como `EvidenciasDictamen` hacia `Dictamenes`: SQL Server no permite un trigger INSTEAD OF DELETE en una tabla con borrado en cascada, ver `20261126235058_TriggersContraBorrado.cs`), `MaterialId` (int?) o `Cod_Herramientas` (int?), exactamente uno (CHECK), `Cantidad` (int, 1 a 1 000 000, CHECK > 0) y `CostoUnitario` (decimal(12,2)?, opcional; si viene, mayor que 0).
- **Índice único** en `Compras (Proveedor, NumeroFactura)`: la misma factura del mismo proveedor no se registra dos veces (un doble clic o un reintento inflaría el inventario para siempre, porque una compra no se edita ni se borra). SQL Server compara sin distinguir mayúsculas; el servicio guarda ambos textos sin espacios sobrantes.
- **`MovimientoInventario`** gana `CompraId` (int?, FK `Restrict`): el movimiento de entrada de cada partida apunta a su compra. Los movimientos anteriores quedan con null. Se llena por una fábrica o un parámetro nuevo; el setter sigue privado.
- **Triggers** `TR_Compras_Inmutable` y `TR_CompraPartidas_Inmutable` (INSTEAD OF UPDATE, DELETE), como `TR_DecisionesAutorizacion_Inmutable`, con su `HasTrigger` en la configuración. Se agregan a `docs\permisos-cuenta-api.sql` (negar UPDATE y DELETE).
- Migración `ComprasRecibidas`: dos tablas, columna `MovimientosInventario.CompraId`, triggers. No toca datos existentes.

### Reglas (Application: `SistemaSolicitudesApplication\Inventario\CompraService.cs`)

- **Quién:** registra y consulta el grupo nuevo `Rol.RegistranCompras = SuperAdmin + JefeEjecutor` (el jefe de Mantenimiento maneja el almacén, decisión de David del 2026-11-18). Las entradas sueltas siguen siendo solo del SUPER_ADMIN (RF-024), sin cambios.
- **Partidas:** de 1 a 50. Un mismo artículo no se repite en una compra (se suma la cantidad en una sola partida). Cada partida nombra un material o una herramienta que exista.
- **Herramientas:** no se reciben piezas de una herramienta "Dada de baja" ni de una con número de serie (es una pieza única: se da de alta sola, con su número). Las dos dan 400 con su mensaje.
- **Alta de herramientas con 0 piezas:** hoy `Herramienta.Crear` y `HerramientaService.CrearAsync` exigen al menos una pieza, y el alta deja su propia entrada. Así, una herramienta comprada por primera vez no podría recibirse en una compra sin contar dos veces sus piezas. Se permite dar de alta una herramienta **sin número de serie** con 0 piezas (sin movimiento), igual que un material con existencia inicial 0: primero el catálogo, después la compra trae las piezas. Con número de serie sigue siendo 1 pieza. Cambia RF-005 ("cantidad total de piezas" admite 0) y las pruebas que exigen al menos una pieza.
- **Compra repetida:** misma combinación de proveedor y factura que una ya registrada da 409 "Esa factura de ese proveedor ya está registrada (compra N)." Se revisa antes de guardar y el índice único lo respalda si dos llegan a la vez (`LlaveDuplicadaException` se convierte en el mismo 409).
- **Validaciones del encabezado:** `FechaRecepcion` no futura y no anterior a 1 año. Proveedor y factura con texto de verdad (no solo espacios) y dentro de su largo. `Num_Control`, si viene, de una orden que exista y no esté cancelada.
- **Al guardar:**
  - Por cada partida, `Material.Recibir` o `Herramienta.AgregarPiezas`, cada una con su movimiento de entrada ligado a la compra.
  - Más la compra y un registro de bitácora (entidad nueva `Compra`, acción `Compra registrada`, detalle con proveedor, factura y número de partidas).
  - Todo en una sola transacción.
  - Si otro proceso cambió un material o herramienta a la vez (`DbUpdateConcurrencyException`), se responde 409 "Otra persona cambió el inventario al mismo tiempo. Vuelve a registrar la compra." y no se guarda nada.
- **Respuestas:** 201 con la compra (detalle) al registrar; 400 con el primer error de validación, también cuando un artículo o la orden no existen (es un dato del cuerpo, como el edificio en `CrearSolicitud`); 403 si el rol no puede; 404 solo en `GET api/Compras/{id}` de una compra que no existe.

### API (`SolicitudesApiWeb\Controllers\ComprasController.cs`)

- `POST api/Compras`: `{ fechaRecepcion, proveedor, numeroFactura, numeroOrdenCompra?, numControl?, observaciones?, partidas: [{ materialId?, codHerramientas?, cantidad, costoUnitario? }] }`
- `GET api/Compras?desde&hasta&texto&pagina&tamanoPagina`. `texto` busca en proveedor, factura y orden de compra. Devuelve una página como las de solicitudes, más recientes primero; cada fila trae número de partidas y total (suma de cantidad × costo de las partidas con costo).
- `GET api/Compras/{id}`: encabezado, quién registró y partidas con código, nombre, unidad o marca del artículo, cantidad, costo unitario e importe.
- Se agrega `Compras` a `RutaProxy.Permitidos` (Web) para las pantallas futuras, y las tres rutas a `PermisosDeControladoresTests`.

### Reportes por edificio y lugar (`ReporteService`)

- `FiltroReporte` gana `EdificioId` y `LugarId` (int?). Filtran por `Solicitud.EdificioId` y `Solicitud.LugarId` en los tres reportes, igual que `AreaId`.
- El encabezado del reporte los nombra ("Edificio: Edificio B - Cómputo", "Lugar: Laboratorio de Redes").
- Un lugar que no es del edificio indicado da 400 ("El lugar no es de ese edificio"). Un id que no existe se muestra por su número, como hoy el área.
- Las solicitudes con lugar escrito en "Otro" no tienen `LugarId`: solo salen al filtrar por edificio. Se dice en el diccionario de datos.

### Documentación

`docs\diccionario-datos.md` y `.docx` (regenerado), `docs\modelo-bd.sql`, diagrama ER (de 24 a 26 tablas), `docs\permisos-cuenta-api.sql`, y una nota en el SRS: RF nuevo "registrar compras recibidas" (la entrada al almacén de lo comprado; el proceso de compra sigue fuera).

## Pruebas

- **Core:**
  - `Compra.Crear` valida el encabezado y las partidas (uno de los dos artículos, cantidad > 0, costo > 0 si viene).
  - El movimiento queda ligado a la compra.
- **Application:**
  - Registrar con materiales y herramientas suma existencias y piezas, deja un movimiento por partida con `CompraId` y deja la bitácora.
  - Cada validación tiene su caso: fecha futura, partidas vacías o más de 50, artículo repetido, artículo inexistente, herramienta dada de baja, orden cancelada o inexistente, textos vacíos o largos.
  - Un rol sin permiso no puede.
  - Conflicto de concurrencia: no guarda nada.
  - La lista filtra y pagina; el detalle trae las partidas.
  - Reportes: filtran por edificio y lugar, rechazan un lugar de otro edificio y nombran los filtros.
- Herramientas: alta con 0 piezas sin número de serie (sin movimiento), con número de serie sigue exigiendo 1; una partida con herramienta con número de serie da 400; la compra repetida da 409, también al chocar el índice.
- **Controladores:** roles de las rutas nuevas.
- **SQL Server (base temporal):**
  - Los triggers impiden UPDATE y DELETE en compras y partidas.
  - El CHECK rechaza una partida sin artículo o con los dos.
  - El índice único rechaza la misma factura del mismo proveedor.
  - Una compra con una partida inválida no deja nada aplicado.
- **Prueba de humo** (`Scripts\PruebaDeHumo.py`): una compra recibida y sus efectos.

## A criterio de quien lo construya

Nombres internos, orden de las tareas, el texto de mensajes no fijado aquí y la forma exacta de los DTO de lista y detalle.

## Riesgos que quedan a propósito

- Un material recibido por error no se puede sacar del almacén (no existe salida manual de materiales). Si hace falta, será un "ajuste de inventario" con motivo, en otro tramo.
- El costo unitario es opcional: el total de una compra solo suma las partidas con costo.
