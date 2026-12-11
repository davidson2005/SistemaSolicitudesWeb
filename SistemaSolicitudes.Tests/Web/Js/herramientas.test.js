// Lógica pura de "Mis herramientas" del técnico: textos de estado, opciones del modal y la validación del pedido, que repite los límites de la
// API para no mandar nada inválido. Se corre con: node --test SistemaSolicitudes.Tests/Web/Js
const test = require('node:test');
const assert = require('node:assert/strict');
const { textoEstado, notaDe, mensajeConMotivo, opcionesHerramientas, textoDisponibles, opcionesOrdenes, leerCantidad, validarLineas, validarPedido, anuncioDeLinea, resumenDelEnvio, cuerpoPedido, MAXIMO_CANTIDAD, MAXIMO_LINEAS } =
    require('../../../SistemaSolicitudesWeb/wwwroot/js/Tecnico/herramientas.js');

const herramienta = (extra = {}) => ({ id: 5, nombre: 'Taladro', marca: 'Bosch', estado: 'Activa', disponibles: 3, ...extra });
const linea = (extra = {}) => ({ codHerramientas: 5, nombre: 'Taladro', cantidad: 2, disponibles: 3, ...extra });

// ---- Textos ----

test('textoEstado dice el estado en palabras de la persona y no muestra el nombre del enum', () => {
    assert.equal(textoEstado('Solicitada'), 'Pedida, esperando al almacén');
    assert.equal(textoEstado('Prestada'), 'En uso');
    for (const igual of ['Devuelta', 'Rechazada', 'Perdida', 'Cobrada'])
        assert.equal(textoEstado(igual), igual);
    for (const raro of ['Nuevo', undefined, null, '', 'constructor'])
        assert.equal(textoEstado(raro), 'En seguimiento', String(raro));
});

test('notaDe muestra el motivo del rechazo y el monto cobrado, y nada más', () => {
    assert.equal(notaDe({ estado: 'Rechazada', observaciones: 'En reparación' }), 'Motivo: En reparación');
    assert.equal(notaDe({ estado: 'Rechazada', observaciones: null }), '');
    assert.equal(notaDe({ estado: 'Cobrada', montoCobrado: 1500.5 }), 'Cobrado: $1,500.50');
    assert.equal(notaDe({ estado: 'Perdida', montoCobrado: 1500.5 }), 'Cobrado: $1,500.50');
    assert.equal(notaDe({ estado: 'Cobrada', montoCobrado: null }), '');
    assert.equal(notaDe({ estado: 'Prestada', observaciones: 'Nota', montoCobrado: 10 }), '');
});

test('notaDe ignora un motivo de rechazo en blanco', () => {
    assert.equal(notaDe({ estado: 'Rechazada', observaciones: '   ' }), '');
    assert.equal(notaDe({ estado: 'Rechazada', observaciones: '  En reparación  ' }), 'Motivo: En reparación');
});

test('mensajeConMotivo conserva el motivo del fallo cuando llega un aviso nuevo', () => {
    assert.equal(mensajeConMotivo('Esa herramienta ya está pedida.', 'No hay herramientas disponibles por ahora.'),
        'Esa herramienta ya está pedida. No hay herramientas disponibles por ahora.');
    for (const sinMotivo of ['', '   ', null, undefined])
        assert.equal(mensajeConMotivo(sinMotivo, 'Aviso'), 'Aviso', String(sinMotivo));
});

// ---- Opciones del modal ----

test('opcionesHerramientas deja solo las activas con piezas disponibles', () => {
    const lista = [herramienta(), herramienta({ id: 6, disponibles: 0 }), herramienta({ id: 7, estado: 'Baja', disponibles: 2 })];
    assert.deepEqual(opcionesHerramientas(lista), [{ id: 5, texto: 'Taladro (Bosch) · 3 disponibles', disponibles: 3, pedidas: 0 }]);
    assert.deepEqual(opcionesHerramientas([]), []);
    assert.deepEqual(opcionesHerramientas(null), []);
});

test('opcionesHerramientas omite los paréntesis sin marca y usa el singular con una pieza', () => {
    assert.equal(opcionesHerramientas([herramienta({ marca: '', disponibles: 1 })])[0].texto, 'Taladro · 1 disponible');
});

test('opcionesHerramientas lleva las piezas ya pedidas por entregar (0 si la API no las manda)', () => {
    assert.equal(opcionesHerramientas([herramienta({ pedidas: 2 })])[0].pedidas, 2);
    assert.equal(opcionesHerramientas([herramienta()])[0].pedidas, 0);
});

test('textoDisponibles avisa cuántas piezas ya están pedidas sin entregar', () => {
    assert.equal(textoDisponibles({ disponibles: 3, pedidas: 0 }), '3 piezas disponibles');
    assert.equal(textoDisponibles({ disponibles: 1 }), '1 pieza disponible');
    assert.equal(textoDisponibles({ disponibles: 3, pedidas: 2 }), '3 piezas disponibles · 2 ya pedidas, sin entregar.');
    assert.equal(textoDisponibles(null), '');
});

test('textoDisponibles advierte cuando lo pedido más lo que se va a pedir pasa lo disponible (sin cantidad cuenta 1)', () => {
    const aviso = ': si se entregan antes, puede no alcanzar.';
    assert.equal(textoDisponibles({ disponibles: 1, pedidas: 1 }), '1 pieza disponible · 1 ya pedida, sin entregar: si se entrega antes, puede no alcanzar.');
    assert.equal(textoDisponibles({ disponibles: 2, pedidas: 3 }), '2 piezas disponibles · 3 ya pedidas, sin entregar' + aviso);
    assert.equal(textoDisponibles({ disponibles: 3, pedidas: 2 }, 1), '3 piezas disponibles · 2 ya pedidas, sin entregar.');
    assert.equal(textoDisponibles({ disponibles: 3, pedidas: 2 }, 2), '3 piezas disponibles · 2 ya pedidas, sin entregar' + aviso);
    assert.equal(textoDisponibles({ disponibles: 3, pedidas: 2 }, NaN), '3 piezas disponibles · 2 ya pedidas, sin entregar.');
    assert.equal(textoDisponibles({ disponibles: 3, pedidas: 0 }, 5), '3 piezas disponibles');
});

test('opcionesOrdenes arma el texto con el folio y el servicio', () => {
    assert.deepEqual(opcionesOrdenes([{ numControl: 12, tipoServicio: 'Aire' }, { numControl: 13 }]),
        [{ numControl: 12, texto: '#12 · Aire' }, { numControl: 13, texto: '#13' }]);
    assert.deepEqual(opcionesOrdenes(null), []);
});

// ---- Validación del pedido (varias líneas) ----

test('leerCantidad devuelve el entero si el texto son solo dígitos y NaN en cualquier otro caso', () => {
    assert.equal(leerCantidad('2'), 2);
    assert.equal(leerCantidad(' 12 '), 12);
    assert.equal(leerCantidad('0'), 0);
    for (const mala of ['', '-1', '2.5', '1e2', 'abc', ' ', null, undefined])
        assert.ok(Number.isNaN(leerCantidad(mala)), String(mala));
});

test('validarLineas acepta líneas válidas y no opina de la lista vacía', () => {
    assert.equal(validarLineas([linea()]), null);
    assert.equal(validarLineas([linea(), linea({ codHerramientas: 6, nombre: 'Llave' })]), null);
    assert.equal(validarLineas([]), null);
});

test('validarLineas limita el pedido a 30 líneas', () => {
    const lineas = n => Array.from({ length: n }, (_, i) => linea({ codHerramientas: i + 1 }));
    assert.equal(validarLineas(lineas(30)), null);
    assert.equal(validarLineas(lineas(31)), 'Un pedido no puede llevar más de 30 herramientas.');
    assert.equal(MAXIMO_LINEAS, 30);
});

test('validarLineas rechaza una cantidad que no es un entero mayor a cero', () => {
    for (const mala of [NaN, 0, -1, 2.5])
        assert.equal(validarLineas([linea({ cantidad: mala })]), 'La cantidad debe ser un número entero mayor a cero.', String(mala));
});

test('validarLineas rechaza la misma herramienta dos veces', () => {
    assert.equal(validarLineas([linea(), linea({ cantidad: 1 })]), 'No repitas la misma herramienta: suma sus piezas en una sola línea.');
});

test('validarLineas rechaza más piezas que las disponibles o que el máximo de la API', () => {
    assert.equal(validarLineas([linea({ cantidad: 4, disponibles: 3 })]), 'Solo hay 3 pieza(s) disponibles de Taladro.');
    assert.equal(MAXIMO_CANTIDAD, 1000);
    assert.equal(validarLineas([linea({ cantidad: 1001, disponibles: 5000 })]), 'La cantidad no puede pasar de 1000.');
    assert.equal(validarLineas([linea({ cantidad: 1000, disponibles: 5000 })]), null);
});

test('validarPedido pide la orden y al menos una herramienta', () => {
    assert.equal(validarPedido(12, [linea()]), null);
    assert.equal(validarPedido('12', [linea()]), null);
    for (const vacio of ['', 0, '0', null, undefined])
        assert.equal(validarPedido(vacio, [linea()]), 'Elige la orden para la que pides la herramienta.', String(vacio));
    assert.equal(validarPedido(12, []), 'Agrega al menos una herramienta.');
});

test('validarPedido revisa las líneas con las reglas de validarLineas', () => {
    assert.equal(validarPedido(12, [linea(), linea()]), 'No repitas la misma herramienta: suma sus piezas en una sola línea.');
    assert.equal(validarPedido(12, [linea({ cantidad: 9 })]), 'Solo hay 3 pieza(s) disponibles de Taladro.');
});

// ---- Anuncio para lectores de pantalla ----

test('anuncioDeLinea dice qué cambió en el pedido y cuántas herramientas lleva', () => {
    assert.equal(anuncioDeLinea('agregada', 'Taladro', 1), 'Agregaste Taladro al pedido. Llevas 1 herramienta.');
    assert.equal(anuncioDeLinea('agregada', 'Taladro', 3), 'Agregaste Taladro al pedido. Llevas 3 herramientas.');
    assert.equal(anuncioDeLinea('quitada', 'Taladro', 2), 'Quitaste Taladro del pedido. Llevas 2 herramientas.');
    assert.equal(anuncioDeLinea('quitada', 'Taladro', 1), 'Quitaste Taladro del pedido. Llevas 1 herramienta.');
    assert.equal(anuncioDeLinea('quitada', 'Taladro', 0), 'Quitaste Taladro del pedido. El pedido está vacío.');
});

// ---- Resumen del envío ----

test('resumenDelEnvio avisa cuando todo salió bien, en singular y en plural', () => {
    assert.deepEqual(resumenDelEnvio([{ nombre: 'Taladro', error: null }]), { todasOk: true, texto: 'Petición enviada. El Encargado la entregará.' });
    assert.deepEqual(resumenDelEnvio([1, 2, 3].map(n => ({ nombre: 'H' + n, error: null }))),
        { todasOk: true, texto: '3 peticiones enviadas. El Encargado las entregará.' });
});

test('resumenDelEnvio dice cuántas salieron y por qué falló cada una', () => {
    const resumen = resumenDelEnvio([
        { nombre: 'Taladro', error: null },
        { nombre: 'Llave', error: 'Esa herramienta ya está pedida en esta orden y espera la entrega.' },
        { nombre: 'Pinza', error: 'Sin piezas' }
    ]);
    assert.deepEqual(resumen, {
        todasOk: false,
        texto: '1 de 3 peticiones enviadas. No se pudo pedir Llave: Esa herramienta ya está pedida en esta orden y espera la entrega. No se pudo pedir Pinza: Sin piezas.'
    });
});

test('resumenDelEnvio no pone el prefijo cuando ninguna salió', () => {
    assert.deepEqual(resumenDelEnvio([{ nombre: 'Taladro', error: 'Sin piezas.' }]), { todasOk: false, texto: 'No se pudo pedir Taladro: Sin piezas.' });
    assert.deepEqual(resumenDelEnvio([{ nombre: 'A', error: 'Uno' }, { nombre: 'B', error: 'Dos.' }]),
        { todasOk: false, texto: 'No se pudo pedir A: Uno. No se pudo pedir B: Dos.' });
});

test('cuerpoPedido manda los tres campos como números', () => {
    assert.deepEqual(cuerpoPedido({ numControl: '12', codHerramientas: '5', cantidad: ' 2 ' }), { numControl: 12, codHerramientas: 5, cantidad: 2 });
});
