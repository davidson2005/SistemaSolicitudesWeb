// Pruebas de la fuente de ejemplo de "Catálogos": datos en memoria con la forma del cliente de api/CatalogosAdmin/{catalogo}.
// Se corren con: node --test SistemaSolicitudes.Tests/Web/Js
const test = require('node:test');
const assert = require('node:assert/strict');
const { crear, EJEMPLO } = require('../../../SistemaSolicitudesWeb/wwwroot/js/Catalogos/fuenteCatalogos.js');

const CLAVES = ['edificios', 'lugares', 'tipos-servicio', 'categorias', 'condiciones', 'estados'];

test('los datos de ejemplo cubren lo que la pantalla necesita', () => {
    assert.deepEqual(Object.keys(EJEMPLO).sort(), [...CLAVES].sort());
    assert.equal(EJEMPLO.edificios.length, 4);
    assert.equal(EJEMPLO.lugares.length, 10);
    assert.ok(EJEMPLO.lugares.some(l => !l.activo));
    assert.ok(EJEMPLO.lugares.some(l => l.enUso > 0));
    // Dos lugares con el mismo nombre en edificios distintos (se permite)
    const nombres = EJEMPLO.lugares.map(l => l.nombre.toLowerCase());
    assert.ok(nombres.some((n, i) => nombres.indexOf(n) !== i));
    assert.ok(EJEMPLO['tipos-servicio'].some(t => !t.activo));
    assert.ok(EJEMPLO.estados.some(e => e.nombre === 'Activa' && e.enUso > 0));
});

test('dos fuentes no comparten datos y no cambian los de ejemplo', async () => {
    const a = crear(), b = crear();
    const antes = structuredClone(EJEMPLO);
    await a.crear('condiciones', { nombre: 'Rota' });
    assert.equal((await a.listar('condiciones')).length, EJEMPLO.condiciones.length + 1);
    assert.equal((await b.listar('condiciones')).length, EJEMPLO.condiciones.length);
    assert.deepEqual(EJEMPLO, antes);
});

test('listar devuelve copias en el orden de la API (lugares por edificio y luego nombre)', async () => {
    const f = crear();
    (await f.listar('edificios'))[0].nombre = 'Cambiado';
    assert.notEqual((await f.listar('edificios'))[0].nombre, 'Cambiado');
    const lugares = await f.listar('lugares');
    const clave = l => l.edificio + '|' + l.nombre;
    assert.deepEqual(lugares.map(clave), [...lugares].sort((x, y) => x.edificio.localeCompare(y.edificio, 'es') || x.nombre.localeCompare(y.nombre, 'es')).map(clave));
    const tipos = await f.listar('tipos-servicio');
    assert.deepEqual(tipos.map(t => t.nombre), [...tipos].map(t => t.nombre).sort((x, y) => x.localeCompare(y, 'es')));
});

test('en uso de un edificio cuenta también sus lugares, y cambia al agregar o eliminar uno', async () => {
    const f = crear();
    const edificio = (await f.listar('edificios'))[0];
    const lugar = await f.crear('lugares', { nombre: 'Bodega nueva', edificioId: edificio.id });
    assert.equal((await f.listar('edificios')).find(e => e.id === edificio.id).enUso, edificio.enUso + 1);
    await f.eliminar('lugares', lugar.id);
    assert.equal((await f.listar('edificios')).find(e => e.id === edificio.id).enUso, edificio.enUso);
});

test('crear recorta los textos, deja null lo vacío y los lugares nuevos nacen activos', async () => {
    const f = crear();
    const edificio = await f.crear('edificios', { nombre: '  Edificio Z ', ubicacion: '   ', descripcion: ' Biblioteca ' });
    assert.equal(edificio.nombre, 'Edificio Z');
    assert.equal(edificio.ubicacion, null);
    assert.equal(edificio.descripcion, 'Biblioteca');
    assert.equal(edificio.enUso, 0);
    const lugar = await f.crear('lugares', { nombre: 'Aula 1', edificioId: edificio.id });
    assert.equal(lugar.activo, true);
    assert.equal(lugar.edificio, 'Edificio Z');
});

test('crear un lugar sin edificio responde 400 con el campo; un nombre repetido responde 409', async () => {
    const f = crear();
    await assert.rejects(f.crear('lugares', { nombre: 'Aula 99' }), { status: 400, campo: 'edificioId', message: 'Selecciona el edificio del lugar.' });
    const existente = (await f.listar('condiciones'))[0].nombre.toUpperCase();
    await assert.rejects(f.crear('condiciones', { nombre: existente }), { status: 409, campo: 'nombre', message: 'Ya existe un elemento con ese nombre.' });
});

test('actualizar: Activa no se renombra y un lugar en uso no cambia de edificio', async () => {
    const f = crear();
    const activa = (await f.listar('estados')).find(e => e.nombre === 'Activa');
    await assert.rejects(f.actualizar('estados', activa.id, { nombre: 'Disponible' }), { status: 409, campo: 'nombre' });
    // Uno cuyo nombre no exista en el otro edificio: la API revisa el nombre repetido antes que esta regla
    const enUso = (await f.listar('lugares')).find(l => l.nombre === 'Laboratorio de Redes');
    assert.ok(enUso.enUso > 0);
    const otro = (await f.listar('edificios')).find(e => e.id !== enUso.edificioId);
    await assert.rejects(f.actualizar('lugares', enUso.id, { nombre: enUso.nombre, edificioId: otro.id }), { status: 409, campo: 'edificioId' });
});

test('actualizar sin edificio conserva el del lugar; activo cambia y se puede volver', async () => {
    const f = crear();
    const lugar = (await f.listar('lugares'))[0];
    const cambiado = await f.actualizar('lugares', lugar.id, { nombre: 'Renombrado', activo: !lugar.activo });
    assert.equal(cambiado.edificioId, lugar.edificioId);
    assert.equal(cambiado.nombre, 'Renombrado');
    assert.equal(cambiado.activo, !lugar.activo);
});

test('eliminar: lo que está en uso responde 409 con el texto de su catálogo; lo que no, desaparece', async () => {
    const f = crear();
    const tipoEnUso = (await f.listar('tipos-servicio')).find(t => t.enUso > 0);
    await assert.rejects(f.eliminar('tipos-servicio', tipoEnUso.id),
        { status: 409, message: `Lo usan ${tipoEnUso.enUso} registro(s). Desactívalo en lugar de eliminarlo.` });
    const edificioConLugares = (await f.listar('edificios')).find(e => e.enUso > 0);
    await assert.rejects(f.eliminar('edificios', edificioConLugares.id), { status: 409 });
    const libre = (await f.listar('condiciones')).find(c => c.enUso === 0);
    assert.equal(await f.eliminar('condiciones', libre.id), undefined);
    assert.equal((await f.listar('condiciones')).some(c => c.id === libre.id), false);
});

test('una clave o un id que no existen responden 404 con los textos de la API', async () => {
    const f = crear();
    const noCatalogo = { status: 404, message: 'El catálogo debe ser edificios, lugares, tipos-servicio, categorias, condiciones o estados.' };
    await assert.rejects(f.listar('areas'), noCatalogo);
    await assert.rejects(f.crear('areas', { nombre: 'X' }), noCatalogo);
    await assert.rejects(f.actualizar('condiciones', 999, { nombre: 'X' }), { status: 404, message: 'No existe el elemento 999.' });
    await assert.rejects(f.eliminar('condiciones', 999), { status: 404, message: 'No existe el elemento 999.' });
});
