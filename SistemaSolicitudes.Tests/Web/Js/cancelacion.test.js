// Pruebas de la lógica de "Cancelar solicitud" en "Mis solicitudes". Se corren con: node --test SistemaSolicitudes.Tests/Web/Js
const test = require('node:test');
const assert = require('node:assert/strict');
const { sePuedeCancelar, textoCancelada, rutaCancelar, focoAlCerrar, ejecutar, debeRecargar, mensajeDeFallo, TEXTO_ENVIANDO, TIEMPO_LIMITE_MS } = require('../../../SistemaSolicitudesWeb/wwwroot/js/Solicitante/cancelacion.js');

test('se puede cancelar solo por aprobar o pendiente', () => {
    assert.equal(sePuedeCancelar('PorAprobar'), true);
    assert.equal(sePuedeCancelar('Pendiente'), true);
    // La API manda el nombre exacto del enum: otro estado, uno vacío o con otras mayúsculas no ofrece el botón
    for (const e of ['Aceptada', 'Rechazada', 'Cancelada', '', null, undefined, 'porAprobar'])
        assert.equal(sePuedeCancelar(e), false, String(e));
});

test('el texto de éxito lleva el folio', () => {
    assert.equal(textoCancelada('SOL-26-004'), 'Solicitud SOL-26-004 cancelada.');
});

test('la ruta del proxy lleva el folio codificado', () => {
    assert.equal(rutaCancelar('SOL-26-004'), '/Proxy/Solicitudes/SOL-26-004/Cancelar');
    assert.equal(rutaCancelar('A/B'), '/Proxy/Solicitudes/A%2FB/Cancelar');
});

// Al cerrar el detalle el foco vuelve a la página; las filas pudieron volver a dibujarse mientras el modal estaba abierto
const nodo = (texto, conectado = true) => ({ textContent: texto, isConnected: conectado });

test('el foco vuelve al folio que abrió el detalle si sigue en la página, sin mover la vista', () => {
    const boton = nodo('SOL-26-004');
    assert.deepEqual(focoAlCerrar({ disparador: boton, aviso: nodo(''), folios: [], folio: 'SOL-26-004', respaldo: nodo('') }),
        { elemento: boton, preventScroll: true });
});

test('tras cancelar el foco va al aviso de éxito y la vista se mueve para que se vea', () => {
    const aviso = nodo('Solicitud SOL-26-004 cancelada.');
    assert.deepEqual(focoAlCerrar({ disparador: aviso, aviso, folios: [], folio: 'SOL-26-004', respaldo: nodo('') }),
        { elemento: aviso, preventScroll: false });
});

test('si la fila se volvió a dibujar (409 o 404 al cancelar) el foco va al botón nuevo del mismo folio', () => {
    const nuevo = nodo('SOL-26-004');
    const folios = [nodo('SOL-26-005'), nuevo];
    assert.deepEqual(focoAlCerrar({ disparador: nodo('SOL-26-004', false), aviso: nodo(''), folios, folio: 'SOL-26-004', respaldo: nodo('') }),
        { elemento: nuevo, preventScroll: true });
});

test('si el folio ya no está en la lista el foco va al respaldo (la tabla), nunca a body', () => {
    const tabla = nodo('');
    assert.deepEqual(focoAlCerrar({ disparador: nodo('SOL-26-004', false), aviso: nodo(''), folios: [nodo('SOL-26-005')], folio: 'SOL-26-004', respaldo: tabla }),
        { elemento: tabla, preventScroll: true });
    assert.deepEqual(focoAlCerrar({ disparador: null, aviso: nodo(''), folios: [], folio: null, respaldo: tabla }),
        { elemento: tabla, preventScroll: true });
});

// ---- Envío: separa el resultado de la petición de lo que la pantalla hace después ----
const espia = () => { const f = (...a) => { f.llamadas.push(a); }; f.llamadas = []; return f; };

test('ejecutar: si la API responde bien llama solo a alExito', async () => {
    const alExito = espia(), alFallo = espia();
    await ejecutar({ enviar: async () => null, vigente: () => true, alExito, alFallo });
    assert.equal(alExito.llamadas.length, 1);
    assert.equal(alFallo.llamadas.length, 0);
});

test('ejecutar: si la API falla llama solo a alFallo con el error', async () => {
    const alExito = espia(), alFallo = espia();
    const error = Object.assign(new Error('ya no'), { status: 409 });
    await ejecutar({ enviar: async () => { throw error; }, vigente: () => true, alExito, alFallo });
    assert.equal(alExito.llamadas.length, 0);
    assert.deepEqual(alFallo.llamadas, [[error]]);
});

test('ejecutar: un fallo de la pantalla después de cancelar bien no se informa como "no se pudo cancelar"', async () => {
    const alFallo = espia();
    const roto = new Error('fallo de la pantalla');
    await assert.rejects(
        ejecutar({ enviar: async () => null, vigente: () => true, alExito: () => { throw roto; }, alFallo }),
        e => e === roto);
    assert.equal(alFallo.llamadas.length, 0);
});

test('ejecutar: si la persona ya salió de la pantalla no se toca nada, salga bien o mal', async () => {
    const alExito = espia(), alFallo = espia();
    await ejecutar({ enviar: async () => null, vigente: () => false, alExito, alFallo });
    await ejecutar({ enviar: async () => { throw new Error('x'); }, vigente: () => false, alExito, alFallo });
    assert.equal(alExito.llamadas.length + alFallo.llamadas.length, 0);
});

test('mientras sale la petición el botón dice "Cancelando…" y hay un tiempo límite de 30 segundos', () => {
    assert.equal(TEXTO_ENVIANDO, 'Cancelando…');
    assert.equal(TIEMPO_LIMITE_MS, 30000);
});

test('se recarga el detalle tras 404, 409 o un tiempo límite vencido (la cancelación pudo haber llegado)', () => {
    assert.equal(debeRecargar({ status: 404 }), true);
    assert.equal(debeRecargar({ status: 409 }), true);
    assert.equal(debeRecargar(new DOMException('sin respuesta', 'TimeoutError')), true);
    assert.equal(debeRecargar({ status: 400 }), false);
    assert.equal(debeRecargar(new Error('Sin conexión con el servidor, intenta más tarde.')), false);
});

test('el mensaje del fallo: el de la API, uno claro si venció el tiempo y uno general si no hay', () => {
    assert.equal(mensajeDeFallo(Object.assign(new Error('Solo se pueden cancelar solicitudes por aprobar o pendientes.'), { status: 409 })),
        'Solo se pueden cancelar solicitudes por aprobar o pendientes.');
    assert.equal(mensajeDeFallo(new DOMException('sin respuesta', 'TimeoutError')),
        'El servidor no respondió a tiempo. Revisa abajo si la solicitud quedó cancelada.');
    assert.equal(mensajeDeFallo(new Error('')), 'No se pudo cancelar la solicitud.');
});
