// Pruebas de la fuente de ejemplo de "Usuarios": datos en memoria con la misma forma que tendrá el cliente de api/Usuarios.
// Se corren con: node --test SistemaSolicitudes.Tests/Web/Js
const test = require('node:test');
const assert = require('node:assert/strict');
const { crear, EJEMPLO } = require('../../../SistemaSolicitudesWeb/wwwroot/js/Usuarios/fuenteEjemplo.js');

const nuevo = { nombre: 'Rosa', apellido: 'Uc', correo: 'rosa.uc@itcampeche.edu.mx', rolId: 2, areaId: null, contrasena: 'segura123' };
const ULTIMO = 'Es el único administrador activo. Crea otro antes de quitarle el acceso.';

test('el rol de cada usuario es la clave de la API (RolNombre), no el texto para la persona', () => {
    assert.ok(EJEMPLO.usuarios.every(u => /^[A-Z_]+$/.test(u.rol)), 'rol en texto legible');
    assert.equal(EJEMPLO.usuarios.find(u => u.rolId === 5).rol, 'JEFE_AREA_SOLICITANTE');
});

test('los datos de ejemplo cubren lo que la pantalla necesita mostrar', () => {
    assert.equal(EJEMPLO.usuarios.length, 12);
    assert.equal(EJEMPLO.areas.length, 6);
    for (let rolId = 1; rolId <= 8; rolId++) assert.ok(EJEMPLO.usuarios.some(u => u.rolId === rolId), 'falta el rol ' + rolId);
    assert.ok(EJEMPLO.usuarios.filter(u => u.rolId === 2).length >= 4);
    assert.ok(EJEMPLO.usuarios.some(u => !u.activo));
    assert.equal(EJEMPLO.usuarios.filter(u => u.rolId === 1 && u.activo).length, 2);
    assert.ok(EJEMPLO.usuarios.some(u => u.id === EJEMPLO.miId && u.rolId === 1));
});

test('dos fuentes no comparten datos y no cambian los de ejemplo', async () => {
    const a = crear(), b = crear();
    const antes = structuredClone(EJEMPLO);
    await a.crear(nuevo);
    assert.equal((await a.listar()).length, 13);
    assert.equal((await b.listar()).length, 12);
    assert.deepEqual(EJEMPLO, antes);
});

test('listar devuelve copias: cambiar lo recibido no cambia la fuente', async () => {
    const f = crear();
    (await f.listar())[0].nombre = 'Cambiado';
    assert.notEqual((await f.listar())[0].nombre, 'Cambiado');
});

test('crear agrega un usuario activo con rol (clave, como la API) y área en texto, y nunca devuelve la contraseña', async () => {
    const f = crear();
    const area = (await f.areas())[0];
    const creado = await f.crear({ ...nuevo, areaId: area.id });
    assert.equal(creado.activo, true);
    assert.equal(creado.rol, 'TECNICO');
    assert.equal(creado.area, area.nombre);
    assert.equal('contrasena' in creado, false);
    assert.ok(!Number.isNaN(Date.parse(creado.fechaCreacion)));
    assert.ok((await f.listar()).some(u => u.id === creado.id));
});

test('crear guarda los textos sin espacios de los lados', async () => {
    const creado = await crear().crear({ ...nuevo, nombre: '  Rosa  ', correo: ' rosa.uc@itcampeche.edu.mx ' });
    assert.equal(creado.nombre, 'Rosa');
    assert.equal(creado.correo, 'rosa.uc@itcampeche.edu.mx');
});

test('crear con un correo repetido responde 409 y con un campo vacío responde 400 con el campo', async () => {
    const f = crear();
    const existente = (await f.listar())[0].correo.toUpperCase();
    await assert.rejects(f.crear({ ...nuevo, correo: existente }), { status: 409, message: 'Ya existe un usuario con ese correo.' });
    await assert.rejects(f.crear({ ...nuevo, nombre: '' }), { status: 400, campo: 'nombre', message: 'Escribe el nombre.' });
});

test('un área que no existe se rechaza antes que el correo repetido, como en la API', async () => {
    const f = crear();
    const existente = (await f.listar())[0].correo;
    await assert.rejects(f.crear({ ...nuevo, correo: existente, areaId: 99 }), { status: 400, campo: 'areaId', message: 'El área elegida no existe.' });
});

test('actualizar cambia rol y área', async () => {
    const f = crear();
    const tecnico = (await f.listar()).find(u => u.rolId === 2 && u.activo);
    const area = (await f.areas())[1];
    const cambiado = await f.actualizar(tecnico.id, { ...tecnico, rolId: 4, areaId: area.id });
    assert.equal(cambiado.rol, 'SOLICITANTE');
    assert.equal(cambiado.area, area.nombre);
});

test('actualizar no le quita el rol al único administrador activo', async () => {
    const f = crear();
    const admins = (await f.listar()).filter(u => u.rolId === 1 && u.activo);
    const otro = admins.find(u => u.id !== f.miId);
    await f.desactivar(otro.id, 'Ya no trabaja aquí');
    const yo = (await f.listar()).find(u => u.id === f.miId);
    await assert.rejects(f.actualizar(yo.id, { ...yo, rolId: 2 }), { status: 409, message: ULTIMO });
});

test('desactivar: motivo obligatorio, nunca la propia cuenta, y deja al usuario inactivo', async () => {
    const f = crear();
    const tecnico = (await f.listar()).find(u => u.rolId === 2 && u.activo);
    await assert.rejects(f.desactivar(tecnico.id, '  '), { status: 400, campo: 'motivo', message: 'Escribe el motivo de la baja.' });
    await assert.rejects(f.desactivar(f.miId, 'Prueba'), { status: 409, message: 'No puedes desactivar tu propia cuenta.' });
    assert.equal((await f.desactivar(tecnico.id, 'Terminó su contrato')).activo, false);
});

test('reactivar a alguien activo responde 409; a alguien inactivo lo deja activo', async () => {
    const f = crear();
    const lista = await f.listar();
    await assert.rejects(f.reactivar(lista.find(u => u.activo).id), { status: 409, message: 'El usuario ya está activo.' });
    assert.equal((await f.reactivar(lista.find(u => !u.activo).id)).activo, true);
});

test('restablecer devuelve una contraseña temporal de 12 caracteres', async () => {
    const f = crear();
    const { contrasenaTemporal } = await f.restablecer((await f.listar())[0].id);
    assert.equal(contrasenaTemporal.length, 12);
});

test('un id que no existe responde 404 con el texto de la API', async () => {
    const f = crear();
    await assert.rejects(f.actualizar(999, nuevo), { status: 404, message: 'No existe el usuario 999.' });
    await assert.rejects(f.desactivar(999, 'x'), { status: 404, message: 'No existe el usuario 999.' });
    await assert.rejects(f.reactivar(999), { status: 404, message: 'No existe el usuario 999.' });
    await assert.rejects(f.restablecer(999), { status: 404, message: 'No existe el usuario 999.' });
});
