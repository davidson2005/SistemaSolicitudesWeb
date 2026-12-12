// Pruebas de la fuente de ejemplo de "Reportes": arma el ReporteDto como ReporteService. Se corren con: node --test SistemaSolicitudes.Tests/Web/Js
const test = require('node:test');
const assert = require('node:assert/strict');
const { crear, EJEMPLO } = require('../../../SistemaSolicitudesWeb/wwwroot/js/Reportes/fuenteReportes.js');

const TODO_2026 = { desde: '2026-01-01', hasta: '2026-12-10' };

test('ordenes: forma del ReporteDto, columnas de la API y orden por fecha', async () => {
    const r = await crear().ordenes(TODO_2026);
    assert.deepEqual(Object.keys(r).sort(), ['columnas', 'desde', 'filas', 'filtros', 'generado', 'generadoPor', 'hasta', 'titulo', 'totales']);
    assert.equal(r.titulo, 'Reporte de órdenes de trabajo');
    assert.deepEqual(r.columnas, ['Orden', 'Folio', 'Servicio', 'Área', 'Responsable', 'Fecha', 'Estado', 'Prioridad', 'Gasto', 'Monto']);
    assert.equal(r.desde, '2026-01-01T00:00:00');
    assert.equal(r.filas.length, EJEMPLO.ordenes.length);
    const fechas = r.filas.map(f => f[5].split('/').reverse().join('-'));
    assert.deepEqual(fechas, [...fechas].sort());
    assert.equal(r.totales[0], 'Órdenes: ' + EJEMPLO.ordenes.length);
    assert.match(r.totales.at(-1), /^Monto autorizado: \$[\d,]+\.\d{2}$/);
});

test('ordenes: filtros por estado, edificio y lugar, nombrados en el encabezado', async () => {
    const f = crear();
    const cerradas = await f.ordenes({ ...TODO_2026, estado: 'cerrada' });
    assert.ok(cerradas.filas.length > 0 && cerradas.filas.every(x => x[6] === 'Cerrada'));
    assert.deepEqual(cerradas.filtros, ['Estado: Cerrada']);
    const edificio = EJEMPLO.edificios[0];
    const porEdificio = await f.ordenes({ ...TODO_2026, edificioId: edificio.id });
    assert.equal(porEdificio.filas.length, EJEMPLO.ordenes.filter(o => o.edificioId === edificio.id).length);
    assert.deepEqual(porEdificio.filtros, ['Edificio: ' + edificio.nombre]);
    await assert.rejects(f.ordenes({ ...TODO_2026, edificioId: 2, lugarId: 1 }), { status: 400, message: 'El lugar no es de ese edificio.' });
});

test('prestamos: estados de préstamo, totales con piezas y cobrado', async () => {
    const r = await crear().prestamos(TODO_2026);
    assert.equal(r.titulo, 'Reporte de préstamos de herramientas');
    assert.deepEqual(r.columnas, ['Orden', 'Herramienta', 'Técnico', 'Área', 'Piezas', 'Prestada', 'Devuelta', 'Estado', 'Cobrado']);
    assert.ok(r.totales.some(t => /^Prestada: \d+ \(\d+ pieza\(s\)\)$/.test(t)));
    assert.match(r.totales.at(-1), /^Cobrado por pérdidas: /);
    await assert.rejects(crear().prestamos({ ...TODO_2026, estado: 'Cerrada' }), { status: 400, message: 'El estado no es válido.' });
});

test('materiales: una fila por línea de consumo y un total por material', async () => {
    const r = await crear().materiales(TODO_2026);
    assert.equal(r.titulo, 'Reporte de consumo de materiales');
    assert.deepEqual(r.columnas, ['Orden', 'Fecha', 'Área', 'Responsable', 'Estado', 'Código', 'Material', 'Cantidad', 'Unidad']);
    assert.equal(r.totales[0], 'Líneas de consumo: ' + r.filas.length);
    assert.ok(r.totales.slice(1).every(t => /^.+ \(.+\): \d+ .+$/.test(t)));
});

test('rango: sin fechas son los últimos 30 días; los errores de la API como 400', async () => {
    const f = crear();
    const r = await f.ordenes({});
    assert.ok(r.desde < r.hasta);
    await assert.rejects(f.ordenes({ desde: '2026-12-10', hasta: '2026-12-01' }), { status: 400, message: 'La fecha inicial no puede ser posterior a la final.' });
    await assert.rejects(f.ordenes({ desde: '2025-01-01', hasta: '2026-12-10' }), { status: 400, message: 'El rango no puede pasar de 366 días.' });
});

test('más de 2000 filas: 400 con el mensaje de la API', async () => {
    const base = EJEMPLO.ordenes[0];
    const muchas = Array.from({ length: 2001 }, (_, i) => ({ ...base, numControl: 1000 + i }));
    await assert.rejects(crear({ ...EJEMPLO, ordenes: muchas }).ordenes(TODO_2026),
        { status: 400, message: 'El reporte tiene 2001 filas y el máximo es 2000. Acota el rango de fechas o agrega un filtro.' });
});

test('catalogos: técnicos, áreas, edificios y lugares; copia que no cambia el ejemplo', async () => {
    const c = await crear().catalogos();
    assert.ok(c.tecnicos.length && c.areas.length && c.edificios.length && c.lugares.length);
    c.areas.push({ id: 99, nombre: 'x' });
    assert.ok(!EJEMPLO.areas.some(a => a.id === 99));
});

test('totales por estado en el orden del enum de la API (Asignada=1 ... PorAsignar=7, EnDiagnostico=8)', async () => {
    const r = await crear().ordenes(TODO_2026);
    const estados = r.totales.slice(1, -1).map(t => t.split(':')[0]);
    assert.deepEqual(estados, ['EnProceso', 'FinalizadaTecnico', 'Cerrada', 'Cancelada', 'PorAsignar', 'EnDiagnostico']);
    const p = await crear().prestamos(TODO_2026);
    assert.deepEqual(p.totales.slice(1, -1).map(t => t.split(':')[0]), ['Prestada', 'Devuelta', 'Cobrada', 'Solicitada']);
});

test('la hora que la fuente pone es la local, como la API (sin Z): leída en el navegador da la hora de ahora', async () => {
    const valor = (await crear().ordenes({})).generado;
    assert.ok(!valor.endsWith('Z'));
    assert.ok(Math.abs(new Date(valor) - Date.now()) < 120000, valor);
});
