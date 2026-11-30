// Lógica pura de "Mis órdenes" del técnico: textos, qué panel toca y las validaciones que repiten los límites de la API para no mandar
// nada inválido (dictamen, fotos, pausa, informe final). Se corre con: node --test SistemaSolicitudes.Tests/Web/Js
const test = require('node:test');
const assert = require('node:assert/strict');
const { textoEstado, accionDe, textoAutorizacion, textoOrdenes, validarFotos, validarDictamen, formularioDictamen, cuerpoPausa, validarFinalizar, cuerpoFinalizar } =
    require('../../../SistemaSolicitudesWeb/wwwroot/js/Tecnico/trabajo.js');

const MB = 1024 * 1024;
const foto = (name = 'a.jpg', type = 'image/jpeg', size = 1000) => ({ name, type, size });
const dictamen = (extra = {}) => ({ descripcion: 'Capacitor dañado', requiereCompra: false, costo: '', refacciones: '', dias: '2', ...extra });
const linea = (materialId, cantidad, disponible = 10, nombre = 'Foco') => ({ materialId, nombre, cantidad, disponible });

// ---- Textos ----

test('textoEstado dice el estado en palabras de la persona y no muestra el nombre del enum', () => {
    assert.equal(textoEstado('Asignada'), 'Por empezar');
    assert.equal(textoEstado('EnDiagnostico'), 'En diagnóstico');
    assert.equal(textoEstado('EnProceso'), 'En proceso');
    assert.equal(textoEstado('EnPausa'), 'En pausa');
    assert.equal(textoEstado('FinalizadaTecnico'), 'Esperando el cierre');
    for (const raro of ['Nuevo', undefined, null, '', 'constructor'])
        assert.equal(textoEstado(raro), 'En seguimiento', String(raro));
});

test('textoAutorizacion explica en qué paso va el gasto', () => {
    assert.equal(textoAutorizacion('PorValidar'), 'Esperando la validación del jefe ejecutor');
    assert.equal(textoAutorizacion('PorVoBo'), 'Esperando el visto bueno del subdirector');
    assert.equal(textoAutorizacion('PorPresupuesto'), 'Esperando que Finanzas valide la partida');
    assert.equal(textoAutorizacion('Autorizada'), 'Gasto autorizado');
    assert.equal(textoAutorizacion('Rechazada'), 'El gasto fue rechazado: el jefe ejecutor decide cómo sigue');
    assert.equal(textoAutorizacion('NoRequiere'), 'No requiere gasto');
    assert.equal(textoAutorizacion('Otro'), 'En revisión');
    assert.equal(textoAutorizacion(undefined), 'En revisión');
});

test('textoOrdenes concuerda en cero, singular y plural', () => {
    assert.equal(textoOrdenes(0), 'No tienes órdenes abiertas.');
    assert.equal(textoOrdenes(1), '1 orden abierta');
    assert.equal(textoOrdenes(3), '3 órdenes abiertas');
});

// ---- Qué toca hacer ----

test('accionDe elige el panel según el estado de la orden', () => {
    assert.equal(accionDe('Asignada', false), 'empezar');
    assert.equal(accionDe('EnDiagnostico', false), 'dictamen');
    assert.equal(accionDe('EnDiagnostico', true), 'esperarAutorizacion');
    assert.equal(accionDe('EnProceso', true), 'ejecutar');
    assert.equal(accionDe('EnPausa', true), 'reanudar');
    assert.equal(accionDe('FinalizadaTecnico', true), 'esperarCierre');
});

test('accionDe no ofrece nada en estados que no son del técnico', () => {
    for (const estado of ['PorAsignar', 'Cerrada', 'Cancelada', 'Nuevo', undefined])
        assert.equal(accionDe(estado, false), 'ninguna', String(estado));
});

// ---- Fotos ----

test('validarFotos acepta de 1 a 6 fotos JPG o PNG de hasta 5 MB', () => {
    assert.equal(validarFotos([foto()]), null);
    assert.equal(validarFotos([foto('a.png', 'image/png', 5 * MB)]), null);
    assert.equal(validarFotos(Array.from({ length: 6 }, (_, i) => foto(`f${i}.jpg`))), null);
});

test('validarFotos pide al menos una y rechaza más de seis', () => {
    assert.equal(validarFotos([]), 'Agrega al menos una foto del estado en que encontraste el equipo.');
    assert.equal(validarFotos(Array.from({ length: 7 }, (_, i) => foto(`f${i}.jpg`))), 'Un dictamen lleva como máximo 6 fotos.');
});

test('validarFotos dice cuál foto falla y por qué', () => {
    assert.equal(validarFotos([foto('animada.gif', 'image/gif')]), 'La foto "animada.gif" no es JPG ni PNG.');
    assert.equal(validarFotos([foto('doc.pdf', 'application/pdf')]), 'La foto "doc.pdf" no es JPG ni PNG.');
    assert.equal(validarFotos([foto('vacia.jpg', 'image/jpeg', 0)]), 'La foto "vacia.jpg" está vacía.');
    assert.equal(validarFotos([foto('grande.jpg', 'image/jpeg', 5 * MB + 1)]), 'La foto "grande.jpg" pesa más de 5 MB.');
    assert.equal(validarFotos([foto('ok.jpg'), foto('mala.gif', 'image/gif'), foto('grande.png', 'image/png', 6 * MB)]), 'La foto "mala.gif" no es JPG ni PNG.');
});

// ---- Dictamen ----

test('validarDictamen acepta un dictamen sin compra y uno con compra', () => {
    assert.equal(validarDictamen(dictamen()), null);
    assert.equal(validarDictamen(dictamen({ requiereCompra: true, costo: '1500.50', refacciones: 'Capacitor 35 µF' })), null);
});

test('validarDictamen exige la descripción y respeta su límite', () => {
    for (const descripcion of ['', '   ', '\n\t'])
        assert.equal(validarDictamen(dictamen({ descripcion })), 'Describe el diagnóstico.', JSON.stringify(descripcion));
    assert.equal(validarDictamen(dictamen({ descripcion: 'a'.repeat(1000) })), null);
    assert.equal(validarDictamen(dictamen({ descripcion: 'a'.repeat(1001) })), 'La descripción no puede pasar de 1000 caracteres.');
    assert.equal(validarDictamen(dictamen({ descripcion: ' ' + 'a'.repeat(1000) + ' ' })), null);
});

test('validarDictamen exige los días estimados enteros de 1 a 365', () => {
    const mensaje = 'El tiempo estimado debe estar entre 1 y 365 días.';
    for (const dias of ['', '0', '366', '1.5', 'abc', '-1', ' '])
        assert.equal(validarDictamen(dictamen({ dias })), mensaje, JSON.stringify(dias));
    for (const dias of ['1', '365', ' 7 '])
        assert.equal(validarDictamen(dictamen({ dias })), null, JSON.stringify(dias));
});

test('validarDictamen con compra exige un costo mayor a cero, con punto y máximo 2 decimales', () => {
    const mensaje = 'Escribe el costo estimado mayor a cero, con punto decimal y máximo 2 decimales (por ejemplo 1500.50).';
    for (const costo of ['', '0', '0.00', '-5', '1500,50', '1.234', 'abc', '1e3', '.5'])
        assert.equal(validarDictamen(dictamen({ requiereCompra: true, costo })), mensaje, JSON.stringify(costo));
    for (const costo of ['100', '1500.50', '0.5', ' 20.1 '])
        assert.equal(validarDictamen(dictamen({ requiereCompra: true, costo })), null, JSON.stringify(costo));
});

test('validarDictamen con compra respeta el costo máximo de la API (99999999.99) con su propio mensaje', () => {
    assert.equal(validarDictamen(dictamen({ requiereCompra: true, costo: '99999999.99' })), null);
    assert.equal(validarDictamen(dictamen({ requiereCompra: true, costo: '100000000' })), 'El costo estimado no puede pasar de 99999999.99.');
    assert.equal(validarDictamen(dictamen({ requiereCompra: true, costo: '100000000.00' })), 'El costo estimado no puede pasar de 99999999.99.');
});

test('formularioDictamen sin compra no manda refacciones aunque el campo (oculto) tenga texto', () => {
    const datos = formularioDictamen(dictamen({ requiereCompra: false, refacciones: 'Capacitor' }), [new File(['x'], 'a.jpg', { type: 'image/jpeg' })]);
    assert.equal(datos.has('refacciones'), false);
});

test('validarDictamen sin compra no revisa el costo', () => {
    for (const costo of ['', '0', 'abc', '1,5'])
        assert.equal(validarDictamen(dictamen({ requiereCompra: false, costo })), null, JSON.stringify(costo));
});

test('validarDictamen respeta el límite de las refacciones y devuelve el primer error', () => {
    assert.equal(validarDictamen(dictamen({ refacciones: 'a'.repeat(500) })), null);
    assert.equal(validarDictamen(dictamen({ refacciones: 'a'.repeat(501) })), 'Las refacciones no pueden pasar de 500 caracteres.');
    assert.equal(validarDictamen(dictamen({ descripcion: '', dias: '0' })), 'Describe el diagnóstico.');
});

test('formularioDictamen arma los campos que espera la API', () => {
    const f1 = new File(['x'], 'a.jpg', { type: 'image/jpeg' });
    const f2 = new File(['y'], 'b.png', { type: 'image/png' });
    const datos = formularioDictamen(dictamen({ descripcion: '  Capacitor dañado  ', requiereCompra: true, costo: ' 1500.50 ', refacciones: ' Capacitor ', dias: '3' }), [f1, f2]);

    assert.equal(datos.get('descripcion'), 'Capacitor dañado');
    assert.equal(datos.get('requiereCompra'), 'true');
    assert.equal(datos.get('costoEstimado'), '1500.50');
    assert.equal(datos.get('refacciones'), 'Capacitor');
    assert.equal(datos.get('diasEstimados'), '3');
    assert.deepEqual(datos.getAll('fotos').map(f => f.name), ['a.jpg', 'b.png']);
});

test('formularioDictamen sin compra no manda costo y sin refacciones no manda el campo', () => {
    const datos = formularioDictamen(dictamen({ costo: '999', refacciones: '   ' }), [new File(['x'], 'a.jpg', { type: 'image/jpeg' })]);

    assert.equal(datos.get('requiereCompra'), 'false');
    assert.equal(datos.has('costoEstimado'), false);
    assert.equal(datos.has('refacciones'), false);
    assert.equal(datos.getAll('fotos').length, 1);
});

// ---- Pausa ----

test('cuerpoPausa recorta el motivo y lo manda como { motivo }', () => {
    assert.deepEqual(cuerpoPausa('  Falta una refacción  '), { motivo: 'Falta una refacción' });
});

test('cuerpoPausa no manda nada con un motivo vacío o que pasa de 500', () => {
    for (const motivo of ['', '   ', '\n', null, undefined])
        assert.equal(cuerpoPausa(motivo), null, String(motivo));
    assert.deepEqual(cuerpoPausa('a'.repeat(500)), { motivo: 'a'.repeat(500) });
    assert.equal(cuerpoPausa('a'.repeat(501)), null);
});

// ---- Informe final ----

test('validarFinalizar acepta el informe sin material y con material', () => {
    assert.equal(validarFinalizar('Se cambió el capacitor', []), null);
    assert.equal(validarFinalizar('Se cambió el capacitor', [linea(1, 2), linea(2, 10, 10, 'Cable')]), null);
});

test('validarFinalizar exige el trabajo realizado y respeta su límite', () => {
    for (const trabajo of ['', '   ', null, undefined])
        assert.equal(validarFinalizar(trabajo, []), 'Describe el trabajo realizado.', String(trabajo));
    assert.equal(validarFinalizar('a'.repeat(1000), []), null);
    assert.equal(validarFinalizar('a'.repeat(1001), []), 'El trabajo realizado no puede pasar de 1000 caracteres.');
});

test('validarFinalizar rechaza cantidades que no son enteros mayores a cero', () => {
    const mensaje = 'Cada material debe llevar una cantidad entera mayor a cero.';
    for (const cantidad of [0, -1, 1.5, NaN])
        assert.equal(validarFinalizar('Listo', [linea(1, cantidad)]), mensaje, String(cantidad));
});

test('validarFinalizar rechaza el mismo material dos veces', () => {
    assert.equal(validarFinalizar('Listo', [linea(1, 1), linea(2, 1), linea(1, 2)]), 'No repitas el mismo material: suma sus cantidades en una sola línea.');
});

test('validarFinalizar rechaza más de lo disponible y dice cuánto hay', () => {
    assert.equal(validarFinalizar('Listo', [linea(1, 11, 10, 'Foco')]), 'No hay suficiente Foco: hay 10.');
    assert.equal(validarFinalizar('Listo', [linea(1, 10, 10, 'Foco')]), null);
});

test('validarFinalizar rechaza más de 30 líneas', () => {
    const treinta = Array.from({ length: 30 }, (_, i) => linea(i + 1, 1));
    assert.equal(validarFinalizar('Listo', treinta), null);
    assert.equal(validarFinalizar('Listo', [...treinta, linea(31, 1)]), 'Una orden no puede declarar más de 30 materiales.');
});

test('cuerpoFinalizar manda el texto recortado y solo el material y la cantidad de cada línea', () => {
    assert.deepEqual(cuerpoFinalizar('  Se cambió el capacitor  ', [linea(1, 2, 10, 'Foco'), linea(2, 5, 8, 'Cable')]), {
        trabajoRealizado: 'Se cambió el capacitor',
        materiales: [{ materialId: 1, cantidad: 2 }, { materialId: 2, cantidad: 5 }]
    });
    assert.deepEqual(cuerpoFinalizar('Listo', []), { trabajoRealizado: 'Listo', materiales: [] });
});
