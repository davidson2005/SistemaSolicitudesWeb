// Pruebas de la fuente de ejemplo de Finanzas. Se corren con: node --test SistemaSolicitudes.Tests/Web/Js
const test = require('node:test');
const assert = require('node:assert/strict');
const { crear } = require('../../../SistemaSolicitudesWeb/wwwroot/js/Finanzas/fuenteFinanzas.js');

const pdf = { name: 'cotizacion.pdf', type: 'application/pdf', size: 1000 };

test('pendientes: solo las órdenes que esperan a Finanzas, con la forma de OrdenListaDto', async () => {
    const f = crear();
    assert.equal(f.conectado, false);
    const lista = await f.pendientes();
    assert.ok(lista.length >= 3);
    for (const o of lista) assert.equal((await f.autorizacion(o.numControl)).autorizacion, 'PorPresupuesto');
    assert.ok(lista.some(o => o.proveedorExterno), 'hay una externa (sin dictamen)');
    assert.ok(lista.some(o => o.prioridad === 'Urgente'));
});

test('detalle, dictamen (null si es externa) y autorización; 404 con el texto de la API', async () => {
    const f = crear();
    const [interna, externa] = [(await f.pendientes()).find(o => !o.proveedorExterno), (await f.pendientes()).find(o => o.proveedorExterno)];
    assert.ok((await f.dictamen(interna.numControl)).costoEstimado > 0);
    assert.equal(await f.dictamen(externa.numControl), null);
    assert.equal((await f.detalle(interna.numControl)).numControl, interna.numControl);
    await assert.rejects(f.detalle(999), { status: 404, message: 'No existe la orden 999.' });
});

test('autorizar: valida como la API (400 con campo) y, sin conectar, no cambia nada', async () => {
    const f = crear();
    const o = (await f.pendientes()).find(x => !x.proveedorExterno);
    const costo = (await f.autorizacion(o.numControl)).costoEstimado;
    await assert.rejects(f.autorizar(o.numControl, { partida: '123', monto: String(costo), motivo: '' }, pdf),
        { status: 400, campo: 'partida', message: 'La partida debe tener exactamente 5 dígitos, por ejemplo 35101.' });
    await f.autorizar(o.numControl, { partida: '35101', monto: String(costo), motivo: '' }, pdf);
    assert.equal((await f.autorizacion(o.numControl)).autorizacion, 'PorPresupuesto');
    await assert.rejects(f.autorizar(999, { partida: '35101', monto: '10', motivo: '' }, pdf), { status: 404 });
});

test('rechazar: el motivo primero (como la API) y no cambia nada', async () => {
    const f = crear();
    const n = (await f.pendientes())[0].numControl;
    await assert.rejects(f.rechazar(n, '  '), { status: 400, message: 'Escribe el motivo del rechazo.' });
    await f.rechazar(n, 'Sin saldo en la partida.');
    assert.equal((await f.autorizacion(n)).autorizacion, 'PorPresupuesto');
});

test('historial: órdenes con una decisión de Finanzas, autorizadas y rechazadas', async () => {
    const items = await crear().historial();
    const resoluciones = items.map(i => i.autorizacion.decisiones.filter(d => d.paso === 'PorPresupuesto').at(-1)?.resolucion);
    assert.ok(resoluciones.includes('Aprobada') && resoluciones.includes('Rechazada'));
    assert.ok(resoluciones.every(Boolean));
});
