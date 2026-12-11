// Pruebas de la fuente de ejemplo de "Bitácora": memoria con la forma de api/Bitacora. Se corren con: node --test SistemaSolicitudes.Tests/Web/Js
const test = require('node:test');
const assert = require('node:assert/strict');
const { crear, EJEMPLO } = require('../../../SistemaSolicitudesWeb/wwwroot/js/Bitacora/fuenteBitacora.js');

test('consultar: PaginaDto de RegistroBitacoraDto, de lo más reciente a lo más antiguo, 50 por omisión', async () => {
    const p = await crear().consultar({});
    assert.deepEqual(Object.keys(p).sort(), ['datos', 'pagina', 'tamanoPagina', 'total']);
    assert.equal(p.tamanoPagina, 50);
    assert.equal(p.total, EJEMPLO.registros.length);
    assert.ok(p.total > 50, 'hay más de una página de ejemplo');
    assert.deepEqual(Object.keys(p.datos[0]).sort(), ['accion', 'clave', 'detalle', 'entidad', 'fecha', 'id', 'usuario', 'usuarioId']);
    const fechas = p.datos.map(r => r.fecha);
    assert.deepEqual(fechas, [...fechas].sort().reverse());
    assert.ok(p.datos.every(r => typeof r.usuario === 'string' && r.usuario.length > 0));
});

test('consultar: filtros y la fecha inicial posterior a la final como 400', async () => {
    const f = crear();
    const orden = await f.consultar({ entidad: 'Orden', clave: '12' });
    assert.ok(orden.total > 0 && orden.datos.every(r => r.entidad === 'Orden' && r.clave === '12'));
    await assert.rejects(f.consultar({ desde: '2026-12-10', hasta: '2026-12-01' }), { status: 400, message: 'La fecha inicial no puede ser posterior a la final.' });
    const vacia = await f.consultar({ pagina: 99 });
    assert.deepEqual(vacia.datos, []);
    assert.equal(vacia.pagina, 99);
});

test('usuarios: los que aparecen en la bitácora, por nombre', async () => {
    const lista = await crear().usuarios();
    assert.ok(lista.length >= 3);
    assert.deepEqual(lista.map(u => u.nombre), [...lista.map(u => u.nombre)].sort((a, b) => a.localeCompare(b, 'es')));
});

test('purgar: valida el motivo y borra solo lo de más de 2 años; otra fuente no cambia', async () => {
    const f = crear();
    await assert.rejects(f.purgar('  '), { status: 400, message: 'Escribe el motivo de la purga.' });
    const antes = (await f.consultar({})).total;
    const { filas } = await f.purgar('Cierre del ciclo 2024');
    assert.ok(filas > 0);
    assert.equal((await f.consultar({})).total, antes - filas);
    assert.deepEqual(await f.purgar('otra vez'), { filas: 0 });
    assert.equal((await crear().consultar({})).total, EJEMPLO.registros.length);
});
