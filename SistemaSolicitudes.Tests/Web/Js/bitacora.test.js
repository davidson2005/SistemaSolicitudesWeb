// Pruebas de la lógica pura de "Bitácora" (SUPER_ADMIN). Se corren con: node --test SistemaSolicitudes.Tests/Web/Js
const test = require('node:test');
const assert = require('node:assert/strict');
const {
    ENTIDADES, ACCIONES_POR_ENTIDAD, accionesDe, validarFechas, validarMotivo, filtrar, paginar, atajo, masAntiguosQue2Anios, aCsv,
    textoEntidad, primeroVisible, esClicSimple
} = require('../../../SistemaSolicitudesWeb/wwwroot/js/Bitacora/bitacora.js');

const R = [
    { id: 1, entidad: 'Orden', clave: '12', accion: 'Orden cerrada', usuarioId: 1, fecha: '2026-12-10T23:59:00' },
    { id: 2, entidad: 'Solicitud', clave: 'SOL-2026-0003', accion: 'Creada', usuarioId: 2, fecha: '2026-12-01T09:00:00' },
    { id: 3, entidad: 'Orden', clave: '8', accion: 'Herramienta prestada', usuarioId: 1, fecha: '2026-11-30T10:00:00' }
];

test('entidades de la API y acciones por entidad (los préstamos se anotan en la orden)', () => {
    assert.deepEqual(ENTIDADES.map(e => e.valor), ['Solicitud', 'Orden', 'Usuario', 'Herramienta', 'Material', 'Compra', 'Catalogo']);
    assert.equal(textoEntidad('Catalogo'), 'Catálogo');
    assert.ok(ACCIONES_POR_ENTIDAD.Orden.includes('Herramienta prestada'));
    assert.ok(accionesDe('Compra').length === 1 && accionesDe('Compra')[0] === 'Compra registrada');
    const todas = accionesDe('');
    assert.equal(todas.length, new Set(todas).size);
    assert.ok(todas.includes('Creada') && todas.includes('Contraseña cambiada'));
});

test('validarFechas: solo con las dos fechas; validarMotivo: obligatorio, recortado y de hasta 300', () => {
    assert.equal(validarFechas('2026-12-10', '2026-12-01'), 'La fecha inicial no puede ser posterior a la final.');
    assert.equal(validarFechas('2026-12-10', ''), null);
    assert.equal(validarFechas('2026-12-01', '2026-12-01'), null);
    assert.equal(validarMotivo('   '), 'Escribe el motivo de la purga.');
    assert.equal(validarMotivo('a'.repeat(301)), 'El motivo no puede pasar de 300 caracteres.');
    assert.equal(validarMotivo('  ' + 'a'.repeat(300) + '  '), null);
});

test('filtrar: exacto tras recortar; hasta incluye todo el día; desde incluye el día', () => {
    assert.deepEqual(filtrar(R, { entidad: ' Orden ' }).map(r => r.id), [1, 3]);
    assert.deepEqual(filtrar(R, { entidad: 'Orden', clave: '1' }).map(r => r.id), []);
    assert.deepEqual(filtrar(R, { accion: 'Creada' }).map(r => r.id), [2]);
    assert.deepEqual(filtrar(R, { usuarioId: 1 }).map(r => r.id), [1, 3]);
    assert.deepEqual(filtrar(R, { hasta: '2026-12-10' }).map(r => r.id), [1, 2, 3]);
    assert.deepEqual(filtrar(R, { desde: '2026-12-01', hasta: '2026-12-09' }).map(r => r.id), [2]);
});

test('paginar como la API: tamaño fuera de 1..100 usa 50; página de más da la lista vacía', () => {
    const lista = Array.from({ length: 120 }, (_, i) => i);
    assert.deepEqual(paginar(lista, 3, 50), { pagina: 3, tamanoPagina: 50, total: 120, datos: lista.slice(100) });
    assert.deepEqual(paginar(lista, 4, 50).datos, []);
    assert.equal(paginar(lista, 1, 0).tamanoPagina, 50);
    assert.equal(paginar(lista, 1, 101).tamanoPagina, 50);
    assert.equal(paginar(lista, 0, 50).pagina, 1);
    assert.equal(paginar(lista, 200000, 50).pagina, 100000);
});

test('atajos de periodo', () => {
    assert.deepEqual(atajo('hoy', '2026-12-10'), { desde: '2026-12-10', hasta: '2026-12-10' });
    assert.deepEqual(atajo('ultimos7', '2026-12-10'), { desde: '2026-12-04', hasta: '2026-12-10' });
    assert.deepEqual(atajo('esteMes', '2026-12-10'), { desde: '2026-12-01', hasta: '2026-12-10' });
});

test('masAntiguosQue2Anios: lo que borraría la purga', () => {
    const viejos = [{ id: 1, fecha: '2024-12-09T10:00:00' }, { id: 2, fecha: '2024-12-11T10:00:00' }];
    assert.deepEqual(masAntiguosQue2Anios(viejos, new Date(2026, 11, 10, 12, 0, 0)).map(r => r.id), [1]);
});

test('aCsv con BOM y apóstrofo delante de lo que parece fórmula', () => {
    const csv = aCsv(['Acción'], [['=1+1']]);
    assert.ok(csv.startsWith('﻿'));
    assert.ok(csv.endsWith('"\'=1+1"'));
});

test('primeroVisible y esClicSimple', () => {
    const nodo = visible => ({ isConnected: true, checkVisibility: () => visible });
    const bueno = nodo(true);
    assert.equal(primeroVisible(nodo(false), bueno), bueno);
    assert.equal(esClicSimple({ detail: 2 }), false);
});

test('masAntiguosQue2Anios: el 29 de febrero corta en el 28, como DATEADD(YEAR, -2)', () => {
    const r = [{ id: 1, fecha: '2026-02-28T11:00:00' }, { id: 2, fecha: '2026-02-28T13:00:00' }];
    assert.deepEqual(masAntiguosQue2Anios(r, new Date(2028, 1, 29, 12, 0, 0)).map(x => x.id), [1]);
});

test('el mapa de acciones tiene exactamente las constantes de AccionBitacora (C#)', () => {
    const fs = require('node:fs');
    const path = require('node:path');
    const cs = fs.readFileSync(path.join(__dirname, '../../../SistemaSolicitudesCore/Entidades/Auditoria/RegistroBitacora.cs'), 'utf8');
    const bloque = cs.slice(cs.indexOf('class AccionBitacora'));
    const enCs = [...bloque.matchAll(/const string \w+ = "([^"]+)"/g)].map(m => m[1]).sort();
    assert.deepEqual(accionesDe('').slice().sort(), enCs);
});
