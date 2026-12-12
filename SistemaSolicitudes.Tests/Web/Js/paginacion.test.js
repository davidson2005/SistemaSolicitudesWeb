// El pie de "Mis solicitudes" (texto y botones) sale de la página que devuelve la API. Se corre con: node --test SistemaSolicitudes.Tests/Web/Js
const test = require('node:test');
const assert = require('node:assert/strict');
const { estado } = require('../../../SistemaSolicitudesWeb/wwwroot/js/Solicitante/paginacion.js');

const respuesta = (pagina, tamanoPagina, total, enPagina) => ({ pagina, tamanoPagina, total, datos: new Array(enPagina).fill({}) });

test('primera página de varias: se puede ir adelante, no atrás', () => {
    assert.deepEqual(estado(respuesta(1, 10, 15, 10)), { texto: 'Mostrando 10 de 15 solicitudes', hayAnterior: false, haySiguiente: true, visible: true });
});

test('última página: se puede ir atrás, no adelante, y el conteo llega al total', () => {
    assert.deepEqual(estado(respuesta(2, 10, 15, 5)), { texto: 'Mostrando 15 de 15 solicitudes', hayAnterior: true, haySiguiente: false, visible: true });
});

test('página intermedia: ambos lados disponibles', () => {
    const e = estado(respuesta(2, 10, 35, 10));
    assert.equal(e.hayAnterior, true);
    assert.equal(e.haySiguiente, true);
    assert.equal(e.texto, 'Mostrando 20 de 35 solicitudes');
});

test('una sola página: ningún lado disponible', () => {
    const e = estado(respuesta(1, 10, 3, 3));
    assert.equal(e.hayAnterior, false);
    assert.equal(e.haySiguiente, false);
});

test('el texto del pie usa el sustantivo que se le pida y "solicitudes" si no se pide ninguno', () => {
    assert.equal(estado(respuesta(1, 10, 15, 10), 'órdenes').texto, 'Mostrando 10 de 15 órdenes');
    assert.equal(estado(respuesta(1, 10, 15, 10)).texto, 'Mostrando 10 de 15 solicitudes');
});

test('con un solo resultado el sustantivo va en singular ("1 de 1 orden", no "1 de 1 órdenes")', () => {
    assert.equal(estado(respuesta(1, 10, 1, 1), 'órdenes', 'orden').texto, 'Mostrando 1 de 1 orden');
    assert.equal(estado(respuesta(1, 10, 1, 1)).texto, 'Mostrando 1 de 1 solicitud');
    assert.equal(estado(respuesta(1, 10, 2, 2), 'órdenes', 'orden').texto, 'Mostrando 2 de 2 órdenes');
});

test('sin solicitudes el pie no se muestra', () => {
    assert.equal(estado(respuesta(1, 10, 0, 0)).visible, false);
});
