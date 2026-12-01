// Lógica pura de "Mis herramientas" del técnico: textos de estado, opciones del modal y la validación del pedido, que repite los límites de la
// API para no mandar nada inválido. Se corre con: node --test SistemaSolicitudes.Tests/Web/Js
const test = require('node:test');
const assert = require('node:assert/strict');
const { textoEstado, notaDe, mensajeConMotivo, opcionesHerramientas, opcionesOrdenes, validarPedido, cuerpoPedido, MAXIMO_CANTIDAD } =
    require('../../../SistemaSolicitudesWeb/wwwroot/js/Tecnico/herramientas.js');

const herramienta = (extra = {}) => ({ id: 5, nombre: 'Taladro', marca: 'Bosch', estado: 'Activa', disponibles: 3, ...extra });
const pedido = (extra = {}) => ({ numControl: 12, codHerramientas: 5, cantidad: '2', disponibles: 3, ...extra });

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
    assert.deepEqual(opcionesHerramientas(lista), [{ id: 5, texto: 'Taladro (Bosch) · 3 disponibles', disponibles: 3 }]);
    assert.deepEqual(opcionesHerramientas([]), []);
    assert.deepEqual(opcionesHerramientas(null), []);
});

test('opcionesHerramientas omite los paréntesis sin marca y usa el singular con una pieza', () => {
    assert.equal(opcionesHerramientas([herramienta({ marca: '', disponibles: 1 })])[0].texto, 'Taladro · 1 disponible');
});

test('opcionesOrdenes arma el texto con el folio y el servicio', () => {
    assert.deepEqual(opcionesOrdenes([{ numControl: 12, tipoServicio: 'Aire' }, { numControl: 13 }]),
        [{ numControl: 12, texto: '#12 · Aire' }, { numControl: 13, texto: '#13' }]);
    assert.deepEqual(opcionesOrdenes(null), []);
});

// ---- Validación del pedido ----

test('validarPedido acepta un pedido completo', () => {
    assert.equal(validarPedido(pedido()), null);
    assert.equal(validarPedido(pedido({ cantidad: '3' })), null);
});

test('validarPedido pide la orden y la herramienta', () => {
    for (const vacio of ['', 0, '0', null, undefined])
        assert.equal(validarPedido(pedido({ numControl: vacio })), 'Elige la orden para la que pides la herramienta.', String(vacio));
    for (const vacio of ['', 0, null, undefined])
        assert.equal(validarPedido(pedido({ codHerramientas: vacio })), 'Elige la herramienta.', String(vacio));
});

test('validarPedido rechaza una cantidad que no es un entero mayor a cero', () => {
    for (const mala of ['', '0', '-1', '2.5', '1e2', 'abc', ' ', null, undefined])
        assert.equal(validarPedido(pedido({ cantidad: mala })), 'La cantidad debe ser un número entero mayor a cero.', String(mala));
});

test('validarPedido rechaza más piezas que las disponibles o que el máximo de la API', () => {
    assert.equal(validarPedido(pedido({ cantidad: '4', disponibles: 3 })), 'Solo hay 3 pieza(s) disponibles.');
    assert.equal(MAXIMO_CANTIDAD, 1000);
    assert.equal(validarPedido(pedido({ cantidad: '1001', disponibles: 5000 })), 'La cantidad no puede pasar de 1000.');
    assert.equal(validarPedido(pedido({ cantidad: '1000', disponibles: 5000 })), null);
});

test('cuerpoPedido manda los tres campos como números', () => {
    assert.deepEqual(cuerpoPedido({ numControl: '12', codHerramientas: '5', cantidad: ' 2 ' }), { numControl: 12, codHerramientas: 5, cantidad: 2 });
});
