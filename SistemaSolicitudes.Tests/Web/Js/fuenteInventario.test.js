// Pruebas de la fuente de ejemplo de "Inventario": memoria con la forma de api/Herramientas y api/Materiales.
// Se corren con: node --test SistemaSolicitudes.Tests/Web/Js
const test = require('node:test');
const assert = require('node:assert/strict');
const { crear, EJEMPLO } = require('../../../SistemaSolicitudesWeb/wwwroot/js/Inventario/fuenteInventario.js');

// Una fecha pasada fija: la de hoy en UTC ya es "mañana" de noche en Campeche y daría fecha futura
const HOY = '2026-01-15';

test('los datos de ejemplo cubren lo que la pantalla necesita', () => {
    assert.equal(EJEMPLO.herramientas.length, 10);
    assert.equal(EJEMPLO.materiales.length, 12);
    assert.ok(EJEMPLO.herramientas.some(h => h.numeroSerie));
    assert.ok(EJEMPLO.herramientas.some(h => h.prestadas > 0));
    assert.ok(EJEMPLO.herramientas.some(h => h.pedidas > 0));
    assert.ok(EJEMPLO.herramientas.some(h => h.cantidad === 0));
    assert.ok(EJEMPLO.herramientas.some(h => h.areaId == null) && EJEMPLO.herramientas.some(h => h.areaId != null));
});

test('dos fuentes no comparten datos y no cambian los de ejemplo', async () => {
    const a = crear(), b = crear();
    const antes = structuredClone(EJEMPLO);
    const primero = (await a.materiales())[0];
    await a.registrarEntrada(primero.id, { cantidad: 5 });
    assert.notEqual((await a.materiales())[0].cantidadDisponible, (await b.materiales())[0].cantidadDisponible);
    assert.deepEqual(EJEMPLO, antes);
});

test('herramientas: disponibles = piezas - prestadas, con los nombres de sus catálogos; almacén general = área null', async () => {
    const f = crear();
    for (const h of await f.herramientas()) {
        assert.equal(h.disponibles, h.cantidad - h.prestadas, h.nombre);
        assert.ok(Number.isInteger(h.pedidas) && h.pedidas >= 0, h.nombre); // como la API: 0 si no hay peticiones
        assert.ok(h.condicion && h.estado, h.nombre);
        if (h.areaId == null) assert.equal(h.area, null);
    }
});

test('materiales: el estado sale de la existencia y la mínima; hay por agotarse y agotados', async () => {
    const lista = await crear().materiales();
    assert.ok(lista.filter(m => m.estado === 'PorAgotarse').length >= 2);
    assert.ok(lista.some(m => m.estado === 'Agotado'));
});

test('crearHerramienta: con serie y 2 piezas responde 400; válida aparece con su área y sus catálogos', async () => {
    const f = crear();
    const { condiciones, estados } = await f.catalogos();
    const base = { nombre: 'Escalera', marca: 'Cuprum', numeroSerie: '', cantidad: 2, valorReposicion: 2500, condicionId: condiciones[0].id, estadoId: estados[0].id, areaId: null, categoriaId: null, fechaAdquisicion: HOY };
    await assert.rejects(f.crearHerramienta({ ...base, numeroSerie: 'X1' }), { status: 400, campo: 'numeroSerie' });
    const creada = await f.crearHerramienta(base);
    assert.equal(creada.disponibles, 2);
    assert.equal(creada.area, null);
    assert.equal(creada.condicion, condiciones[0].nombre);
});

test('actualizarHerramienta: [Required] vacío da 400 antes de buscar; si no, 404 antes de validar', async () => {
    await assert.rejects(crear().actualizarHerramienta(999, { nombre: '' }), { status: 400, message: 'Escribe el nombre de la herramienta.' });
    await assert.rejects(crear().actualizarHerramienta(999, { nombre: 'x'.repeat(21) }), { status: 404, message: 'No existe la herramienta 999.' });
});

test('ajustarPiezas: alta suma, baja no toca las prestadas (409) y con serie no hay altas', async () => {
    const f = crear();
    const lista = await f.herramientas();
    const prestada = lista.find(h => h.prestadas > 0 && !h.numeroSerie);
    const conAlta = await f.ajustarPiezas(prestada.id, { tipo: 'Entrada', cantidad: 2, motivo: 'Compra' });
    assert.equal(conAlta.cantidad, prestada.cantidad + 2);
    await assert.rejects(f.ajustarPiezas(prestada.id, { tipo: 'Salida', cantidad: conAlta.disponibles + 1, motivo: 'Rotas' }), { status: 409 });
    const baja = await f.ajustarPiezas(prestada.id, { tipo: 'Salida', cantidad: 1, motivo: 'Rota' });
    assert.equal(baja.disponibles, conAlta.disponibles - 1);
    const conSerie = lista.find(h => h.numeroSerie);
    await assert.rejects(f.ajustarPiezas(conSerie.id, { tipo: 'Entrada', cantidad: 1, motivo: 'x' }), { status: 409 });
    await assert.rejects(f.ajustarPiezas(999, { tipo: 'Entrada', cantidad: 1, motivo: 'x' }), { status: 404 });
});

test('crearMaterial: código repetido 409; válido nace con su existencia inicial y su estado', async () => {
    const f = crear();
    const existente = (await f.materiales())[0].codigo.toLowerCase();
    const base = { codigo: 'NUEVO-1', nombre: 'Lija 100', unidadMedida: 'hoja', cantidadMinima: 10, categoriaId: null, cantidadInicial: 4 };
    await assert.rejects(f.crearMaterial({ ...base, codigo: existente }), { status: 409, message: 'Ya existe un material con ese código.' });
    const creado = await f.crearMaterial({ ...base, codigo: '  NUEVO-1 ' });
    assert.equal(creado.codigo, 'NUEVO-1');
    assert.equal(creado.cantidadDisponible, 4);
    assert.equal(creado.estado, 'PorAgotarse');
});

test('actualizarMaterial: 404 antes de validar; cambia la mínima y con ella el estado', async () => {
    const f = crear();
    await assert.rejects(f.actualizarMaterial(999, { nombre: '', unidadMedida: 'pieza' }), { status: 400, message: 'Escribe el nombre del material.' });
    await assert.rejects(f.actualizarMaterial(999, { nombre: 'x'.repeat(51), unidadMedida: 'pieza' }), { status: 404, message: 'No existe el material 999.' });
    const disponible = (await f.materiales()).find(m => m.estado === 'Disponible');
    const cambiado = await f.actualizarMaterial(disponible.id, { ...disponible, cantidadMinima: disponible.cantidadDisponible });
    assert.equal(cambiado.estado, 'PorAgotarse');
});

test('registrarEntrada suma la existencia y cambia el estado de agotado a disponible', async () => {
    const f = crear();
    const agotado = (await f.materiales()).find(m => m.estado === 'Agotado');
    const conEntrada = await f.registrarEntrada(agotado.id, { cantidad: agotado.cantidadMinima + 1, observaciones: 'Compra de prueba' });
    assert.equal(conEntrada.cantidadDisponible, agotado.cantidadMinima + 1);
    assert.equal(conEntrada.estado, 'Disponible');
    await assert.rejects(f.registrarEntrada(999, { cantidad: 1 }), { status: 404, message: 'No existe el material 999.' });
});
