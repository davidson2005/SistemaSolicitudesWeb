// El mensaje de error que ve la persona sale de la API en alguno de sus formatos. Se corre con: node --test SistemaSolicitudes.Tests/Web/Js
const test = require('node:test');
const assert = require('node:assert/strict');
const { mensajeDeError } = require('../../../SistemaSolicitudesWeb/wwwroot/js/apiClient.js');

test('usa el mensaje que explica la API', () => {
    assert.equal(mensajeDeError({ mensaje: 'Ya tienes 5 solicitudes abiertas.' }, 409), 'Ya tienes 5 solicitudes abiertas.');
});

test('con un ProblemDetails de validación usa el primer error de campo', () => {
    const datos = { title: 'One or more validation errors occurred.', errors: { Descripcion: ['La descripción no puede pasar de 500 caracteres.', 'otro'] } };
    assert.equal(mensajeDeError(datos, 400), 'La descripción no puede pasar de 500 caracteres.');
});

test('con un ProblemDetails sin errores usa el título', () => {
    assert.equal(mensajeDeError({ title: 'Solicitud no válida.' }, 400), 'Solicitud no válida.');
});

test('sin cuerpo o con un cuerpo desconocido cae al código', () => {
    for (const datos of [null, undefined, {}, { x: 1 }, { errors: {} }, { errors: { A: [] } }])
        assert.equal(mensajeDeError(datos, 502), 'Error 502');
});
