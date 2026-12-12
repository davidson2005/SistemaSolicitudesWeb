// Pruebas de la lógica pura de "Catálogos" (SUPER_ADMIN). Se corren con: node --test SistemaSolicitudes.Tests/Web/Js
const test = require('node:test');
const assert = require('node:assert/strict');
const {
    CATALOGOS, definicion, esActiva, filtrar, validar, motivoParaNoEliminar, acciones, primeroVisible, esClicSimple, textoResumen
} = require('../../../SistemaSolicitudesWeb/wwwroot/js/Catalogos/catalogos.js');

test('los 6 catálogos en el orden de las pestañas, con las claves y límites de la API', () => {
    assert.deepEqual(CATALOGOS.map(c => c.clave), ['edificios', 'lugares', 'tipos-servicio', 'categorias', 'condiciones', 'estados']);
    assert.deepEqual(CATALOGOS.map(c => c.titulo),
        ['Edificios', 'Lugares', 'Tipos de servicio', 'Categorías', 'Condiciones de herramienta', 'Estados de herramienta']);
    assert.deepEqual(CATALOGOS.map(c => c.singular), ['edificio', 'lugar', 'tipo de servicio', 'categoría', 'condición', 'estado']);
    assert.deepEqual(CATALOGOS.map(c => c.maximoNombre), [50, 100, 50, 50, 20, 20]);
    assert.deepEqual(CATALOGOS.filter(c => c.tieneActivo).map(c => c.clave), ['lugares', 'tipos-servicio', 'categorias']);
    assert.deepEqual(CATALOGOS.filter(c => c.tieneUbicacion).map(c => c.clave), ['edificios']);
    assert.deepEqual(CATALOGOS.filter(c => c.tieneEdificio).map(c => c.clave), ['lugares']);
});

test('definicion de una clave desconocida es null', () => {
    assert.equal(definicion('x'), null);
    assert.equal(definicion('lugares').singular, 'lugar');
});

test('esActiva recorta y no distingue mayúsculas', () => {
    assert.equal(esActiva(' ACTIVA '), true);
    assert.equal(esActiva('Activa'), true);
    assert.equal(esActiva('Inactiva'), false);
});

const LUGARES = [
    { id: 1, nombre: 'Aula 5', edificioId: 1, edificio: 'Edificio A', activo: true, enUso: 0 },
    { id: 2, nombre: 'Laboratorio 3', edificioId: 2, edificio: 'Edificio B', activo: true, enUso: 3 },
    { id: 3, nombre: 'Aula 5', edificioId: 2, edificio: 'Edificio B', activo: false, enUso: 0 }
];
const EDIFICIOS = [{ id: 1, nombre: 'Edificio A' }, { id: 2, nombre: 'Edificio B' }];

test('filtrar por texto (sin distinguir mayúsculas) y por edificio, sin modificar el original', () => {
    const copia = structuredClone(LUGARES);
    assert.deepEqual(filtrar(LUGARES, { texto: '  aula ' }).map(i => i.id), [1, 3]);
    assert.deepEqual(filtrar(LUGARES, { edificioId: 2 }).map(i => i.id), [2, 3]);
    assert.deepEqual(filtrar(LUGARES, { texto: 'aula', edificioId: 2 }).map(i => i.id), [3]);
    assert.equal(filtrar(LUGARES, {}).length, 3);
    assert.deepEqual(LUGARES, copia);
});

const ctx = extra => ({ items: [], edificios: EDIFICIOS, ...extra });

test('validar: nombre obligatorio y con el máximo de su catálogo (medido sin espacios de los lados)', () => {
    assert.deepEqual(validar('edificios', { nombre: '  ' }, ctx()), { campo: 'nombre', mensaje: 'Escribe el nombre.', status: 400 });
    assert.deepEqual(validar('edificios', { nombre: 'a'.repeat(51) }, ctx()),
        { campo: 'nombre', mensaje: 'El nombre no puede pasar de 50 caracteres.', status: 400 });
    assert.deepEqual(validar('estados', { nombre: 'a'.repeat(21) }, ctx()),
        { campo: 'nombre', mensaje: 'El nombre no puede pasar de 20 caracteres.', status: 400 });
    assert.equal(validar('estados', { nombre: ' ' + 'a'.repeat(20) + ' ' }, ctx()), null);
});

test('validar: ubicación y descripción de 100 como máximo', () => {
    assert.deepEqual(validar('edificios', { nombre: 'X', ubicacion: 'a'.repeat(101) }, ctx()),
        { campo: 'ubicacion', mensaje: 'La ubicación no puede pasar de 100 caracteres.', status: 400 });
    assert.deepEqual(validar('edificios', { nombre: 'X', descripcion: 'a'.repeat(101) }, ctx()),
        { campo: 'descripcion', mensaje: 'La descripción no puede pasar de 100 caracteres.', status: 400 });
});

test('validar: un lugar nuevo necesita un edificio que exista', () => {
    assert.deepEqual(validar('lugares', { nombre: 'Aula 9' }, ctx()),
        { campo: 'edificioId', mensaje: 'Selecciona el edificio del lugar.', status: 400 });
    assert.deepEqual(validar('lugares', { nombre: 'Aula 9', edificioId: 9 }, ctx()),
        { campo: 'edificioId', mensaje: 'El edificio seleccionado no existe.', status: 400 });
    assert.equal(validar('lugares', { nombre: 'Aula 9', edificioId: 1 }, ctx({ items: LUGARES })), null);
});

test('validar: el nombre repetido no distingue mayúsculas; en lugares solo cuenta dentro del mismo edificio', () => {
    const repetido = { campo: 'nombre', mensaje: 'Ya existe un elemento con ese nombre.', status: 409 };
    assert.deepEqual(validar('lugares', { nombre: 'AULA 5', edificioId: 1 }, ctx({ items: LUGARES })), repetido);
    assert.equal(validar('lugares', { nombre: 'Laboratorio 3', edificioId: 1 }, ctx({ items: LUGARES })), null);
    assert.deepEqual(validar('edificios', { nombre: 'edificio a' }, ctx({ items: EDIFICIOS })), repetido);
});

test('validar: el propio elemento no cuenta como repetido; al editar un lugar sin edificio se queda el suyo', () => {
    assert.equal(validar('lugares', { nombre: 'aula 5' }, ctx({ items: LUGARES, idActual: 1 })), null);
    assert.deepEqual(validar('lugares', { nombre: 'Aula 5' }, ctx({ items: LUGARES, idActual: 2 })),
        { campo: 'nombre', mensaje: 'Ya existe un elemento con ese nombre.', status: 409 });
});

test('validar: el estado Activa no se renombra', () => {
    const estados = [{ id: 1, nombre: 'Activa', enUso: 5 }];
    assert.deepEqual(validar('estados', { nombre: 'Disponible' }, ctx({ items: estados, idActual: 1 })),
        { campo: 'nombre', mensaje: 'El estado "Activa" no se puede renombrar: los préstamos dependen de él.', status: 409 });
    assert.equal(validar('estados', { nombre: 'Activa' }, ctx({ items: estados, idActual: 1 })), null);
});

test('validar: un lugar en uso no cambia de edificio', () => {
    assert.deepEqual(validar('lugares', { nombre: 'Laboratorio 3', edificioId: 1 }, ctx({ items: LUGARES, idActual: 2 })),
        { campo: 'edificioId', mensaje: 'Lo usan 3 solicitud(es): no puede cambiar de edificio. Desactívalo y crea uno nuevo en el otro edificio.', status: 409 });
    assert.equal(validar('lugares', { nombre: 'Laboratorio 3', edificioId: 2 }, ctx({ items: LUGARES, idActual: 2 })), null);
});

test('motivoParaNoEliminar: Activa y lo que está en uso, con el texto de cada catálogo', () => {
    assert.equal(motivoParaNoEliminar('estados', { nombre: 'activa', enUso: 0 }),
        'El estado "Activa" no se puede eliminar: los préstamos dependen de él.');
    assert.equal(motivoParaNoEliminar('lugares', { nombre: 'Aula', enUso: 2 }), 'Lo usan 2 registro(s). Desactívalo en lugar de eliminarlo.');
    assert.equal(motivoParaNoEliminar('edificios', { nombre: 'A', enUso: 4 }),
        'Lo usan 4 registro(s) entre áreas, solicitudes y lugares. Cámbialos o elimínalos antes de eliminarlo.');
    assert.equal(motivoParaNoEliminar('condiciones', { nombre: 'Buena', enUso: 1 }), 'Lo usan 1 registro(s). Cámbialos antes de eliminarlo.');
    assert.equal(motivoParaNoEliminar('condiciones', { nombre: 'Buena', enUso: 0 }), null);
});

test('acciones de cada fila', () => {
    assert.deepEqual(acciones('lugares', LUGARES[1]), { editar: true, alternar: 'Desactivar', eliminar: false, enUso: 3, protegido: false });
    assert.deepEqual(acciones('lugares', LUGARES[2]), { editar: true, alternar: 'Activar', eliminar: true, enUso: 0, protegido: false });
    assert.deepEqual(acciones('condiciones', { nombre: 'Buena', enUso: 2 }), { editar: true, alternar: null, eliminar: false, enUso: 2, protegido: false });
    assert.deepEqual(acciones('estados', { nombre: 'Activa', enUso: 0 }), { editar: true, alternar: null, eliminar: false, enUso: 0, protegido: true });
});

test('primeroVisible y esClicSimple, como en Usuarios', () => {
    const nodo = (visible, conectado = true) => ({ isConnected: conectado, checkVisibility: () => visible });
    const bueno = nodo(true);
    assert.equal(primeroVisible(null, nodo(false), nodo(true, false), bueno), bueno);
    assert.equal(primeroVisible(), null);
    assert.equal(esClicSimple({ detail: 2 }), false);
    assert.equal(esClicSimple({ detail: 0 }), true);
});

test('el resumen dice de qué catálogo habla', () => {
    assert.equal(textoResumen(4, 4, 'edificios'), '4 de 4 edificios');
    assert.equal(textoResumen(2, 10, 'lugares'), '2 de 10 lugares');
});
