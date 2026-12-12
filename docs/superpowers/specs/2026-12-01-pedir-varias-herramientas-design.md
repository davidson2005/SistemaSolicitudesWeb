# Pedir varias herramientas en un mismo pedido: diseño corto

Fecha: 2026-12-01. Cambio sobre "Mis herramientas" del técnico (`a10119b`..`87d81fe`). David señaló el 2026-12-01 que el modal solo deja pedir una herramienta a la vez y que una orden puede llevar varias. Se verificó: la API acepta una herramienta por petición (`POST api/Prestamos`, `PedirHerramientaDto`), pero admite muchas peticiones para la misma orden (el único límite es una petición pendiente por herramienta y orden). David aprobó el 2026-12-01 la opción de varias líneas en el modal con una petición por herramienta. No hace falta cambiar la API.

## Intención

El técnico elige una orden y arma la lista de herramientas que necesita, cada una con su cantidad, y la envía de una vez. Hoy tiene que abrir y llenar el modal una vez por herramienta.

## Metas

1. En el modal: la orden (una sola) y debajo una lista de líneas. Cada línea es una herramienta con su cantidad. Se agregan con un botón "Agregar herramienta" (igual que el material en "Terminar trabajo") y se quitan con "Quitar".
2. "Enviar pedido" manda una petición `POST api/Prestamos` por línea, una tras otra, sin esperar a que todas salgan bien: un fallo no detiene las demás.
3. Todas salieron bien: el modal se cierra y la pantalla avisa `Petición enviada. El Encargado la entregará.` (una línea) o `N peticiones enviadas. El Encargado las entregará.`
4. Alguna falló: el modal sigue abierto con solo las líneas que fallaron, y el aviso dice cuántas salieron y por qué falló cada una, con el mensaje de la API (por ejemplo `1 de 3 peticiones enviadas. No se pudo pedir Taladro: Esa herramienta ya está pedida en esta orden y espera la entrega.`). La lista de préstamos y las opciones se recargan.
5. Reglas de las líneas, revisadas en el navegador antes de mandar y con los mismos límites de la API: de 1 a 30 líneas; cantidad entera mayor a cero, sin pasar de las piezas disponibles ni de 1000; sin repetir la misma herramienta en el pedido (se suman sus piezas en una sola línea).
6. Una herramienta elegida o una cantidad escrita sin agregar no se pierde en silencio: el envío avisa `Tienes una herramienta sin agregar: pulsa "Agregar herramienta" o bórrala.` Enter en la cantidad agrega la línea y no envía.

## No metas

- Endpoint nuevo que reciba la lista completa y la guarde toda o nada (descartado: cuesta cambiar la API y la lógica de piezas, y cada petición se entrega o se rechaza por separado de todos modos).
- Pedir para varias órdenes a la vez.
- Cambios en la API o en otras pantallas.

## Antimetas

- Mandar el pedido dos veces (doble clic, Enter repetido): sigue siendo una sola tanda de peticiones (`unaALaVez`).
- Pedir dos veces lo mismo por un fallo a medias: al fallar algunas, las que salieron bien se quitan de la lista y no se reenvían.
- Perder lo elegido por un fallo de red o un 409: las líneas que fallaron se conservan.
- Texto de la API interpretado como HTML.

## Opciones

- **A. Varias líneas en el modal, una petición por herramienta** (elegida): sin tocar la API, mismo patrón que el material de "Terminar trabajo".
- **B. Endpoint que reciba la lista y la guarde toda o nada**: descartada, ver "No metas".

## Diseño

Rutas dentro de `SistemaSolicitudesWeb\`.

- `wwwroot\js\Tecnico\herramientas.js` (lógica pura, con pruebas): `validarPedido` cambia de una herramienta a una lista de líneas; se agregan `validarLineas`, `leerCantidad` y `resumenDelEnvio`.
- `Views\Tecnico\MisHerramientas.cshtml`: el modal gana la lista de líneas y el botón "Agregar herramienta"; la herramienta y la cantidad dejan de ser `required` (con la lista armada, el navegador no debe bloquear el envío por los campos de la línea en curso).
- `wwwroot\js\Tecnico\PedirHerramienta.js`: arma la lista, valida, envía una petición por línea en orden y deja solo las que fallaron.
- Pruebas: `Js\herramientas.test.js` e `IntegracionWebTests.cs`.

## Llamadas que hizo Claude (David puede corregirlas)

- Un fallo no detiene las demás líneas (cada herramienta se entrega o se rechaza por separado).
- Tope de 30 líneas, como el material de "Terminar trabajo".
- El aviso de éxito parcial va dentro del aviso del modal (no en la región de la pantalla de atrás) para que se lea junto a los fallos.

## Para el constructor

Decide él: textos menores de los avisos, estilos de la lista (reutiliza `TE-Usados`) y nombres internos.
