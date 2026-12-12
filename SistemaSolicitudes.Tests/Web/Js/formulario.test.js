// Pruebas de las ayudas del formulario de "Nueva solicitud". Se corren con: node --test SistemaSolicitudes.Tests/Web/Js
const test = require('node:test');
const assert = require('node:assert/strict');
const { urlTrasCrear, exigirTexto, opcionesDeLugar, datosDelLugar, esErrorDeLugar, VALOR_OTRO } = require('../../../SistemaSolicitudesWeb/wwwroot/js/Solicitante/formulario.js');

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

// ---------- Lugar de la falla: lista del edificio más "Otro" ----------

test('opcionesDeLugar pide elegir, lista los lugares y termina con Otro', () => {
    assert.deepEqual(opcionesDeLugar([{ id: 1, nombre: 'Aula B-101' }, { id: 2, nombre: 'Taller' }]), [
        { texto: 'Selecciona el lugar', valor: '' },
        { texto: 'Aula B-101', valor: '1' },
        { texto: 'Taller', valor: '2' },
        { texto: 'Otro (escríbelo)', valor: 'otro' }
    ]);
});

// Sin lugares registrados no hay nada que elegir: queda solo "Otro", y al ser la primera opción queda elegida
test('opcionesDeLugar sin lugares deja solo Otro', () => {
    assert.deepEqual(opcionesDeLugar([]), [{ texto: 'Otro (escríbelo)', valor: VALOR_OTRO }]);
});

test('datosDelLugar con un lugar de la lista manda su id y no el texto', () => {
    assert.deepEqual(datosDelLugar('1', 'algo escrito antes'), { lugarId: 1, lugarFalla: '' });
});

test('datosDelLugar con Otro manda el texto recortado y sin id', () => {
    assert.deepEqual(datosDelLugar(VALOR_OTRO, '  pasillo junto a la cafetería  '), { lugarId: null, lugarFalla: 'pasillo junto a la cafetería' });
});

// Sin nada elegido no se manda un id 0 (la API diría "no existe"): va sin lugar y la API pide escribirlo
test('datosDelLugar sin nada elegido no manda id', () => {
    assert.deepEqual(datosDelLugar('', ''), { lugarId: null, lugarFalla: '' });
});

// Los dos rechazos de la API por el lugar (SolicitudService.CrearAsync): tras ellos la lista se recarga, porque el lugar ya no está
test('esErrorDeLugar reconoce los rechazos de la API por el lugar', () => {
    assert.equal(esErrorDeLugar('El lugar seleccionado no existe o ya no está disponible.'), true);
    assert.equal(esErrorDeLugar('El lugar seleccionado no es de ese edificio.'), true);
});

test('esErrorDeLugar no confunde otros errores', () => {
    for (const mensaje of ['Ya tienes 5 solicitudes abiertas.', 'Escribe el lugar de la falla (aula, laboratorio, pasillo...).', '', null, undefined])
        assert.equal(esErrorDeLugar(mensaje), false);
});
