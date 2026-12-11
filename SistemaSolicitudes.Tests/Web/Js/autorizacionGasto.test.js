// Pruebas de la lógica pura de Finanzas (autorizar el gasto). Se corren con: node --test SistemaSolicitudes.Tests/Web/Js
const test = require('node:test');
const assert = require('node:assert/strict');
const {
    MAXIMO_BYTES, leerMonto, validarAutorizacion, necesitaMotivo, textoDiferencia, cuerpoAutorizacion, textoPendientes, textoResultado,
    filasHistorial, totalAutorizado, filtrarPorPartida
} = require('../../../SistemaSolicitudesWeb/wwwroot/js/Finanzas/autorizacionGasto.js');

const pdf = (extra = {}) => ({ name: 'cotizacion.pdf', type: 'application/pdf', size: 240000, ...extra });
const datos = extra => ({ partida: '35101', monto: '1850', motivo: '', archivo: pdf(), ...extra });
const CON_COSTO = { costoEstimado: 1850 };
const EXTERNA = { costoEstimado: null };

test('leerMonto: como decimal.TryParse con punto decimal (vacío = null, lo demás que no es número = NaN)', () => {
    assert.equal(leerMonto(' 1500.5 '), 1500.5);
    assert.equal(leerMonto('.5'), 0.5);
    assert.equal(leerMonto(''), null);
    for (const malo of ['1,500', '1e3', '-5', '12.3.4', 'abc', '+5']) assert.ok(Number.isNaN(leerMonto(malo)), malo);
});

test('validarAutorizacion: primero lo que revisa el controlador (cotización, peso, monto legible)', () => {
    assert.deepEqual(validarAutorizacion(datos({ archivo: null, partida: '' }), CON_COSTO), { campo: 'cotizacion', mensaje: 'Adjunta la cotización (PDF, JPG o PNG).' });
    assert.deepEqual(validarAutorizacion(datos({ archivo: pdf({ size: MAXIMO_BYTES + 1 }) }), CON_COSTO), { campo: 'cotizacion', mensaje: 'La cotización debe pesar como máximo 5 MB.' });
    assert.deepEqual(validarAutorizacion(datos({ monto: '1,850', partida: '' }), CON_COSTO), { campo: 'monto', mensaje: 'El monto autorizado no es un número válido (usa punto decimal, por ejemplo 1500.50).' });
});

test('validarAutorizacion: luego el servicio (partida, monto, motivo del cambio, cotización)', () => {
    assert.deepEqual(validarAutorizacion(datos({ partida: '3510' }), CON_COSTO), { campo: 'partida', mensaje: 'La partida debe tener exactamente 5 dígitos, por ejemplo 35101.' });
    assert.deepEqual(validarAutorizacion(datos({ partida: '35a01' }), CON_COSTO).campo, 'partida');
    assert.equal(validarAutorizacion(datos({ partida: ' 35101 ' }), CON_COSTO), null);
    const montoMalo = { campo: 'monto', mensaje: 'Escribe el monto autorizado (mayor a cero y con máximo 2 decimales).' };
    for (const m of ['', '0', '0.001', '100000000']) assert.deepEqual(validarAutorizacion(datos({ monto: m }), CON_COSTO), montoMalo, m);
    assert.deepEqual(validarAutorizacion(datos({ monto: '2150' }), CON_COSTO), { campo: 'motivo', mensaje: 'El monto es distinto al costo estimado (1850.00). Escribe el motivo del cambio.' });
    assert.deepEqual(validarAutorizacion(datos({ monto: '2150', motivo: 'x'.repeat(501) }), CON_COSTO), { campo: 'motivo', mensaje: 'El motivo no puede pasar de 500 caracteres.' });
    assert.equal(validarAutorizacion(datos({ monto: '2150', motivo: 'Incluye la instalación.' }), CON_COSTO), null);
    assert.equal(validarAutorizacion(datos({ monto: '1850.00' }), CON_COSTO), null);
    assert.deepEqual(validarAutorizacion(datos({ archivo: pdf({ size: 0 }) }), CON_COSTO), { campo: 'cotizacion', mensaje: 'La cotización debe pesar entre 1 byte y 5 MB.' });
    assert.deepEqual(validarAutorizacion(datos({ archivo: { name: 'cotizacion.docx', type: 'application/vnd.openxmlformats-officedocument.wordprocessingml.document', size: 1000 } }), CON_COSTO),
        { campo: 'cotizacion', mensaje: 'La cotización no es un PDF, JPG o PNG válido.' });
    assert.equal(validarAutorizacion(datos({ archivo: { name: 'COTIZACION.PDF', type: '', size: 1000 } }), CON_COSTO), null);
    assert.equal(validarAutorizacion(datos({ archivo: { name: 'foto.jpeg', type: 'image/jpeg', size: 1000 } }), CON_COSTO), null);
});

test('una orden externa (sin costo estimado) nunca pide motivo', () => {
    assert.equal(validarAutorizacion(datos({ monto: '12800' }), EXTERNA), null);
    assert.equal(necesitaMotivo(null, '12800'), false);
    assert.equal(necesitaMotivo(1850, '1850.00'), false);
    assert.equal(necesitaMotivo(1850, '2150'), true);
    assert.equal(necesitaMotivo(1850, 'abc'), false);
});

test('textoDiferencia: cuánto cambia el monto frente a lo estimado', () => {
    assert.equal(textoDiferencia(1850, '2150'), '$300.00 más que lo estimado.');
    assert.equal(textoDiferencia(1850, '1800.5'), '$49.50 menos que lo estimado.');
    assert.equal(textoDiferencia(1850, '1850'), 'Igual al costo estimado.');
    assert.equal(textoDiferencia(null, '2150'), '');
    assert.equal(textoDiferencia(1850, ''), '');
});

test('cuerpoAutorizacion: los campos del formulario de la API, recortados', () => {
    assert.deepEqual(cuerpoAutorizacion(datos({ partida: ' 35101 ', monto: ' 2150 ', motivo: '  Instalación  ' })),
        { partida: '35101', montoAutorizado: '2150', motivoCambioMonto: 'Instalación' });
});

test('textos de pendientes y de resultado (sin conectar no se cambia nada)', () => {
    assert.equal(textoPendientes(0), 'No hay gastos esperando tu autorización.');
    assert.equal(textoPendientes(1), '1 orden espera la autorización del gasto');
    assert.equal(textoPendientes(3), '3 órdenes esperan la autorización del gasto');
    assert.equal(textoResultado('autorizar', 7, false), 'Pendiente de conectar: aquí se autorizaría el gasto de la orden 7.');
    assert.equal(textoResultado('rechazo', 7, false), 'Pendiente de conectar: aquí se rechazaría la orden 7 con tu motivo.');
    assert.equal(textoResultado('autorizar', 7, true), 'Gasto de la orden 7 autorizado. La orden pasó a En proceso.');
    assert.equal(textoResultado('rechazo', 7, true), 'Orden 7 rechazada. El jefe ejecutor verá tu motivo.');
});

const dec = (paso, resolucion, extra = {}) => ({ paso, resolucion, usuario: 'Laura Chi Ek', fecha: '2026-11-24T10:00:00', motivo: null, partida: null, montoAutorizado: null, ...extra });
const ITEMS = [
    { orden: { numControl: 1, tipoServicio: 'Plomería', estado: 'EnProceso' }, autorizacion: { autorizacion: 'Autorizada', decisiones: [dec('PorVoBo', 'Aprobada'), dec('PorPresupuesto', 'Aprobada', { partida: '35101', montoAutorizado: 9800 })] } },
    { orden: { numControl: 2, tipoServicio: 'Carpintería', estado: 'EnDiagnostico' }, autorizacion: { autorizacion: 'Rechazada', decisiones: [dec('PorPresupuesto', 'Rechazada', { motivo: 'Sin saldo.' })] } },
    { orden: { numControl: 3, tipoServicio: 'Pintura', estado: 'Asignada' }, autorizacion: { autorizacion: 'PorPresupuesto', decisiones: [dec('PorVoBo', 'Aprobada')] } },
    { orden: { numControl: 4, tipoServicio: 'Electricidad', estado: 'Cerrada' }, autorizacion: { autorizacion: 'Autorizada', decisiones: [dec('PorPresupuesto', 'Aprobada', { partida: '24601', montoAutorizado: 5900.5 })] } }
];

test('filasHistorial: una fila por orden con la última decisión de Finanzas, con partida y monto', () => {
    const filas = filasHistorial(ITEMS);
    assert.deepEqual(filas.map(f => f.numControl), [1, 2, 4]);
    assert.equal(filas[0].partida, '35101');
    assert.equal(filas[0].montoAutorizado, 9800);
    assert.equal(filas[1].motivo, 'Sin saldo.');
    assert.equal(filas[2].dondeVa, 'Gasto autorizado · Cerrada');
    assert.equal(totalAutorizado(filas), 15700.5);
    assert.deepEqual(filtrarPorPartida(filas, ' 246').map(f => f.numControl), [4]);
    assert.equal(filtrarPorPartida(filas, '').length, 3);
});

test('el monto se juzga por el texto, como decimal: decimales de más aunque Number los redondee', () => {
    const montoMalo = { campo: 'monto', mensaje: 'Escribe el monto autorizado (mayor a cero y con máximo 2 decimales).' };
    assert.deepEqual(validarAutorizacion(datos({ monto: '1850.0000000000001' }), CON_COSTO), montoMalo);
    assert.deepEqual(validarAutorizacion(datos({ monto: '99999999.990000001' }), CON_COSTO), montoMalo);
    assert.equal(validarAutorizacion(datos({ monto: '1850.000' }), CON_COSTO), null, 'ceros de más al final sí valen');
    assert.deepEqual(validarAutorizacion(datos({ monto: '1'.repeat(30), partida: '' }), CON_COSTO),
        { campo: 'monto', mensaje: 'El monto autorizado no es un número válido (usa punto decimal, por ejemplo 1500.50).' });
});

test('con un monto que no pasaría la regla, ni motivo ni diferencia', () => {
    for (const m of ['1850.001', '0', '0.001', '100000000']) {
        assert.equal(necesitaMotivo(1850, m), false, m);
        assert.equal(textoDiferencia(1850, m), '', m);
    }
});

test('cotización: basta el tipo o la extensión (la API decide por el contenido)', () => {
    assert.equal(validarAutorizacion(datos({ archivo: { name: 'cotizacion.pdf', type: 'application/octet-stream', size: 100 } }), CON_COSTO), null);
    assert.equal(validarAutorizacion(datos({ archivo: { name: 'foto.jpg', type: 'image/pjpeg', size: 100 } }), CON_COSTO), null);
    assert.equal(validarAutorizacion(datos({ archivo: { name: 'sin-extension', type: 'image/png', size: 100 } }), CON_COSTO), null);
    assert.equal(validarAutorizacion(datos({ archivo: { name: 'nota.txt', type: 'text/plain', size: 100 } }), CON_COSTO).campo, 'cotizacion');
});
