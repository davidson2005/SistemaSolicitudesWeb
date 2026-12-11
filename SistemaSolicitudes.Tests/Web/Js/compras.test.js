// Pruebas de la lógica pura de "Compras recibidas". Se corren con: node --test SistemaSolicitudes.Tests/Web/Js
const test = require('node:test');
const assert = require('node:assert/strict');
const {
    validarEncabezado, validarPartidas, facturaRepetida, total, importe, articulosValidos, filtrar, paginar,
    existenciaQueQuedara, fechaMenosDias, dinero, primeroVisible, esClicSimple
} = require('../../../SistemaSolicitudesWeb/wwwroot/js/Compras/compras.js');

const HOY = '2026-12-10';
const ORDENES = [{ numControl: 4, estado: 'FinalizadaTecnico' }, { numControl: 9, estado: 'Cancelada' }];
const MATERIALES = [
    { id: 1, codigo: 'CAB-12', nombre: 'Cable 12', unidadMedida: 'metro', cantidadDisponible: 240 },
    { id: 2, codigo: 'FOC-60', nombre: 'Foco 60 W', unidadMedida: 'pieza', cantidadDisponible: 999990 }
];
const HERRAMIENTAS = [
    { id: 1, nombre: 'Taladro', marca: 'Bosch', numeroSerie: null, cantidad: 6, estado: 'Activa' },
    { id: 2, nombre: 'Multímetro', marca: 'Fluke', numeroSerie: 'FL-1', cantidad: 1, estado: 'Activa' },
    { id: 3, nombre: 'Soldadora', marca: 'Lincoln', numeroSerie: null, cantidad: 1, estado: 'Dada de baja' },
    { id: 4, nombre: 'Pinzas', marca: 'Truper', numeroSerie: null, cantidad: 99999, estado: 'Activa' }
];
const ART = { materiales: MATERIALES, herramientas: HERRAMIENTAS };
const enc = extra => ({ fechaRecepcion: HOY, proveedor: 'Ferretería del Centro', numeroFactura: 'A-1020', numeroOrdenCompra: '', numControl: null, observaciones: '', ...extra });
const ctxE = { hoy: HOY, ordenes: ORDENES };

test('fechaMenosDias resta días a una fecha AAAA-MM-DD', () => {
    assert.equal(fechaMenosDias(HOY, 365), '2025-12-10');
    assert.equal(fechaMenosDias('2026-03-01', 1), '2026-02-28');
});

test('validarEncabezado: fecha presente, no futura y de hace un año como máximo', () => {
    assert.deepEqual(validarEncabezado(enc({ fechaRecepcion: '' }), ctxE), { campo: 'fechaRecepcion', mensaje: 'Indica la fecha de recepción.' });
    assert.deepEqual(validarEncabezado(enc({ fechaRecepcion: '2026-12-11' }), ctxE), { campo: 'fechaRecepcion', mensaje: 'La fecha de recepción no puede ser futura.' });
    assert.equal(validarEncabezado(enc({ fechaRecepcion: '2025-12-10' }), ctxE), null);
    assert.deepEqual(validarEncabezado(enc({ fechaRecepcion: '2025-12-09' }), ctxE), { campo: 'fechaRecepcion', mensaje: 'La fecha de recepción no puede ser de hace más de un año.' });
});

test('validarEncabezado: proveedor, factura, orden de compra y observaciones (recortados) en orden', () => {
    assert.deepEqual(validarEncabezado(enc({ proveedor: '  ' }), ctxE), { campo: 'proveedor', mensaje: 'Escribe el proveedor.' });
    assert.deepEqual(validarEncabezado(enc({ proveedor: 'a'.repeat(101) }), ctxE), { campo: 'proveedor', mensaje: 'El proveedor no puede pasar de 100 caracteres.' });
    assert.deepEqual(validarEncabezado(enc({ numeroFactura: '' }), ctxE), { campo: 'numeroFactura', mensaje: 'Escribe el número de factura o remisión.' });
    assert.deepEqual(validarEncabezado(enc({ numeroFactura: 'a'.repeat(31) }), ctxE), { campo: 'numeroFactura', mensaje: 'La factura no puede pasar de 30 caracteres.' });
    assert.deepEqual(validarEncabezado(enc({ numeroOrdenCompra: 'a'.repeat(31) }), ctxE), { campo: 'numeroOrdenCompra', mensaje: 'La orden de compra no puede pasar de 30 caracteres.' });
    assert.deepEqual(validarEncabezado(enc({ observaciones: 'a'.repeat(301) }), ctxE), { campo: 'observaciones', mensaje: 'Las observaciones no pueden pasar de 300 caracteres.' });
    assert.equal(validarEncabezado(enc({ proveedor: '  ' + 'a'.repeat(100) + '  ' }), ctxE), null);
});

test('validarEncabezado: la orden de trabajo, si se indica, existe y no está cancelada', () => {
    assert.deepEqual(validarEncabezado(enc({ numControl: 99 }), ctxE), { campo: 'numControl', mensaje: 'La orden de trabajo 99 no existe.' });
    assert.deepEqual(validarEncabezado(enc({ numControl: 9 }), ctxE), { campo: 'numControl', mensaje: 'La orden de trabajo 9 está cancelada.' });
    assert.equal(validarEncabezado(enc({ numControl: 4 }), ctxE), null);
});

const pm = (materialId, cantidad, costoUnitario = null) => ({ materialId, codHerramientas: null, cantidad, costoUnitario });
const ph = (codHerramientas, cantidad, costoUnitario = null) => ({ materialId: null, codHerramientas, cantidad, costoUnitario });

test('validarPartidas: de 1 a 50, cada una de un artículo, con cantidad y costo válidos', () => {
    assert.deepEqual(validarPartidas([], ART), { indice: null, campo: null, mensaje: 'Agrega al menos una partida.' });
    assert.deepEqual(validarPartidas(Array.from({ length: 51 }, () => pm(1, 1)), ART), { indice: null, campo: null, mensaje: 'Una compra lleva como máximo 50 partidas.' });
    assert.deepEqual(validarPartidas([{ materialId: null, codHerramientas: null, cantidad: 1 }], ART), { indice: 0, campo: 'articulo', mensaje: 'Cada partida es de un material o de una herramienta.' });
    assert.deepEqual(validarPartidas([pm(1, 0)], ART), { indice: 0, campo: 'cantidad', mensaje: 'La cantidad de cada partida debe estar entre 1 y 1000000.' });
    assert.deepEqual(validarPartidas([pm(1, 2, 0)], ART), { indice: 0, campo: 'costoUnitario', mensaje: 'El costo unitario debe ser mayor a cero.' });
    assert.deepEqual(validarPartidas([pm(1, 2, 12.345)], ART), { indice: 0, campo: 'costoUnitario', mensaje: 'El costo unitario no puede tener más de dos decimales ni pasar de 9999999999.99.' });
    assert.equal(validarPartidas([pm(1, 2, 12.35), ph(1, 1)], ART), null);
});

test('validarPartidas: artículos que existan, sin repetir, y los topes del material y de la herramienta', () => {
    assert.deepEqual(validarPartidas([pm(99, 1)], ART), { indice: 0, campo: 'articulo', mensaje: 'El material 99 no existe.' });
    assert.deepEqual(validarPartidas([ph(99, 1)], ART), { indice: 0, campo: 'articulo', mensaje: 'La herramienta 99 no existe.' });
    assert.deepEqual(validarPartidas([pm(1, 1), pm(1, 2)], ART), { indice: 1, campo: 'articulo', mensaje: 'El material CAB-12 Cable 12 se repite: júntalo en una sola partida.' });
    assert.deepEqual(validarPartidas([ph(1, 1), ph(1, 2)], ART), { indice: 1, campo: 'articulo', mensaje: 'La herramienta Taladro se repite: júntala en una sola partida.' });
    assert.deepEqual(validarPartidas([pm(2, 11)], ART), { indice: 0, campo: 'cantidad', mensaje: 'El material FOC-60 Foco 60 W pasaría de 1000000 de existencia.' });
    assert.deepEqual(validarPartidas([ph(2, 1)], ART), { indice: 0, campo: 'articulo', mensaje: 'La herramienta Multímetro tiene número de serie: es una pieza única y se da de alta sola, no por compra.' });
    assert.deepEqual(validarPartidas([ph(3, 1)], ART), { indice: 0, campo: 'articulo', mensaje: 'La herramienta Soldadora está dada de baja: no recibe piezas.' });
    assert.deepEqual(validarPartidas([ph(4, 2)], ART), { indice: 0, campo: 'cantidad', mensaje: 'La herramienta Pinzas pasaría de 100000 piezas.' });
});

test('importe y total: el total es null si ninguna partida trae costo (como la API)', () => {
    assert.equal(importe(pm(1, 3, 12.5)), 37.5);
    assert.equal(importe(pm(1, 3)), null);
    assert.equal(total([pm(1, 3, 12.5), pm(2, 2, 0.1), pm(1, 1)]), 37.7);
    assert.equal(total([pm(1, 3), pm(2, 1)]), null);
});

test('articulosValidos: fuera las herramientas con serie o dadas de baja', () => {
    assert.deepEqual(articulosValidos(ART).herramientas.map(h => h.id), [1, 4]);
    assert.equal(articulosValidos(ART).materiales.length, 2);
});

const COMPRAS = [
    { id: 1, fechaRecepcion: '2026-11-03', proveedor: 'Ferretería del Centro', numeroFactura: 'A-1001', numeroOrdenCompra: 'OC-55' },
    { id: 2, fechaRecepcion: '2026-12-01', proveedor: 'Eléctrica Peninsular', numeroFactura: 'F-77', numeroOrdenCompra: null },
    { id: 3, fechaRecepcion: '2026-12-09', proveedor: 'Ferretería del Centro', numeroFactura: 'A-1020', numeroOrdenCompra: null }
];

test('facturaRepetida: mismo proveedor y factura sin distinguir mayúsculas ni espacios', () => {
    assert.equal(facturaRepetida(COMPRAS, ' ferretería del centro ', 'a-1020'), 3);
    assert.equal(facturaRepetida(COMPRAS, 'Eléctrica Peninsular', 'A-1020'), null);
});

test('filtrar por fechas (incluidas) y por texto en proveedor, factura u orden de compra', () => {
    assert.deepEqual(filtrar(COMPRAS, { desde: '2026-12-01', hasta: '2026-12-09' }).map(c => c.id), [2, 3]);
    assert.deepEqual(filtrar(COMPRAS, { texto: 'oc-55' }).map(c => c.id), [1]);
    assert.deepEqual(filtrar(COMPRAS, { texto: 'eléctrica' }).map(c => c.id), [2]);
});

test('paginar: tamaño inválido usa 10, página fuera de rango da la última', () => {
    const lista = Array.from({ length: 23 }, (_, i) => i);
    assert.deepEqual(paginar(lista, 3, 10), { datos: [20, 21, 22], pagina: 3, totalPaginas: 3, total: 23 });
    assert.deepEqual(paginar(lista, 9, 10).pagina, 3);
    assert.equal(paginar(lista, 1, 0).datos.length, 10);
    assert.equal(paginar(lista, 1, 51).datos.length, 10);
    assert.deepEqual(paginar([], 1, 10), { datos: [], pagina: 1, totalPaginas: 1, total: 0 });
});

test('existenciaQueQuedara: lo que habrá del artículo tras la compra', () => {
    assert.deepEqual(existenciaQueQuedara(pm(1, 10), ART), { cantidad: 250, unidad: 'metro' });
    assert.deepEqual(existenciaQueQuedara(ph(1, 2), ART), { cantidad: 8, unidad: 'pieza(s)' });
    assert.equal(existenciaQueQuedara(pm(99, 1), ART), null);
});

test('dinero, primeroVisible y esClicSimple', () => {
    assert.equal(dinero(1234.5), '$1,234.50');
    const nodo = (visible) => ({ isConnected: true, checkVisibility: () => visible });
    const bueno = nodo(true);
    assert.equal(primeroVisible(nodo(false), bueno), bueno);
    assert.equal(esClicSimple({ detail: 2 }), false);
});

test('costo con dos decimales: sin falsos rechazos en montos grandes ni falsos aciertos', () => {
    assert.equal(validarPartidas([pm(1, 1, 10000000.03)], ART), null);
    assert.equal(validarPartidas([pm(1, 1, 9999999999.99)], ART), null);
    assert.equal(validarPartidas([pm(1, 1, 0.1)], ART), null);
    assert.equal(validarPartidas([pm(1, 1, 12.340000000001)], ART).campo, 'costoUnitario');
});

test('un costo que el navegador no pudo leer (NaN) se rechaza, no pasa como "sin costo"', () => {
    assert.deepEqual(validarPartidas([pm(1, 1, NaN)], ART), { indice: 0, campo: 'costoUnitario', mensaje: 'El costo unitario debe ser mayor a cero.' });
});
