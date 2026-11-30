// El aviso de error de las pantallas del solicitante: texto de la API como texto plano, botón "Reintentar" opcional y
// el foco de quien navega con teclado nunca se pierde. Se corre con: node --test SistemaSolicitudes.Tests/Web/Js
const test = require('node:test');
const assert = require('node:assert/strict');
const { mostrarError, ocultarError } = require('../../../SistemaSolicitudesWeb/wwwroot/js/Solicitante/aviso.js');

// Un DOM mínimo: lo justo para ver qué nodos quedan en la caja, qué hace el botón y dónde está el foco
function nodo(etiqueta) {
    const clases = new Set(['d-none']);
    const atributos = {};
    return {
        etiqueta, textContent: '', type: '', className: '', hijos: [], oyentes: {},
        classList: { add: c => clases.add(c), remove: c => clases.delete(c), contains: c => clases.has(c) },
        setAttribute: (k, v) => { atributos[k] = String(v); },
        getAttribute: k => atributos[k] ?? null,
        replaceChildren(...nuevos) { this.hijos = nuevos; },
        contains(otro) { return this.hijos.includes(otro); },
        addEventListener(evento, f) { this.oyentes[evento] = f; },
        focus() { globalThis.document.activeElement = this; }
    };
}

test.beforeEach(() => { globalThis.document = { createElement: nodo, activeElement: null }; });
test.afterEach(() => { delete globalThis.document; });

const botonDe = caja => caja.hijos.find(h => h.etiqueta === 'button');

test('muestra el mensaje como texto y descubre la caja', () => {
    const caja = nodo('div');

    mostrarError(caja, '<b>Error 500</b>');

    assert.equal(caja.classList.contains('d-none'), false);
    assert.equal(caja.hijos.length, 1);
    assert.equal(caja.hijos[0].textContent, '<b>Error 500</b>');
});

test('sin reintentar no hay botón', () => {
    const caja = nodo('div');
    mostrarError(caja, 'No se pudo.');
    assert.equal(botonDe(caja), undefined);
});

// El botón con foco no se borra al pulsarlo (el foco caería a <body>): se queda, deshabilitado para lectores, hasta que haya respuesta
test('Reintentar vuelve a intentar una sola vez y deja el botón en su sitio avisando que reintenta', t => {
    // Con el reloj simulado no queda un temporizador real de 20 s que haga esperar a node --test
    t.mock.timers.enable({ apis: ['setTimeout'] });
    const caja = nodo('div');
    let veces = 0;

    mostrarError(caja, 'Sin conexión.', () => veces++);
    const boton = botonDe(caja);
    assert.equal(boton.type, 'button');
    assert.equal(boton.textContent, 'Reintentar');

    boton.oyentes.click();
    boton.oyentes.click();

    assert.equal(veces, 1);
    assert.equal(caja.classList.contains('d-none'), false);
    assert.equal(botonDe(caja), boton);
    assert.equal(boton.getAttribute('aria-disabled'), 'true');
    assert.equal(caja.hijos[0].textContent, 'Reintentando...');
});

test('si el reintento vuelve a fallar, el foco pasa al botón nuevo', () => {
    const caja = nodo('div');
    mostrarError(caja, 'Uno', () => {});
    const viejo = botonDe(caja);
    viejo.focus();

    mostrarError(caja, 'Dos', () => {});

    const nuevo = botonDe(caja);
    assert.notEqual(nuevo, viejo);
    assert.equal(globalThis.document.activeElement, nuevo);
    assert.equal(caja.hijos[0].textContent, 'Dos');
});

test('un segundo error sin foco en la caja no le roba el foco a nadie', () => {
    const caja = nodo('div');
    const otro = nodo('input');
    mostrarError(caja, 'Uno', () => {});
    otro.focus();

    mostrarError(caja, 'Dos', () => {});

    assert.equal(globalThis.document.activeElement, otro);
    assert.equal(caja.hijos.filter(h => h.etiqueta === 'button').length, 1);
});

// El pie de paginación se oculta cuando falla la carga: si el foco estaba en Siguiente, el aviso debe recibirlo
test('con enfocar, el botón Reintentar recibe el foco aunque estuviera fuera de la caja', () => {
    const caja = nodo('div');
    const fuera = nodo('button');
    fuera.focus();

    mostrarError(caja, 'Sin conexión.', () => {}, { enfocar: true });

    assert.equal(globalThis.document.activeElement, botonDe(caja));
});

// Si la petición cuelga, el botón no queda en "Reintentando..." para siempre: vuelve a ofrecer Reintentar
test('Reintentar vuelve a estar disponible si la petición tarda demasiado', t => {
    t.mock.timers.enable({ apis: ['setTimeout'] });
    const caja = nodo('div');
    let veces = 0;
    mostrarError(caja, 'Sin conexión.', () => veces++);
    const boton = botonDe(caja);

    boton.oyentes.click();
    assert.equal(boton.getAttribute('aria-disabled'), 'true');

    t.mock.timers.tick(20000);

    assert.equal(boton.getAttribute('aria-disabled'), 'false');
    assert.equal(caja.hijos[0].textContent, 'Sin conexión.');
    boton.oyentes.click();
    assert.equal(veces, 2);
});

test('si el reintento ya terminó (la caja cambió), el tiempo límite no toca nada', t => {
    t.mock.timers.enable({ apis: ['setTimeout'] });
    const caja = nodo('div');
    mostrarError(caja, 'Uno', () => {});
    const viejo = botonDe(caja);
    viejo.oyentes.click();

    mostrarError(caja, 'Dos', () => {});
    t.mock.timers.tick(20000);

    assert.equal(caja.hijos[0].textContent, 'Dos');
    assert.equal(botonDe(caja).getAttribute('aria-disabled'), null);
});

test('ocultarError esconde y vacía la caja', () => {
    const caja = nodo('div');
    mostrarError(caja, 'Algo', () => {});
    ocultarError(caja);
    assert.equal(caja.classList.contains('d-none'), true);
    assert.equal(caja.hijos.length, 0);
});

test('ocultarError lleva el foco al destino solo si estaba dentro de la caja', () => {
    const destino = nodo('div');
    const caja = nodo('div');
    mostrarError(caja, 'Algo', () => {});

    botonDe(caja).focus();
    ocultarError(caja, destino);
    assert.equal(globalThis.document.activeElement, destino);

    const otro = nodo('input');
    mostrarError(caja, 'Algo', () => {});
    otro.focus();
    ocultarError(caja, destino);
    assert.equal(globalThis.document.activeElement, otro);
});
