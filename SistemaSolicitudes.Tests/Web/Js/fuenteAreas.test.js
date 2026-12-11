// Pruebas de la fuente de ejemplo de "Áreas y jefes": memoria con la forma del cliente de api/Areas.
// Se corren con: node --test SistemaSolicitudes.Tests/Web/Js
const test = require('node:test');
const assert = require('node:assert/strict');
const { crear, EJEMPLO } = require('../../../SistemaSolicitudesWeb/wwwroot/js/Areas/fuenteAreas.js');

test('los datos de ejemplo cubren lo que la pantalla necesita', () => {
    assert.equal(EJEMPLO.areas.length, 10);
    // Al menos un área sin quien apruebe (ni ella ni un área superior tienen jefe): para que el atajo del administrador muestre algo
    assert.ok(EJEMPLO.areas.some(a => a.areaPadreId == null && a.jefeId == null));
    assert.equal(EJEMPLO.edificios.length, 4);
    assert.equal(EJEMPLO.usuarios.length, 14);
    assert.ok(EJEMPLO.areas.some(a => a.jefeId == null));
    assert.ok(EJEMPLO.areas.some(a => a.edificioId == null));
    assert.ok(EJEMPLO.usuarios.some(u => !u.activo));
    // Tres niveles
    const padre = id => EJEMPLO.areas.find(a => a.id === id)?.areaPadreId ?? null;
    assert.ok(EJEMPLO.areas.some(a => a.areaPadreId != null && padre(a.areaPadreId) != null));
    // Cada jefe pertenece a su área o a una subárea
    for (const a of EJEMPLO.areas.filter(x => x.jefeId != null)) {
        let area = EJEMPLO.usuarios.find(u => u.id === a.jefeId).areaId;
        while (area != null && area !== a.id) area = padre(area);
        assert.equal(area, a.id, a.nombre);
    }
});

test('dos fuentes no comparten datos y no cambian los de ejemplo', async () => {
    const a = crear(), b = crear();
    const antes = structuredClone(EJEMPLO);
    await a.crear({ nombre: 'Biblioteca' });
    assert.equal((await a.listar()).length, 11);
    assert.equal((await b.listar()).length, 10);
    assert.deepEqual(EJEMPLO, antes);
});

test('listar devuelve copias ordenadas por nombre, con jefe en texto y personas activas', async () => {
    const f = crear();
    const lista = await f.listar();
    assert.deepEqual(lista.map(a => a.nombre), [...lista].map(a => a.nombre).sort((x, y) => x.localeCompare(y, 'es')));
    const conJefe = lista.find(a => a.jefeId != null);
    const jefe = EJEMPLO.usuarios.find(u => u.id === conJefe.jefeId);
    assert.equal(conJefe.jefe, jefe.nombre + ' ' + jefe.apellido);
    for (const a of lista)
        assert.equal(a.personas, EJEMPLO.usuarios.filter(u => u.activo && u.areaId === a.id).length, a.nombre);
    lista[0].nombre = 'Cambiado';
    assert.notEqual((await f.listar())[0].nombre, 'Cambiado');
});

test('crear recorta el nombre y nace sin jefe ni personas', async () => {
    const f = crear();
    const edificio = (await f.edificios())[0];
    const creada = await f.crear({ nombre: '  Biblioteca  ', edificioId: edificio.id, areaPadreId: null });
    assert.equal(creada.nombre, 'Biblioteca');
    assert.equal(creada.edificio, edificio.nombre);
    assert.equal(creada.jefe, null);
    assert.equal(creada.personas, 0);
    await assert.rejects(f.crear({ nombre: '' }), { status: 400, campo: 'nombre', message: 'Escribe el nombre del área.' });
});

test('actualizar responde 404 antes de validar, y no deja meter un área en su propio subárbol', async () => {
    const f = crear();
    await assert.rejects(f.actualizar(999, { nombre: '' }), { status: 404, message: 'No existe el área 999.' });
    const lista = await f.listar();
    const hija = lista.find(a => a.areaPadreId != null);
    await assert.rejects(f.actualizar(hija.areaPadreId, { nombre: 'X', areaPadreId: hija.id }), { status: 409, campo: 'areaPadreId' });
});

test('mover un área que deja fuera a un jefe responde 409 y no cambia nada', async () => {
    const f = crear();
    // Departamento de Sistemas (jefe Ricardo, de su propia área) dentro de Dirección General (jefa Mariana, de Dirección General):
    // el caso que sí afecta es mover un área donde trabaja el jefe de un área superior
    const areas = await f.listar();
    const usuarios = await f.usuarios();
    const caso = areas.find(sup => sup.jefeId != null && areas.some(sub => {
        const jefe = usuarios.find(u => u.id === sup.jefeId);
        return sub.id === jefe.areaId && sub.id !== sup.id;
    }));
    assert.ok(caso, 'el ejemplo debe tener un jefe que trabaja en una subárea');
    const subarea = areas.find(a => a.id === usuarios.find(u => u.id === caso.jefeId).areaId);
    await assert.rejects(f.actualizar(subarea.id, { nombre: subarea.nombre, areaPadreId: null }), { status: 409 });
    assert.equal((await f.listar()).find(a => a.id === subarea.id).areaPadreId, subarea.areaPadreId);
});

test('asignarJefe: asigna, quita con null y rechaza a quien no pertenece o está inactivo', async () => {
    const f = crear();
    const areas = await f.listar();
    const usuarios = await f.usuarios();
    const sinJefe = areas.find(a => a.jefeId == null && usuarios.some(u => u.activo && u.areaId === a.id));
    const persona = usuarios.find(u => u.activo && u.areaId === sinJefe.id);
    const asignada = await f.asignarJefe(sinJefe.id, persona.id);
    assert.equal(asignada.jefeId, persona.id);
    assert.equal((await f.asignarJefe(sinJefe.id, null)).jefe, null);
    const deOtra = usuarios.find(u => u.activo && u.areaId !== sinJefe.id && !areas.some(a => a.areaPadreId === sinJefe.id));
    await assert.rejects(f.asignarJefe(sinJefe.id, deOtra.id), { status: 409, message: 'El jefe debe pertenecer al área o a una de sus subáreas.' });
    const inactivo = usuarios.find(u => !u.activo);
    await assert.rejects(f.asignarJefe(sinJefe.id, inactivo.id), { status: 400, message: 'El usuario elegido está inactivo.' });
    await assert.rejects(f.asignarJefe(999, null), { status: 404, message: 'No existe el área 999.' });
});
