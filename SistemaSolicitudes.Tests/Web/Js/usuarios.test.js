// Pruebas de la lógica pura de "Usuarios" (SUPER_ADMIN). Se corren con: node --test SistemaSolicitudes.Tests/Web/Js
const test = require('node:test');
const assert = require('node:assert/strict');
const {
    ROLES, textoRol, nombreCompleto, filtrar, validarUsuario, validarMotivo,
    motivoParaNoDarDeBaja, motivoParaNoCambiarRol, generarContrasena, primeroVisible, esClicSimple
} = require('../../../SistemaSolicitudesWeb/wwwroot/js/Usuarios/usuarios.js');

const ALFABETO = 'abcdefghijkmnpqrstuvwxyzABCDEFGHJKLMNPQRSTUVWXYZ23456789';
const ULTIMO = 'Es el único administrador activo. Crea otro antes de quitarle el acceso.';

const u = (id, nombre, apellido, rolId, activo = true, correo = null) =>
    ({ id, nombre, apellido, correo: correo ?? nombre.toLowerCase() + '@itc.mx', rolId, activo });

const LISTA = [
    u(1, 'Carlos', 'Vega', 2, true, 'carlos.vega@itc.mx'),
    u(2, 'Laura', 'Méndez', 4),
    u(3, 'Ana', 'Álvarez', 2),
    u(4, 'Jesús', 'Pineda', 2, false)
];

test('los 8 roles con su texto para la persona; uno desconocido no muestra su número', () => {
    assert.equal(ROLES.length, 8);
    assert.equal(textoRol(2), 'Técnico');
    assert.equal(textoRol(5), 'Jefe de área');
    assert.equal(textoRol(99), 'Sin rol');
});

test('el nombre completo junta nombre y apellido', () => {
    assert.equal(nombreCompleto({ nombre: 'Carlos', apellido: 'Vega' }), 'Carlos Vega');
});

test('filtrar por estado: activos por defecto, inactivos o todos', () => {
    assert.deepEqual(filtrar(LISTA, {}).map(x => x.id), [3, 2, 1]);
    assert.deepEqual(filtrar(LISTA, { estado: 'inactivos' }).map(x => x.id), [4]);
    assert.equal(filtrar(LISTA, { estado: 'todos' }).length, 4);
});

test('el catálogo de técnicos es el filtro de rol 2', () => {
    assert.deepEqual(filtrar(LISTA, { rolId: 2, estado: 'todos' }).map(x => x.id), [3, 4, 1]);
});

test('el buscador recorta, no distingue mayúsculas y busca en nombre, apellido, nombre completo y correo', () => {
    assert.deepEqual(filtrar(LISTA, { texto: '  VEGA ' }).map(x => x.id), [1]);
    assert.deepEqual(filtrar(LISTA, { texto: 'carlos.vega@' }).map(x => x.id), [1]);
    assert.deepEqual(filtrar(LISTA, { texto: 'laura méndez' }).map(x => x.id), [2]);
});

test('ordena por apellido y no modifica la lista original', () => {
    const copia = structuredClone(LISTA);
    assert.deepEqual(filtrar(LISTA, {}).map(x => x.apellido), ['Álvarez', 'Méndez', 'Vega']);
    assert.deepEqual(LISTA, copia);
});

const valido = { nombre: 'Ana', apellido: 'Ruiz', correo: 'ana.ruiz@itc.mx', rolId: 2, contrasena: 'segura123' };

test('validarUsuario: nombre obligatorio y de 25 caracteres como máximo (medido sin espacios de los lados)', () => {
    assert.deepEqual(validarUsuario({ ...valido, nombre: '   ' }, { lista: [], conContrasena: false }),
        { campo: 'nombre', mensaje: 'Escribe el nombre.' });
    assert.deepEqual(validarUsuario({ ...valido, nombre: 'a'.repeat(26) }, { lista: [], conContrasena: false }),
        { campo: 'nombre', mensaje: 'El nombre no puede pasar de 25 caracteres.' });
    assert.equal(validarUsuario({ ...valido, nombre: '  ' + 'a'.repeat(25) + '  ' }, { lista: [], conContrasena: false }), null);
});

test('validarUsuario: apellido obligatorio y de 50 como máximo', () => {
    assert.deepEqual(validarUsuario({ ...valido, apellido: '' }, { lista: [], conContrasena: false }),
        { campo: 'apellido', mensaje: 'Escribe el apellido.' });
    assert.deepEqual(validarUsuario({ ...valido, apellido: 'a'.repeat(51) }, { lista: [], conContrasena: false }),
        { campo: 'apellido', mensaje: 'El apellido no puede pasar de 50 caracteres.' });
});

test('validarUsuario: correo obligatorio, de 50 como máximo y con formato válido', () => {
    assert.deepEqual(validarUsuario({ ...valido, correo: '' }, { lista: [], conContrasena: false }),
        { campo: 'correo', mensaje: 'Escribe el correo.' });
    assert.deepEqual(validarUsuario({ ...valido, correo: 'a'.repeat(45) + '@itc.mx' }, { lista: [], conContrasena: false }),
        { campo: 'correo', mensaje: 'El correo no puede pasar de 50 caracteres.' });
    for (const malo of ['ana@', 'ana', 'ana @itc.mx', '@itc.mx', 'ana@b@itc.mx'])
        assert.deepEqual(validarUsuario({ ...valido, correo: malo }, { lista: [], conContrasena: false }),
            { campo: 'correo', mensaje: 'El correo no tiene un formato válido.' }, malo);
});

// Casos comprobados contra MailAddress de .NET con la regla de la API (Address == correo), 2026-12-10
test('validarUsuario: el formato del correo acepta y rechaza lo mismo que la API', () => {
    const opciones = { lista: [], conContrasena: false };
    for (const bueno of ['ana@itc', '"ab"@itc.mx', 'a@[10.0.0.1]', 'a!b@itc.mx', 'ñandu@itc.mx', 'ana@itc.mx.'])
        assert.equal(validarUsuario({ ...valido, correo: bueno }, opciones), null, bueno);
    for (const malo of ['<ana@itc.mx>', 'a(b)@itc.mx', 'a,b@itc.mx', 'a;b@itc.mx', 'a:b@itc.mx', 'a\\b@itc.mx', 'a[b]@itc.mx', 'a..b@itc.mx'])
        assert.deepEqual(validarUsuario({ ...valido, correo: malo }, opciones),
            { campo: 'correo', mensaje: 'El correo no tiene un formato válido.' }, malo);
});

test('validarUsuario: el área, si se elige, debe existir y se revisa antes del correo repetido (orden de la API)', () => {
    const areas = [{ id: 1, nombre: 'Mantenimiento' }];
    const lista = [u(7, 'Ana', 'Ruiz', 2, true, 'ana.ruiz@itc.mx')];
    assert.deepEqual(validarUsuario({ ...valido, areaId: 9 }, { lista, areas, conContrasena: false }),
        { campo: 'areaId', mensaje: 'El área elegida no existe.' });
    assert.equal(validarUsuario({ ...valido, correo: 'otra@itc.mx', areaId: 1 }, { lista, areas, conContrasena: false }), null);
    assert.equal(validarUsuario({ ...valido, correo: 'otra@itc.mx', areaId: null }, { lista, areas, conContrasena: false }), null);
});

test('esClicSimple: el segundo clic de un doble clic no cuenta; el teclado (detail 0) sí', () => {
    assert.equal(esClicSimple({ detail: 1 }), true);
    assert.equal(esClicSimple({ detail: 0 }), true);
    assert.equal(esClicSimple({ detail: 2 }), false);
});

test('validarUsuario: un correo repetido no distingue mayúsculas, salvo que sea el del propio usuario', () => {
    const lista = [u(7, 'Ana', 'Ruiz', 2, true, 'ana@itc.mx')];
    assert.deepEqual(validarUsuario({ ...valido, correo: 'ANA@ITC.MX' }, { lista, conContrasena: false }),
        { campo: 'correo', mensaje: 'Ya existe un usuario con ese correo.' });
    assert.equal(validarUsuario({ ...valido, correo: 'ANA@ITC.MX' }, { lista, idActual: 7, conContrasena: false }), null);
});

test('validarUsuario: el rol debe existir', () => {
    assert.deepEqual(validarUsuario({ ...valido, rolId: 9 }, { lista: [], conContrasena: false }),
        { campo: 'rolId', mensaje: 'El rol elegido no existe.' });
});

test('validarUsuario: en el alta la contraseña va de 8 a 256 caracteres; en la edición no se pide', () => {
    assert.deepEqual(validarUsuario({ ...valido, contrasena: '1234567' }, { lista: [], conContrasena: true }),
        { campo: 'contrasena', mensaje: 'La contraseña debe tener al menos 8 caracteres.' });
    assert.deepEqual(validarUsuario({ ...valido, contrasena: 'a'.repeat(257) }, { lista: [], conContrasena: true }),
        { campo: 'contrasena', mensaje: 'La contraseña no puede pasar de 256 caracteres.' });
    assert.equal(validarUsuario({ ...valido, contrasena: '' }, { lista: [], conContrasena: false }), null);
    assert.equal(validarUsuario(valido, { lista: [], conContrasena: true }), null);
});

test('validarUsuario: la contraseña del alta copia a la API (vacía y solo espacios)', () => {
    assert.deepEqual(validarUsuario({ ...valido, contrasena: '' }, { lista: [], conContrasena: true }),
        { campo: 'contrasena', mensaje: 'Escribe la contraseña inicial.' });
    assert.deepEqual(validarUsuario({ ...valido, contrasena: '        ' }, { lista: [], conContrasena: true }),
        { campo: 'contrasena', mensaje: 'La contraseña no puede ser solo espacios.' });
});

// Al volver de una acción, el foco va al primer destino que la persona puede ver (en angosto la lista está oculta)
const nodo = (visible, conectado = true) => ({ isConnected: conectado, checkVisibility: () => visible });

test('primeroVisible: salta los nulos, los desconectados y los ocultos', () => {
    const titulo = nodo(true);
    assert.equal(primeroVisible(null, nodo(true, false), nodo(false), titulo), titulo);
    assert.equal(primeroVisible(null, undefined), null);
});

test('validarMotivo: obligatorio y de 300 como máximo', () => {
    assert.equal(validarMotivo('  '), 'Escribe el motivo de la baja.');
    assert.equal(validarMotivo(null), 'Escribe el motivo de la baja.');
    assert.equal(validarMotivo('a'.repeat(301)), 'El motivo no puede pasar de 300 caracteres.');
    assert.equal(validarMotivo('a'.repeat(300)), null);
});

test('motivoParaNoDarDeBaja sigue el orden de la API: ya inactivo, propia cuenta, último administrador', () => {
    const yo = u(1, 'Yo', 'Admin', 1);
    const otroInactivo = u(2, 'Otro', 'Admin', 1, false);
    assert.equal(motivoParaNoDarDeBaja(u(1, 'Yo', 'Admin', 1, false), { lista: [], miId: 1 }), 'El usuario ya está desactivado.');
    assert.equal(motivoParaNoDarDeBaja(yo, { lista: [yo], miId: 1 }), 'No puedes desactivar tu propia cuenta.');
    assert.equal(motivoParaNoDarDeBaja(yo, { lista: [yo, otroInactivo], miId: 3 }), ULTIMO);
    assert.equal(motivoParaNoDarDeBaja(LISTA[0], { lista: LISTA, miId: 9 }), null);
});

test('motivoParaNoCambiarRol: no se quita el rol al único administrador activo; con otro activo sí se puede', () => {
    const admin = u(1, 'Yo', 'Admin', 1);
    assert.equal(motivoParaNoCambiarRol(admin, 2, { lista: [admin, u(2, 'Otro', 'Admin', 1, false)] }), ULTIMO);
    assert.equal(motivoParaNoCambiarRol(admin, 2, { lista: [admin, u(2, 'Otro', 'Admin', 1)] }), null);
    assert.equal(motivoParaNoCambiarRol(admin, 1, { lista: [admin] }), null);
    assert.equal(motivoParaNoCambiarRol(LISTA[0], 4, { lista: LISTA }), null);
});

test('generarContrasena: 12 caracteres del alfabeto de la API', () => {
    const c = generarContrasena();
    assert.equal(c.length, 12);
    assert.ok([...c].every(ch => ALFABETO.includes(ch)), c);
});

test('generarContrasena descarta los bytes que darían sesgo (224 a 255: el alfabeto tiene 56) y usa los siguientes', () => {
    assert.equal(ALFABETO.length, 56);
    let llamada = 0;
    const llenar = b => {
        llamada++;
        for (let i = 0; i < b.length; i++) b[i] = llamada === 1 ? 224 + (i % 32) : i;
        return b;
    };
    assert.equal(generarContrasena(llenar), 'abcdefghijkm');
});

test('generarContrasena no se repite en 200 llamadas', () => {
    assert.equal(new Set(Array.from({ length: 200 }, () => generarContrasena())).size, 200);
});
