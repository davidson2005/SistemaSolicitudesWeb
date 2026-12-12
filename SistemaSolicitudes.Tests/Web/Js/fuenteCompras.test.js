// Pruebas de la fuente de ejemplo de "Compras recibidas": memoria con la forma de api/Compras.
// Se corren con: node --test SistemaSolicitudes.Tests/Web/Js
const test = require('node:test');
const assert = require('node:assert/strict');
const { crear, EJEMPLO, hoyLocal } = require('../../../SistemaSolicitudesWeb/wwwroot/js/Compras/fuenteCompras.js');

const compraNueva = extra => ({
    fechaRecepcion: hoyLocal(), proveedor: 'Proveedor de prueba', numeroFactura: 'P-1', numeroOrdenCompra: '', numControl: null, observaciones: '',
    partidas: [{ materialId: 1, codHerramientas: null, cantidad: 10, costoUnitario: 12.5 }], ...extra
});

test('los datos de ejemplo tienen compras, artículos y órdenes para elegir', () => {
    assert.ok(EJEMPLO.compras.length >= 6);
    assert.ok(EJEMPLO.ordenes.some(o => o.estado === 'Cancelada'));
    assert.ok(EJEMPLO.herramientas.some(h => h.numeroSerie));
});

test('dos fuentes no comparten datos y no cambian los de ejemplo', async () => {
    const a = crear(), b = crear();
    const antes = structuredClone(EJEMPLO);
    await a.registrar(compraNueva());
    assert.equal((await a.listar({})).total, EJEMPLO.compras.length + 1);
    assert.equal((await b.listar({})).total, EJEMPLO.compras.length);
    assert.deepEqual(EJEMPLO, antes);
});

test('listar: página con la forma de PaginaDto, de la más reciente a la más antigua', async () => {
    const pagina = await crear().listar({ pagina: 1, tamanoPagina: 3 });
    assert.deepEqual(Object.keys(pagina).sort(), ['datos', 'pagina', 'tamanoPagina', 'total']);
    assert.equal(pagina.datos.length, 3);
    const fechas = pagina.datos.map(c => c.fechaRecepcion);
    assert.deepEqual(fechas, [...fechas].sort().reverse());
    assert.ok(Number.isInteger(pagina.datos[0].partidas));
});

test('listar: desde posterior a hasta responde 400 con el mensaje de la API', async () => {
    await assert.rejects(crear().listar({ desde: '2026-12-10', hasta: '2026-12-01' }), { status: 400, message: 'La fecha inicial no puede ser posterior a la final.' });
});

test('registrar suma las existencias, guarda el detalle con importes y total, y aparece primera en la lista', async () => {
    const f = crear();
    const antes = (await f.articulos()).materiales.find(m => m.id === 1).cantidadDisponible;
    const detalle = await f.registrar(compraNueva({ partidas: [
        { materialId: 1, codHerramientas: null, cantidad: 10, costoUnitario: 12.5 },
        { materialId: null, codHerramientas: 1, cantidad: 2, costoUnitario: null }
    ] }));
    assert.equal((await f.articulos()).materiales.find(m => m.id === 1).cantidadDisponible, antes + 10);
    assert.equal(detalle.total, 125);
    assert.equal(detalle.partidas[1].tipo, 'Herramienta');
    assert.equal(detalle.partidas[1].importe, null);
    assert.equal((await f.listar({})).datos[0].id, detalle.id);
    assert.ok(detalle.registradaPor);
});

test('registrar: factura repetida del mismo proveedor responde 409 con el número de compra', async () => {
    const f = crear();
    const existente = EJEMPLO.compras[0];
    await assert.rejects(f.registrar(compraNueva({ proveedor: existente.proveedor.toUpperCase(), numeroFactura: ' ' + existente.numeroFactura + ' ' })),
        { status: 409, message: `Esa factura de ese proveedor ya está registrada (compra ${existente.id}).` });
});

test('registrar: valida el encabezado y las partidas con los mensajes de la API (400)', async () => {
    const f = crear();
    await assert.rejects(f.registrar(compraNueva({ proveedor: '' })), { status: 400, campo: 'proveedor', message: 'Escribe el proveedor.' });
    await assert.rejects(f.registrar(compraNueva({ partidas: [] })), { status: 400, message: 'Agrega al menos una partida.' });
});

test('obtener: detalle de una compra o 404 con el texto de la API', async () => {
    const f = crear();
    const detalle = await f.obtener(EJEMPLO.compras[0].id);
    assert.ok(detalle.partidas.length > 0);
    await assert.rejects(f.obtener(999), { status: 404, message: 'No existe la compra 999.' });
});

test('proveedores: los ya usados, sin repetir y por nombre', async () => {
    const lista = await crear().proveedores();
    assert.deepEqual(lista, [...new Set(lista)].sort((a, b) => a.localeCompare(b, 'es')));
});

test('la hora que la fuente pone es la local, como la API (sin Z): leída en el navegador da la hora de ahora', async () => {
    const valor = (await crear().registrar(compraNueva({ numeroFactura: 'HORA-1' }))).fechaRegistro;
    assert.ok(!valor.endsWith('Z'));
    assert.ok(Math.abs(new Date(valor) - Date.now()) < 120000, valor);
});
