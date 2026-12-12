// Pruebas de la lógica del avance de "Mis solicitudes". Se corren con: node --test SistemaSolicitudes.Tests/Web/Js
const test = require('node:test');
const assert = require('node:assert/strict');
const { calcular, textoOrden, textoDias } = require('../../../SistemaSolicitudesWeb/wwwroot/js/Solicitante/avance.js');

test('PorAprobar espera el visto bueno del jefe de área en el paso 1', () => {
    const r = calcular('PorAprobar', null);
    assert.deepEqual(r, { pasos: 4, actual: 1, texto: 'Esperando visto bueno de tu jefe de área', tono: 'espera' });
});

test('Pendiente espera a mantenimiento en el paso 2', () => {
    const r = calcular('Pendiente', null);
    assert.equal(r.actual, 2);
    assert.equal(r.texto, 'Esperando a mantenimiento');
    assert.equal(r.tono, 'espera');
});

test('Aceptada sin orden sigue en el paso 2 y avisa que falta la orden', () => {
    const r = calcular('Aceptada', null);
    assert.equal(r.actual, 2);
    assert.equal(r.texto, 'Aceptada, falta generar la orden');
    assert.equal(r.tono, 'info');
});

test('Aceptada con orden en curso está en el paso 3 con el texto de su estado', () => {
    const esperado = {
        PorAsignar: 'Esperando técnico',
        Asignada: 'Técnico asignado',
        EnDiagnostico: 'Técnico en revisión',
        EnProceso: 'En reparación',
        EnPausa: 'En pausa',
        FinalizadaTecnico: 'Trabajo terminado, falta el cierre'
    };
    for (const [estadoOrden, texto] of Object.entries(esperado)) {
        const r = calcular('Aceptada', estadoOrden);
        assert.equal(r.actual, 3, estadoOrden);
        assert.equal(r.texto, texto, estadoOrden);
        assert.equal(r.tono, 'info', estadoOrden);
    }
});

test('Aceptada con la orden Cerrada está terminada en el paso 4', () => {
    const r = calcular('Aceptada', 'Cerrada');
    assert.equal(r.actual, 4);
    assert.equal(r.texto, 'Terminada');
    assert.equal(r.tono, 'ok');
});

test('Aceptada con la orden Cancelada no avanza y es de tono alto', () => {
    const r = calcular('Aceptada', 'Cancelada');
    assert.equal(r.actual, 0);
    assert.equal(r.texto, 'Orden cancelada');
    assert.equal(r.tono, 'alto');
});

test('Rechazada y Cancelada no avanzan aunque la orden traiga un estado en curso', () => {
    for (const estado of ['Rechazada', 'Cancelada']) {
        const r = calcular(estado, 'EnProceso');
        assert.equal(r.actual, 0, estado);
        assert.equal(r.texto, estado, estado);
        assert.equal(r.tono, 'alto', estado);
    }
});

// Un valor nuevo del enum de la API no debe llegar a la pantalla ni como nombre técnico ni como "undefined"
test('un estado desconocido no lanza y se muestra con un texto neutro, nunca el nombre del enum', () => {
    for (const estado of ['Raro', undefined, null]) {
        const r = calcular(estado, null);
        assert.equal(r.actual, 0);
        assert.equal(r.texto, 'En seguimiento');
        assert.equal(r.tono, 'info');
    }
});

test('Aceptada con un estado de orden desconocido no lanza, queda en el paso 3 y no muestra el nombre del enum', () => {
    const r = calcular('Aceptada', 'Nuevo');
    assert.equal(r.actual, 3);
    assert.equal(r.texto, 'En atención');
});

test('siempre son 4 pasos', () => {
    for (const [estado, orden] of [['PorAprobar', null], ['Aceptada', 'Cerrada'], ['Rechazada', null], ['Raro', null], [undefined, undefined]])
        assert.equal(calcular(estado, orden).pasos, 4);
});

// El detalle de la solicitud muestra el estado de la orden en español, nunca el nombre del enum
test('textoOrden da el texto legible de cada estado de la orden', () => {
    const esperado = {
        PorAsignar: 'Esperando técnico',
        EnDiagnostico: 'Técnico en revisión',
        FinalizadaTecnico: 'Trabajo terminado, falta el cierre',
        Cerrada: 'Terminada',
        Cancelada: 'Orden cancelada'
    };
    for (const [estadoOrden, texto] of Object.entries(esperado))
        assert.equal(textoOrden(estadoOrden), texto, estadoOrden);
    assert.equal(textoOrden('Nuevo'), 'En atención');
});

// El estado de la orden se busca en un objeto: "constructor" o "toString" no deben salir como texto
test('un estado de orden con nombre de propiedad de Object no se muestra como función', () => {
    for (const nombre of ['constructor', 'toString', '__proto__'])
        assert.equal(calcular('Aceptada', nombre).texto, 'En atención', nombre);
});

test('textoDias concuerda en singular y plural y deja vacío lo que no hay', () => {
    assert.equal(textoDias(1), '1 día');
    assert.equal(textoDias(2), '2 días');
    assert.equal(textoDias(0), '0 días');
    assert.equal(textoDias(null), '');
    assert.equal(textoDias(undefined), '');
});
