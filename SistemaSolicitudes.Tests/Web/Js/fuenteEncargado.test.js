// Pruebas de la fuente de ejemplo del jefe ejecutor. Se corren con: node --test SistemaSolicitudes.Tests/Web/Js
const test = require('node:test');
const assert = require('node:assert/strict');
const { crear } = require('../../../SistemaSolicitudesWeb/wwwroot/js/Encargado/fuenteEncargado.js');

test('solicitudes: por aceptar (Pendiente) y sin orden (Aceptada), con la forma de la API', async () => {
    const f = crear();
    assert.equal(f.conectado, false);
    const pendientes = await f.solicitudesPorAceptar();
    const sinOrden = await f.solicitudesSinOrden();
    assert.ok(pendientes.length >= 2 && pendientes.every(s => s.estado === 'Pendiente'));
    assert.ok(sinOrden.length >= 2 && sinOrden.every(s => s.folio && s.descripcion && s.area));
    assert.ok(sinOrden.some(s => s.ejecucion === 'Externo'));
    assert.equal((await f.solicitud(pendientes[0].folio)).folio, pendientes[0].folio);
    await assert.rejects(f.solicitud('SOL-NO'), { status: 404, message: 'No existe la solicitud SOL-NO.' });
});

test('acciones de solicitudes y de la orden validan como la API (400 con campo) y no cambian nada', async () => {
    const f = crear();
    const folio = (await f.solicitudesPorAceptar())[0].folio;
    await assert.rejects(f.rechazarSolicitud(folio, ' '), { status: 400, message: 'El motivo del rechazo es obligatorio.' });
    await f.aceptar(folio);
    assert.ok((await f.solicitudesPorAceptar()).some(s => s.folio === folio));
    const { tiposServicio, tecnicos } = await f.catalogosOrden();
    assert.ok(tiposServicio.length && tecnicos.every(t => Number.isInteger(t.carga)));
    const sinOrden = (await f.solicitudesSinOrden())[0].folio;
    await assert.rejects(f.crearOrden({ folio: sinOrden, tipoServicioId: 0, trabajo: 'x', tipoGestion: 'Correctivo', ejecucion: 'Interno' }),
        { status: 400, campo: 'tipoServicioId' });
});

test('autorizaciones: por validar y rechazadas (no canceladas), con dictamen y decisiones', async () => {
    const f = crear();
    const porValidar = await f.porValidar();
    const rechazadas = await f.rechazadas();
    assert.ok(porValidar.length >= 2);
    for (const o of porValidar) assert.equal((await f.autorizacion(o.numControl)).autorizacion, 'PorValidar');
    for (const o of rechazadas) assert.notEqual(o.estado, 'Cancelada');
    assert.ok(rechazadas.length >= 1);
    await assert.rejects(f.reabrir(rechazadas[0].numControl, ''), { status: 400, message: 'Escribe la nota para reabrir la autorización.' });
    await assert.rejects(f.cancelarOrden(rechazadas[0].numControl, ''), { status: 400, message: 'Escribe el motivo de la cancelación.' });
});

test('por cerrar: órdenes terminadas por el técnico; una con herramientas sin devolver da el 409 de la API', async () => {
    const f = crear();
    const lista = await f.porCerrar();
    assert.ok(lista.length >= 2 && lista.every(o => o.estado === 'FinalizadaTecnico'));
    const conPrestamo = [];
    for (const o of lista) if ((await f.prestamosDeOrden(o.numControl)).some(p => p.estado === 'Prestada')) conPrestamo.push(o.numControl);
    assert.equal(conPrestamo.length, 1);
    await assert.rejects(f.cerrar(conPrestamo[0], 'secreta'),
        { status: 409, message: 'La orden tiene herramientas prestadas sin devolver. Recíbelas o repórtalas como perdidas antes de cerrarla.' });
    await assert.rejects(f.cerrar(lista.find(o => o.numControl !== conPrestamo[0]).numControl, ''), { status: 400, message: 'Escribe tu contraseña para cerrar la orden.' });
    await assert.rejects(f.noCerrar(lista[0].numControl, ' '), { status: 400, message: 'Escribe el motivo por el que no cierras la orden.' });
});

test('préstamos por estado, con la forma de PrestamoDto más el valor de reposición; acciones validadas', async () => {
    const f = crear();
    const pedidas = await f.prestamos('Solicitada');
    const prestadas = await f.prestamos('Prestada');
    const perdidas = await f.prestamos('Perdida');
    assert.ok(pedidas.length && prestadas.length && perdidas.length);
    assert.ok(['id', 'numControl', 'herramienta', 'cantidad', 'tecnico', 'fechaPrestamo', 'estado', 'valorReposicion'].every(k => k in prestadas[0]));
    assert.ok((await f.condiciones()).length >= 2);
    await assert.rejects(f.rechazarPrestamo(pedidas[0].id, ''), { status: 400, message: 'Escribe el motivo.' });
    await assert.rejects(f.perdida(prestadas[0].id, ''), { status: 400, message: 'Escribe la observación.' });
    await f.recibir(prestadas[0].id, { observaciones: '', condicionId: null });
    assert.equal((await f.prestamos('Prestada')).length, prestadas.length);
});
