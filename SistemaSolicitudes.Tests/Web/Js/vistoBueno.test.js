// Lógica pura de las pantallas del subdirector: el cuerpo del rechazo, los textos, el orden de las pendientes y las filas del
// historial. Se corre con: node --test SistemaSolicitudes.Tests/Web/Js
const test = require('node:test');
const assert = require('node:assert/strict');
const VB = require('../../../SistemaSolicitudesWeb/wwwroot/js/Subdirector/vistoBueno.js');

test('cuerpoRechazo recorta el motivo y lo manda como { motivo }', () => {
    assert.deepEqual(VB.cuerpoRechazo('  Ya hay uno en almacén  '), { motivo: 'Ya hay uno en almacén' });
});

test('cuerpoRechazo no manda nada con un motivo vacío o de solo espacios', () => {
    for (const motivo of ['', '   ', '\n\t ', null, undefined])
        assert.equal(VB.cuerpoRechazo(motivo), null, String(motivo));
});

test('cuerpoRechazo acepta 500 caracteres y rechaza 501 (el límite de la API)', () => {
    assert.equal(VB.MAXIMO_MOTIVO, 500);
    assert.deepEqual(VB.cuerpoRechazo('a'.repeat(500)), { motivo: 'a'.repeat(500) });
    assert.equal(VB.cuerpoRechazo('a'.repeat(501)), null);
});

test('textoResultado distingue la vista sin conectar de la conectada', () => {
    assert.equal(VB.textoResultado('vistoBueno', 12, false), 'Pendiente de conectar: aquí se daría el visto bueno a la orden 12.');
    assert.equal(VB.textoResultado('rechazo', 12, false), 'Pendiente de conectar: aquí se rechazaría la orden 12 con tu motivo.');
    assert.equal(VB.textoResultado('vistoBueno', 12, true), 'Visto bueno dado a la orden 12. El gasto pasó a Finanzas.');
    assert.equal(VB.textoResultado('rechazo', 12, true), 'Orden 12 rechazada. El jefe ejecutor verá tu motivo.');
});

test('textoPendientes usa singular y plural', () => {
    assert.equal(VB.textoPendientes(0), 'No hay órdenes esperando tu visto bueno.');
    assert.equal(VB.textoPendientes(1), '1 orden espera tu visto bueno');
    assert.equal(VB.textoPendientes(3), '3 órdenes esperan tu visto bueno');
});

test('esExterna se fija en el proveedor externo', () => {
    assert.equal(VB.esExterna({ proveedorExterno: 'Refrigeración del Norte' }), true);
    for (const proveedorExterno of [null, '', undefined])
        assert.equal(VB.esExterna({ proveedorExterno }), false, String(proveedorExterno));
});

test('ordenarPendientes pone primero las urgentes y después la más antigua, sin mutar', () => {
    const entrada = [
        { numControl: 5, prioridad: 'Normal', fechaRealizacion: '2026-12-01T09:00:00' },
        { numControl: 7, prioridad: 'Urgente', fechaRealizacion: '2026-12-03T09:00:00' },
        { numControl: 9, prioridad: 'Normal', fechaRealizacion: '2026-11-28T09:00:00' },
        { numControl: 8, prioridad: 'Urgente', fechaRealizacion: '2026-12-02T09:00:00' }
    ];
    const copia = structuredClone(entrada);
    assert.deepEqual(VB.ordenarPendientes(entrada).map(o => o.numControl), [8, 7, 9, 5]);
    assert.deepEqual(entrada, copia);
});

test('ordenarPendientes desempata la misma fecha por número de orden', () => {
    const fecha = '2026-12-01T09:00:00';
    const ordenes = [{ numControl: 4, prioridad: 'Normal', fechaRealizacion: fecha }, { numControl: 2, prioridad: 'Normal', fechaRealizacion: fecha }];
    assert.deepEqual(VB.ordenarPendientes(ordenes).map(o => o.numControl), [2, 4]);
});

test('ultimaDecisionDelPaso toma la última decisión de ese paso', () => {
    const decisiones = [
        { paso: 'PorValidar', resolucion: 'Aprobada' },
        { paso: 'PorVoBo', resolucion: 'Rechazada' },
        { paso: 'Rechazada', resolucion: 'Reabierta' },
        { paso: 'PorVoBo', resolucion: 'Aprobada' }
    ];
    assert.equal(VB.ultimaDecisionDelPaso(decisiones, 'PorVoBo').resolucion, 'Aprobada');
    assert.equal(VB.ultimaDecisionDelPaso(decisiones, 'PorPresupuesto'), null);
    assert.equal(VB.ultimaDecisionDelPaso(null, 'PorVoBo'), null);
    assert.equal(VB.ultimaDecisionDelPaso(undefined, 'PorVoBo'), null);
});

test('textoPaso, textoResolucion y textoDecision', () => {
    assert.equal(VB.textoPaso('PorValidar'), 'Validación del jefe ejecutor');
    assert.equal(VB.textoPaso('PorVoBo'), 'Visto bueno del subdirector');
    assert.equal(VB.textoPaso('PorPresupuesto'), 'Finanzas');
    assert.equal(VB.textoPaso('Rechazada'), 'Después del rechazo');
    assert.equal(VB.textoPaso('Otro'), 'Otro');
    assert.equal(VB.textoResolucion('Aprobada'), 'Aprobada');
    assert.equal(VB.textoResolucion('Rechazada'), 'Rechazada');
    assert.equal(VB.textoResolucion('Reabierta'), 'Reabierta');
    assert.equal(VB.textoResolucion('Cancelada'), 'Orden cancelada');
    assert.equal(VB.textoDecision('Aprobada'), 'Visto bueno');
    assert.equal(VB.textoDecision('Rechazada'), 'Rechazada');
});

test('textoDondeVa dice en qué va el gasto, y una orden cancelada gana', () => {
    const estado = e => (e === 'EnProceso' ? 'En proceso' : e);
    assert.equal(VB.textoDondeVa('PorPresupuesto', 'EnDiagnostico'), 'En Finanzas');
    assert.equal(VB.textoDondeVa('Autorizada', 'EnProceso', estado), 'Gasto autorizado · En proceso');
    assert.equal(VB.textoDondeVa('Rechazada', 'EnDiagnostico'), 'Rechazada: espera al jefe ejecutor');
    assert.equal(VB.textoDondeVa('PorValidar', 'EnDiagnostico'), 'Reabierta: la revisa el jefe ejecutor');
    assert.equal(VB.textoDondeVa('PorVoBo', 'Asignada'), 'Espera otra vez el visto bueno');
    assert.equal(VB.textoDondeVa('Rechazada', 'Cancelada'), 'Orden cancelada');
    assert.equal(VB.textoDondeVa('Autorizada', 'Cancelada'), 'Orden cancelada');
});

test('textoEstadoOrden conoce los 8 estados de la orden (no los textos del técnico)', () => {
    assert.equal(VB.textoEstadoOrden('PorAsignar'), 'Por asignar');
    assert.equal(VB.textoEstadoOrden('Asignada'), 'Asignada');
    assert.equal(VB.textoEstadoOrden('EnDiagnostico'), 'En diagnóstico');
    assert.equal(VB.textoEstadoOrden('EnProceso'), 'En proceso');
    assert.equal(VB.textoEstadoOrden('EnPausa'), 'En pausa');
    assert.equal(VB.textoEstadoOrden('FinalizadaTecnico'), 'Terminada por el técnico');
    assert.equal(VB.textoEstadoOrden('Cerrada'), 'Cerrada');
    assert.equal(VB.textoEstadoOrden('Cancelada'), 'Cancelada');
    assert.equal(VB.textoEstadoOrden('Otro'), 'Otro');
});

test('filasHistorial usa por omisión el texto de la orden, no el nombre del enum', () => {
    const [fila] = VB.filasHistorial([item(4, [{ paso: 'PorVoBo', resolucion: 'Aprobada', usuario: 'R', fecha: '2026-11-12T09:00:00' }], 'Autorizada', 'FinalizadaTecnico')]);
    assert.equal(fila.dondeVa, 'Gasto autorizado · Terminada por el técnico');
});

const item = (numControl, decisiones, autorizacion = 'PorPresupuesto', estado = 'EnDiagnostico') => ({
    orden: { numControl, tipoServicio: 'Plomería', estado },
    autorizacion: { autorizacion, decisiones }
});

test('filasHistorial omite las órdenes sin decisión de visto bueno y toma la última', () => {
    const filas = VB.filasHistorial([
        item(1, [{ paso: 'PorValidar', resolucion: 'Aprobada', usuario: 'A', fecha: '2026-12-01T09:00:00' }]),
        item(2, [
            { paso: 'PorVoBo', resolucion: 'Rechazada', usuario: 'B', fecha: '2026-12-02T09:00:00' },
            { paso: 'PorVoBo', resolucion: 'Aprobada', usuario: 'C', fecha: '2026-12-04T09:00:00' }
        ])
    ]);
    assert.equal(filas.length, 1);
    assert.deepEqual(filas[0], {
        numControl: 2, tipoServicio: 'Plomería', resolucion: 'Aprobada', fecha: '2026-12-04T09:00:00', usuario: 'C', dondeVa: 'En Finanzas'
    });
});

test('filtrarHistorial y ordenarHistorial', () => {
    const filas = [
        { numControl: 1, resolucion: 'Aprobada', fecha: '2026-12-02T09:00:00' },
        { numControl: 2, resolucion: 'Rechazada', fecha: '2026-12-05T09:00:00' },
        { numControl: 3, resolucion: 'Aprobada', fecha: '2026-11-30T09:00:00' }
    ];
    const copia = structuredClone(filas);
    assert.equal(VB.filtrarHistorial(filas, '').length, 3);
    assert.deepEqual(VB.filtrarHistorial(filas, 'Aprobada').map(f => f.numControl), [1, 3]);
    assert.deepEqual(VB.filtrarHistorial(filas, 'Rechazada').map(f => f.numControl), [2]);
    assert.deepEqual(VB.ordenarHistorial(filas, 'recientes').map(f => f.numControl), [2, 1, 3]);
    assert.deepEqual(VB.ordenarHistorial(filas, 'antiguas').map(f => f.numControl), [3, 1, 2]);
    assert.deepEqual(filas, copia);
});

test('enfriamiento ignora lo que llega antes de que pase la espera (el segundo clic de un doble clic)', () => {
    let ahora = 1000;
    const pausa = VB.enfriamiento(600, () => ahora);
    assert.equal(pausa.activo(), false);
    pausa.marcar();
    ahora = 1599;
    assert.equal(pausa.activo(), true);
    ahora = 1600;
    assert.equal(pausa.activo(), false);
});

test('la espera del enfriamiento cubre un doble clic lento (500 ms en Windows)', () => {
    assert.ok(VB.ESPERA_TRAS_CAMBIO_MS >= 500);
});

test('textoContador cuenta como la validación: sin los espacios del principio y del final', () => {
    assert.equal(VB.textoContador(''), '0 de 500 caracteres');
    assert.equal(VB.textoContador('   motivo  '), '6 de 500 caracteres');
    assert.equal(VB.textoContador(' ' + 'a'.repeat(500) + '   '), '500 de 500 caracteres');
    assert.equal(VB.textoContador(null), '0 de 500 caracteres');
});

test('textoDetalleVacio no pide elegir cuando ya no queda ninguna orden', () => {
    assert.equal(VB.textoDetalleVacio(3), 'Elige una orden de la lista.');
    assert.equal(VB.textoDetalleVacio(0), 'No quedan órdenes esperando tu visto bueno.');
});

test('textoMoneda y textoFecha en formato de México', () => {
    assert.equal(VB.textoMoneda(4850), '$4,850.00');
    assert.equal(VB.textoMoneda(null), '');
    assert.equal(VB.textoMoneda(undefined), '');
    assert.equal(VB.textoFecha('2026-12-05T10:30:00'), '05/12/2026');
    assert.equal(VB.textoFecha(null), '');
});
