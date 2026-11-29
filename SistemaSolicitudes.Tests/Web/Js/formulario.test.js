// Pruebas de las ayudas del formulario de "Nueva solicitud". Se corren con: node --test SistemaSolicitudes.Tests/Web/Js
const test = require('node:test');
const assert = require('node:assert/strict');
const { urlTrasCrear, exigirTexto } = require('../../../SistemaSolicitudesWeb/wwwroot/js/Solicitante/formulario.js');

const BASE = '/Solicitante/MisSolicitudes';

test('urlTrasCrear lleva el folio a Mis solicitudes', () => {
    assert.equal(urlTrasCrear(BASE, { folio: 'SOL-0412' }), BASE + '?creada=SOL-0412');
});

test('urlTrasCrear codifica el folio', () => {
    assert.equal(urlTrasCrear(BASE, { folio: 'A B&C' }), BASE + '?creada=A%20B%26C');
});

// La solicitud ya se creó: sin folio no hay error, solo se pierde el aviso
test('urlTrasCrear sin cuerpo o sin folio vuelve a Mis solicitudes sin aviso', () => {
    for (const respuesta of [null, undefined, {}, { folio: '' }, { folio: null }])
        assert.equal(urlTrasCrear(BASE, respuesta), BASE);
});

function campoFalso(valor) {
    const escuchas = {};
    return {
        value: valor,
        validez: null,
        addEventListener: (tipo, fn) => { escuchas[tipo] = fn; },
        setCustomValidity(texto) { this.validez = texto; },
        escribir(nuevo) { this.value = nuevo; escuchas.input(); }
    };
}

test('exigirTexto marca inválido un texto de solo espacios', () => {
    const campo = campoFalso('');
    exigirTexto(campo, 'Escribe el lugar.');
    campo.escribir('    ');
    assert.equal(campo.validez, 'Escribe el lugar.');
});

test('exigirTexto acepta un texto con contenido y limpia el error', () => {
    const campo = campoFalso('');
    exigirTexto(campo, 'Escribe el lugar.');
    campo.escribir('   ');
    campo.escribir(' Aula 12 ');
    assert.equal(campo.validez, '');
});

test('exigirTexto valida también el valor que ya traía el campo', () => {
    const campo = campoFalso('   ');
    exigirTexto(campo, 'Escribe el lugar.');
    assert.equal(campo.validez, 'Escribe el lugar.');
});
