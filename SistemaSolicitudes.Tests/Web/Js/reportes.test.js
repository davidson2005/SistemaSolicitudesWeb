// Pruebas de la lógica pura de "Reportes" (SUPER_ADMIN). Se corren con: node --test SistemaSolicitudes.Tests/Web/Js
const test = require('node:test');
const assert = require('node:assert/strict');
const {
    rangoEfectivo, validarFiltro, atajo, ESTADOS_ORDEN, ESTADOS_PRESTAMO, estadosDe, lugaresDe, filtrarFilas, nombreArchivo, aCsv,
    demasiadas, MAXIMO_FILAS, primeroVisible, esClicSimple, mensajeDeFallo, aConsulta
} = require('../../../SistemaSolicitudesWeb/wwwroot/js/Reportes/reportes.js');

const HOY = '2026-12-10';
const LUGARES = [{ id: 1, edificioId: 1, nombre: 'Aula 1' }, { id: 2, edificioId: 1, nombre: 'Aula 2' }, { id: 3, edificioId: 2, nombre: 'Laboratorio de Redes' }];
const ctx = { hoy: HOY, lugares: LUGARES, estados: ESTADOS_ORDEN };

test('rangoEfectivo: sin fechas, los últimos 30 días; sin desde, 30 días antes de hasta', () => {
    assert.deepEqual(rangoEfectivo({}, HOY), { desde: '2026-11-10', hasta: HOY });
    assert.deepEqual(rangoEfectivo({ hasta: '2026-03-01' }, HOY), { desde: '2026-01-30', hasta: '2026-03-01' });
    assert.deepEqual(rangoEfectivo({ desde: '2026-12-01' }, HOY), { desde: '2026-12-01', hasta: HOY });
});

test('validarFiltro: los mensajes y el orden de ReporteService', () => {
    assert.equal(validarFiltro({ desde: '2026-12-10', hasta: '2026-12-01' }, ctx), 'La fecha inicial no puede ser posterior a la final.');
    assert.equal(validarFiltro({ desde: '2025-12-09', hasta: HOY }, ctx), null); // 366 días
    assert.equal(validarFiltro({ desde: '2025-12-08', hasta: HOY }, ctx), 'El rango no puede pasar de 366 días.');
    assert.equal(validarFiltro({ estado: 'Inventado' }, ctx), 'El estado no es válido.');
    assert.equal(validarFiltro({ estado: 'cerrada' }, ctx), null);
    assert.equal(validarFiltro({ edificioId: 2, lugarId: 1 }, ctx), 'El lugar no es de ese edificio.');
    assert.equal(validarFiltro({ edificioId: 1, lugarId: 1 }, ctx), null);
    assert.equal(validarFiltro({ edificioId: 1, lugarId: 99 }, ctx), null); // un lugar que no existe no es error: sale vacío
});

test('atajos de rango', () => {
    assert.deepEqual(atajo('ultimos30', HOY), { desde: '2026-11-10', hasta: HOY });
    assert.deepEqual(atajo('esteMes', HOY), { desde: '2026-12-01', hasta: HOY });
    assert.deepEqual(atajo('mesPasado', HOY), { desde: '2026-11-01', hasta: '2026-11-30' });
    assert.deepEqual(atajo('mesPasado', '2026-01-15'), { desde: '2025-12-01', hasta: '2025-12-31' });
    assert.deepEqual(atajo('mesPasado', '2026-03-31'), { desde: '2026-02-01', hasta: '2026-02-28' });
    assert.deepEqual(atajo('esteAnio', HOY), { desde: '2026-01-01', hasta: HOY });
});

test('estados por tipo de reporte y lugares del edificio', () => {
    assert.equal(estadosDe('ordenes'), ESTADOS_ORDEN);
    assert.equal(estadosDe('materiales'), ESTADOS_ORDEN);
    assert.equal(estadosDe('prestamos'), ESTADOS_PRESTAMO);
    assert.ok(ESTADOS_ORDEN.some(e => e.valor === 'FinalizadaTecnico'));
    assert.ok(ESTADOS_PRESTAMO.some(e => e.valor === 'Cobrada'));
    assert.deepEqual(lugaresDe(LUGARES, 1).map(l => l.id), [1, 2]);
    assert.deepEqual(lugaresDe(LUGARES, null), []);
});

test('filtrarFilas: busca en cualquier celda, sin acentos ni mayúsculas', () => {
    const filas = [['1', 'Electricidad', 'Dirección'], ['2', 'Plomería', 'Biblioteca']];
    assert.deepEqual(filtrarFilas(filas, 'direccion'), [filas[0]]);
    assert.deepEqual(filtrarFilas(filas, 'PLOMERIA'), [filas[1]]);
    assert.deepEqual(filtrarFilas(filas, '  '), filas);
});

test('nombreArchivo: como el PDF de la API', () => {
    assert.equal(nombreArchivo('Reporte de órdenes de trabajo', '2026-11-01', '2026-11-30', 'pdf'), 'reporte-ordenes-de-trabajo-20261101-20261130.pdf');
    assert.equal(nombreArchivo('Reporte de préstamos de herramientas', '2026-11-01', '2026-11-30', 'csv'), 'reporte-prestamos-de-herramientas-20261101-20261130.csv');
});

test('aCsv: BOM, comillas y apóstrofo delante de lo que parece fórmula', () => {
    const csv = aCsv(['Orden', 'Monto'], [['1', '=SUMA(A1)'], ['2', '-5']]);
    assert.ok(csv.startsWith('﻿'));
    assert.equal(csv.slice(1), 'Orden,Monto\r\n"1","\'=SUMA(A1)"\r\n"2","\'-5"');
});

test('demasiadas: el mensaje de la API', () => {
    assert.equal(MAXIMO_FILAS, 2000);
    assert.equal(demasiadas(2500), 'El reporte tiene 2500 filas y el máximo es 2000. Acota el rango de fechas o agrega un filtro.');
});

test('primeroVisible y esClicSimple', () => {
    const nodo = visible => ({ isConnected: true, checkVisibility: () => visible });
    const bueno = nodo(true);
    assert.equal(primeroVisible(nodo(false), bueno), bueno);
    assert.equal(esClicSimple({ detail: 2 }), false);
});

test('validarFiltro: fechas con año de 5 dígitos o mal formadas no pasan', () => {
    assert.equal(validarFiltro({ hasta: '10000-01-01' }, ctx), 'La fecha final no es válida.');
    assert.equal(validarFiltro({ desde: '10000-01-01' }, ctx), 'La fecha inicial no es válida.');
});

test('mensajeDeFallo: el 429 del limitador habla de reportes, no de PDF', () => {
    assert.equal(mensajeDeFallo({ status: 429, message: 'Hay muchos PDF generándose al mismo tiempo.' }),
        'Hay demasiados reportes generándose a la vez. Espera unos segundos y vuelve a intentar.');
    assert.equal(mensajeDeFallo({ status: 500, message: 'Falló' }), 'Falló');
    assert.equal(mensajeDeFallo({}), 'No se pudo generar el reporte.');
});

test('aConsulta: sin parámetros vacíos ni "null" (al conectar)', () => {
    assert.equal(aConsulta({ desde: '2026-12-01', hasta: '', estado: null, tecnicoId: 3, areaId: null, edificioId: 0, lugarId: undefined }),
        'desde=2026-12-01&tecnicoId=3&edificioId=0');
});
