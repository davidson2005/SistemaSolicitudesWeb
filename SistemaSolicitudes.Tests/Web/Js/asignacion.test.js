// Lógica pura de "Asignar técnico" del jefe de oficina: qué órdenes se ofrecen, cómo se ordenan los técnicos por carga y los textos.
// Se corre con: node --test SistemaSolicitudes.Tests/Web/Js
const test = require('node:test');
const assert = require('node:assert/strict');
const { esExterna, ordenarPorCarga, ordenarPorMasCarga, idsConMenosCarga, hayUnoConMenosCarga, porcentajeDeCarga, textoAsignada, textoOrdenes, textoCarga, textoEquipo } =
    require('../../../SistemaSolicitudesWeb/wwwroot/js/JefeOficina/asignacion.js');

const tec = (tecnicoId, nombre, ordenesAbiertas) => ({ tecnicoId, nombre, ordenesAbiertas });

test('esExterna es verdadera solo con un proveedor escrito', () => {
    assert.equal(esExterna({ proveedorExterno: 'ACME' }), true);
    for (const orden of [{ proveedorExterno: '' }, { proveedorExterno: '   ' }, { proveedorExterno: null }, {}])
        assert.equal(esExterna(orden), false, JSON.stringify(orden));
});

test('ordenarPorCarga pone primero al que menos órdenes abiertas tiene', () => {
    const ordenados = ordenarPorCarga([tec(1, 'Ana', 4), tec(2, 'Beto', 1), tec(3, 'Carla', 2)]);
    assert.deepEqual(ordenados.map(t => t.tecnicoId), [2, 3, 1]);
});

test('ordenarPorCarga desempata por nombre', () => {
    const ordenados = ordenarPorCarga([tec(1, 'Beto', 2), tec(2, 'Ana', 2), tec(3, 'Álvaro', 2)]);
    assert.deepEqual(ordenados.map(t => t.nombre), ['Álvaro', 'Ana', 'Beto']);
});

test('ordenarPorCarga no modifica la lista que recibe y acepta una lista vacía', () => {
    const lista = [tec(1, 'Ana', 4), tec(2, 'Beto', 1)];
    ordenarPorCarga(lista);
    assert.deepEqual(lista.map(t => t.tecnicoId), [1, 2]);
    assert.deepEqual(ordenarPorCarga([]), []);
});

test('idsConMenosCarga devuelve a todos los que empatan en el mínimo', () => {
    assert.deepEqual(idsConMenosCarga([tec(1, 'Ana', 2), tec(2, 'Beto', 1), tec(3, 'Carla', 1)]), [2, 3]);
    assert.deepEqual(idsConMenosCarga([]), []);
});

test('hayUnoConMenosCarga solo es verdadero si hay al menos dos técnicos y sus cargas difieren', () => {
    assert.equal(hayUnoConMenosCarga([]), false);
    assert.equal(hayUnoConMenosCarga([tec(1, 'Ana', 0)]), false);
    assert.equal(hayUnoConMenosCarga([tec(1, 'Ana', 3), tec(2, 'Beto', 3)]), false);
    assert.equal(hayUnoConMenosCarga([tec(1, 'Ana', 3), tec(2, 'Beto', 1)]), true);
});

test('porcentajeDeCarga es un entero de 0 a 100 relativo al máximo', () => {
    assert.equal(porcentajeDeCarga(3, 6), 50);
    assert.equal(porcentajeDeCarga(1, 3), 33);
    assert.equal(porcentajeDeCarga(0, 5), 0);
    assert.equal(porcentajeDeCarga(6, 6), 100);
});

test('porcentajeDeCarga no pasa de 100 ni divide entre cero', () => {
    assert.equal(porcentajeDeCarga(7, 6), 100);
    assert.equal(porcentajeDeCarga(0, 0), 0);
    assert.equal(porcentajeDeCarga(2, -1), 0);
});

test('textoAsignada dice qué orden quedó con quién', () => {
    assert.equal(textoAsignada(12, 'Ana Pérez'), 'Orden 12 asignada a Ana Pérez.');
});

test('textoOrdenes concuerda en cero, singular y plural según el filtro', () => {
    assert.equal(textoOrdenes('PorAsignar', 0), 'No hay órdenes por asignar.');
    assert.equal(textoOrdenes('PorAsignar', 1), '1 orden por asignar');
    assert.equal(textoOrdenes('PorAsignar', 4), '4 órdenes por asignar');
    assert.equal(textoOrdenes('Asignada', 0), 'No hay órdenes asignadas.');
    assert.equal(textoOrdenes('Asignada', 1), '1 orden asignada');
    assert.equal(textoOrdenes('Asignada', 2), '2 órdenes asignadas');
});

test('ordenarPorMasCarga pone primero al más cargado y desempata por nombre sin invertirlo', () => {
    const ordenados = ordenarPorMasCarga([tec(1, 'Beto', 2), tec(2, 'Ana', 2), tec(3, 'Carla', 5), tec(4, 'Dora', 0)]);
    assert.deepEqual(ordenados.map(t => t.nombre), ['Carla', 'Ana', 'Beto', 'Dora']);
});

test('ordenarPorMasCarga no modifica la lista que recibe y acepta una lista vacía', () => {
    const lista = [tec(1, 'Ana', 1), tec(2, 'Beto', 4)];
    ordenarPorMasCarga(lista);
    assert.deepEqual(lista.map(t => t.tecnicoId), [1, 2]);
    assert.deepEqual(ordenarPorMasCarga([]), []);
});

test('textoEquipo concuerda en cero, singular y plural', () => {
    assert.equal(textoEquipo(0), 'No hay técnicos activos.');
    assert.equal(textoEquipo(1), '1 técnico activo');
    assert.equal(textoEquipo(4), '4 técnicos activos');
});

test('textoCarga concuerda en cero, singular y plural', () => {
    assert.equal(textoCarga(0), 'Sin órdenes abiertas');
    assert.equal(textoCarga(1), '1 orden abierta');
    assert.equal(textoCarga(5), '5 órdenes abiertas');
});
