# Compras recibidas (SUPER_ADMIN y jefe ejecutor), vista sin conectar

Fecha: 2026-12-10. David pidió terminar todas las vistas por mi cuenta y agregar opciones útiles para quien la usa. Decisiones "(mía)".

## Intención

Registrar en el almacén lo que llegó de una compra (la compra la hace Recursos Materiales; el sistema solo registra la recepción, RF-034) para que sume al inventario con su movimiento, y consultar las compras recibidas. Pedido del profesor ("las compras se agregan al inventario"). Vista **real con datos de ejemplo, sin conectar**.

## Lo que la API ofrece (`api/Compras`, SUPER_ADMIN y JEFE_EJECUTOR; `CompraService.cs`)

- `GET ?desde=&hasta=&texto=&pagina=&tamanoPagina=` → página de `CompraResumenDto { id, fechaRecepcion, proveedor, numeroFactura, numeroOrdenCompra?, numControl?, partidas, total? }`; 400 `La fecha inicial no puede ser posterior a la final.`; texto busca en proveedor, factura y orden de compra; 10 por página (máximo 50).
- `GET {id}` → `CompraDetalleDto { …, observaciones?, registradaPor, fechaRegistro, partidas[{ tipo Material|Herramienta, articuloId, codigo, nombre, unidadOMarca?, cantidad, costoUnitario?, importe? }], total? }`; 404 `No existe la compra {id}.`
- `POST` `RegistrarCompraDto { fechaRecepcion, proveedor, numeroFactura, numeroOrdenCompra?, numControl?, observaciones?, partidas[{ materialId? | codHerramientas?, cantidad, costoUnitario? }] }` → detalle. Validación, en orden: fecha (`Indica la fecha de recepción.`, `La fecha de recepción no puede ser futura.`, `La fecha de recepción no puede ser de hace más de un año.`), proveedor obligatorio ≤100, factura obligatoria ≤30, orden de compra ≤30, observaciones ≤300, orden de trabajo que exista y no esté cancelada; partidas: 1 a 50 (`Agrega al menos una partida.`, `Una compra lleva como máximo 50 partidas.`), cada una de un material o de una herramienta, cantidad 1 a 1 000 000, costo opcional > 0 con 2 decimales ≤ 9 999 999 999.99; artículos que existan, sin repetir (`El material {código} {nombre} se repite: júntalo en una sola partida.`), material ≤1 000 000 de existencia, herramienta sin serie, no "Dada de baja" y ≤100 000 piezas; factura repetida del mismo proveedor → 409 `Esa factura de ese proveedor ya está registrada (compra {id}).`
- Las compras no se editan ni se borran (triggers).

## Metas

- Opción de menú **"Compras recibidas"** del SUPER_ADMIN → `Admin/Compras`, tras "Inventario". (El jefe ejecutor la tendrá en su menú con la misma vista, en su tramo.)
- Aviso de vista de muestra.
- Lista con filtros: desde, hasta (fechas), buscador (proveedor, factura u orden de compra); tabla Fecha, Proveedor, Factura, Orden de compra, Orden de trabajo, Partidas, Total; paginación de 10; **Ver** abre el detalle en un modal con sus partidas, importes, total, quién la registró y cuándo.
- **Registrar compra** en un modal grande: encabezado (fecha, hoy por omisión, con `min` hace un año y `max` hoy; proveedor con `datalist` de los proveedores ya usados (mía); factura; orden de compra; orden de trabajo; observaciones) y partidas: botón "Agregar partida" que añade una fila con tipo (Material/Herramienta), artículo (lista con los válidos: herramientas sin serie y no dadas de baja), cantidad, costo unitario opcional, importe calculado y "Quitar". Debajo: **total en vivo** y, por partida, la **existencia que quedará** ("Quedarán 33 pieza") (mías).
- **Aviso anticipado de factura repetida** (mía): al escribir proveedor y factura, si ya existe se avisa en el campo antes de enviar.
- Validación en el orden de la API en lógica pura probada; datos de ejemplo en memoria (compras, materiales y herramientas con los nombres del ejemplo de Inventario, órdenes de trabajo de ejemplo) con marcas `// CONECTAR:`.

## Fuera

Editar o borrar compras (la API no lo permite: se dice en la pantalla), requisición, orden de compra y pago (los hace otra área), conexión.

## Enfoques considerados

- **A. Lista con detalle en modal y registro en un modal grande (elegido, mío)**: la lista es lo que más se consulta; registrar es ocasional.
- B. Registro en una página aparte: más espacio para muchas partidas, pero rompe la navegación sin recarga del menú.

## Reglas de la casa y lecciones

Las de las pantallas anteriores (textContent, regiones presentes, sin maxlength donde la API recorta, modalListo/guardando, unaALaVez sin argumentos, nombres `compras.js` / `PantallaCompras.js`, foco visible, fecha local para "hoy", números con NaN cuando están vacíos). Las filas de partidas se agregan con `createElement`; quitar una mueve el foco a la anterior o al botón "Agregar partida".
