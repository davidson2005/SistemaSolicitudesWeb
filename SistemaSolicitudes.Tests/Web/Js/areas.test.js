// Pruebas de la lógica pura de "Áreas y jefes" (SUPER_ADMIN). Se corren con: node --test SistemaSolicitudes.Tests/Web/Js
const test = require('node:test');
const assert = require('node:assert/strict');
const {
    textoRol, ROL_JEFE_AREA, MAXIMO_NIVELES, ordenarArbol, subarbol, filtrar, opcionesDePadre, validar, candidatos, validarJefe,
    primeroVisible, esClicSimple, textoResumen, quienAprueba
} = require('../../../SistemaSolicitudesWeb/wwwroot/js/Areas/areas.js');

// Dirección General (jefe: Ricardo, que trabaja en Laboratorio de Redes) › Centro de Cómputo, Laboratorio de Redes › Aula Ávila;
// Mantenimiento › Oficina de Electricidad
const AREAS = [
    { id: 1, nombre: 'Dirección General', areaPadreId: null, edificioId: 1, jefeId: 11, jefe: 'Ricardo Salas Uc' },
    { id: 2, nombre: 'Laboratorio de Redes', areaPadreId: 1, edificioId: 2, jefeId: null, jefe: null },
    { id: 3, nombre: 'Centro de Cómputo', areaPadreId: 1, edificioId: 2, jefeId: null, jefe: null },
    { id: 4, nombre: 'Mantenimiento', areaPadreId: null, edificioId: 3, jefeId: null, jefe: null },
    { id: 5, nombre: 'Oficina de Electricidad', areaPadreId: 4, edificioId: null, jefeId: null, jefe: null },
    { id: 6, nombre: 'Aula Ávila', areaPadreId: 2, edificioId: null, jefeId: null, jefe: null }
];
const EDIFICIOS = [{ id: 1, nombre: 'Edificio A' }, { id: 2, nombre: 'Edificio B' }, { id: 3, nombre: 'Edificio C' }];
const USUARIOS = [
    { id: 10, nombre: 'Mariana', apellido: 'Ortiz Can', rolId: 1, areaId: 1, activo: true },
    { id: 11, nombre: 'Ricardo', apellido: 'Salas Uc', rolId: 5, areaId: 2, activo: true },
    { id: 12, nombre: 'Laura', apellido: 'Méndez Kú', rolId: 4, areaId: 2, activo: true },
    { id: 13, nombre: 'Jesús', apellido: 'Pineda May', rolId: 2, areaId: 2, activo: false },
    { id: 14, nombre: 'Carlos', apellido: 'Vega Ruiz', rolId: 2, areaId: 5, activo: true }
];
const ctx = extra => ({ areas: AREAS, edificios: EDIFICIOS, usuarios: USUARIOS, ...extra });

test('textos de rol, rol de jefe de área y máximo de niveles', () => {
    assert.equal(textoRol(5), 'Jefe de área');
    assert.equal(textoRol(2), 'Técnico');
    assert.equal(textoRol(99), 'Sin rol');
    assert.equal(ROL_JEFE_AREA, 5);
    assert.equal(MAXIMO_NIVELES, 20);
});

test('ordenarArbol: en profundidad, hermanos por nombre (con acentos), con nivel y ruta', () => {
    const filas = ordenarArbol(AREAS);
    assert.deepEqual(filas.map(f => f.area.id), [1, 3, 2, 6, 4, 5]);
    assert.deepEqual(filas.map(f => f.nivel), [1, 2, 2, 3, 1, 2]);
    assert.deepEqual(filas.find(f => f.area.id === 6).ruta, ['Dirección General', 'Laboratorio de Redes']);
    assert.deepEqual(filas[0].ruta, []);
});

test('ordenarArbol: un área huérfana o en un ciclo se muestra como raíz, una sola vez', () => {
    const rotas = [
        { id: 1, nombre: 'B', areaPadreId: 99 },
        { id: 2, nombre: 'C', areaPadreId: 3 },
        { id: 3, nombre: 'D', areaPadreId: 2 },
        { id: 4, nombre: 'A', areaPadreId: null }
    ];
    const filas = ordenarArbol(rotas);
    assert.equal(filas.length, 4);
    assert.deepEqual([...new Set(filas.map(f => f.area.id))].sort(), [1, 2, 3, 4]);
    assert.equal(filas.find(f => f.area.id === 1).nivel, 1);
});

test('subarbol: el área y todas sus subáreas, aunque haya un ciclo', () => {
    assert.deepEqual([...subarbol(AREAS, 1)].sort(), [1, 2, 3, 6]);
    assert.deepEqual([...subarbol(AREAS, 6)], [6]);
    const ciclo = [{ id: 1, areaPadreId: 2 }, { id: 2, areaPadreId: 1 }];
    assert.deepEqual([...subarbol(ciclo, 1)].sort(), [1, 2]);
});

test('filtrar por nombre del área o del jefe, sin distinguir mayúsculas, sin modificar', () => {
    const filas = ordenarArbol(AREAS);
    assert.deepEqual(filtrar(filas, '  REDES ').map(f => f.area.id), [2]);
    assert.deepEqual(filtrar(filas, 'salas').map(f => f.area.id), [1]);
    assert.equal(filtrar(filas, '').length, 6);
});

test('opcionesDePadre quita el área que se edita y todo su subárbol', () => {
    assert.deepEqual(opcionesDePadre(AREAS, 2).map(f => f.area.id), [1, 3, 4, 5]);
    assert.equal(opcionesDePadre(AREAS, null).length, 6);
});

test('validar: nombre obligatorio y de 50 como máximo (recortado)', () => {
    assert.deepEqual(validar({ nombre: '  ' }, ctx()), { campo: 'nombre', mensaje: 'Escribe el nombre del área.', status: 400 });
    assert.deepEqual(validar({ nombre: 'a'.repeat(51) }, ctx()),
        { campo: 'nombre', mensaje: 'El nombre no puede pasar de 50 caracteres.', status: 400 });
    assert.equal(validar({ nombre: ' ' + 'a'.repeat(50) + ' ' }, ctx()), null);
});

test('validar: edificio y área superior que existan', () => {
    assert.deepEqual(validar({ nombre: 'X', edificioId: 9 }, ctx()), { campo: 'edificioId', mensaje: 'El edificio elegido no existe.', status: 400 });
    assert.deepEqual(validar({ nombre: 'X', areaPadreId: 99 }, ctx()), { campo: 'areaPadreId', mensaje: 'El área superior no existe.', status: 400 });
    assert.equal(validar({ nombre: 'X', areaPadreId: 6, edificioId: 2 }, ctx()), null);
});

test('validar: un área no queda dentro de sí misma ni de sus subáreas', () => {
    const ciclo = { campo: 'areaPadreId', mensaje: 'Un área no puede quedar dentro de ella misma ni de sus subáreas.', status: 409 };
    assert.deepEqual(validar({ nombre: 'Dirección General', areaPadreId: 6 }, ctx({ idActual: 1 })), ciclo);
    assert.deepEqual(validar({ nombre: 'Dirección General', areaPadreId: 1 }, ctx({ idActual: 1 })), ciclo);
});

test('validar: sin cambio de área superior no se revisa el árbol', () => {
    assert.equal(validar({ nombre: 'Laboratorio', areaPadreId: 1 }, ctx({ idActual: 2 })), null);
});

test('validar: la jerarquía no pasa de 20 niveles', () => {
    const cadena = Array.from({ length: 20 }, (_, i) => ({ id: 101 + i, nombre: 'N' + i, areaPadreId: i === 0 ? null : 100 + i }));
    assert.deepEqual(validar({ nombre: 'X', areaPadreId: 120 }, ctx({ areas: cadena })),
        { campo: 'areaPadreId', mensaje: 'La jerarquía no puede tener más de 20 niveles.', status: 409 });
    assert.equal(validar({ nombre: 'X', areaPadreId: 119 }, ctx({ areas: cadena })), null);
});

test('validar: al mover un área, ningún jefe de un área superior puede quedar fuera de la suya', () => {
    const fuera = {
        campo: null,
        mensaje: 'Con este cambio Ricardo Salas Uc dejaría de pertenecer a «Dirección General», de la que es jefe. Cambia o quita primero al jefe de esa área.',
        status: 409
    };
    assert.deepEqual(validar({ nombre: 'Laboratorio de Redes', areaPadreId: 4 }, ctx({ idActual: 2 })), fuera);
    // A la raíz también lo saca de Dirección General
    assert.deepEqual(validar({ nombre: 'Laboratorio de Redes', areaPadreId: null }, ctx({ idActual: 2 })), fuera);
    // Mover Centro de Cómputo no afecta a nadie
    assert.equal(validar({ nombre: 'Centro de Cómputo', areaPadreId: 4 }, ctx({ idActual: 3 })), null);
});

test('candidatos a jefe: personas activas del área o de sus subáreas, por apellido', () => {
    assert.deepEqual(candidatos(1, ctx()).map(u => u.id), [12, 10, 11]);
    assert.deepEqual(candidatos(4, ctx()).map(u => u.id), [14]);
    assert.deepEqual(candidatos(3, ctx()), []);
});

test('validarJefe: null quita; si no, debe existir, estar activo y pertenecer al subárbol', () => {
    assert.equal(validarJefe(1, null, ctx()), null);
    assert.equal(validarJefe(1, 12, ctx()), null);
    assert.deepEqual(validarJefe(1, 99, ctx()), { mensaje: 'El usuario elegido no existe.', status: 400 });
    assert.deepEqual(validarJefe(1, 13, ctx()), { mensaje: 'El usuario elegido está inactivo.', status: 400 });
    assert.deepEqual(validarJefe(1, 14, ctx()), { mensaje: 'El jefe debe pertenecer al área o a una de sus subáreas.', status: 409 });
});

test('textoResumen, primeroVisible y esClicSimple', () => {
    assert.equal(textoResumen(2, 6), '2 de 6 áreas');
    const nodo = (visible, conectado = true) => ({ isConnected: conectado, checkVisibility: () => visible });
    const bueno = nodo(true);
    assert.equal(primeroVisible(nodo(false), null, bueno), bueno);
    assert.equal(esClicSimple({ detail: 2 }), false);
    assert.equal(esClicSimple({ detail: 0 }), true);
});

test('quienAprueba: el jefe del área o, si no tiene, el del área superior más cercana que lo tenga (como la API)', () => {
    assert.equal(quienAprueba(AREAS, 1).area.id, 1);
    assert.equal(quienAprueba(AREAS, 6).area.id, 1);   // Aula Ávila › Laboratorio de Redes › Dirección General (jefe)
    assert.equal(quienAprueba(AREAS, 6).jefe, 'Ricardo Salas Uc');
    assert.equal(quienAprueba(AREAS, 5), null);        // Mantenimiento y su subárea no tienen jefe
    const ciclo = [{ id: 1, areaPadreId: 2, jefeId: null }, { id: 2, areaPadreId: 1, jefeId: null }];
    assert.equal(quienAprueba(ciclo, 1), null);
});

test('filtrar solo las áreas sin quien apruebe (ni ellas ni ninguna superior tienen jefe), también con texto', () => {
    const filas = ordenarArbol(AREAS);
    assert.deepEqual(filtrar(filas, '', { soloSinQuienApruebe: true, areas: AREAS }).map(f => f.area.id), [4, 5]);
    assert.deepEqual(filtrar(filas, 'oficina', { soloSinQuienApruebe: true, areas: AREAS }).map(f => f.area.id), [5]);
});

test('el buscador no distingue acentos: "avila" encuentra "Aula Ávila" y "computo" encuentra "Centro de Cómputo"', () => {
    const filas = ordenarArbol(AREAS);
    assert.deepEqual(filtrar(filas, 'avila').map(f => f.area.id), [6]);
    assert.deepEqual(filtrar(filas, 'COMPUTO').map(f => f.area.id), [3]);
});
