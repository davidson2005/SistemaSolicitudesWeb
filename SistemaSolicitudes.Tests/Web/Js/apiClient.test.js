// El mensaje de error que ve la persona sale de la API en alguno de sus formatos, y pedir() resuelve lo común de cada petición
// (sesión vencida, contraseña temporal, red caída). Se corre con: node --test SistemaSolicitudes.Tests/Web/Js
const test = require('node:test');
const assert = require('node:assert/strict');
const { mensajeDeError, pedir } = require('../../../SistemaSolicitudesWeb/wwwroot/js/apiClient.js');

test('usa el mensaje que explica la API', () => {
    assert.equal(mensajeDeError({ mensaje: 'Ya tienes 5 solicitudes abiertas.' }, 409), 'Ya tienes 5 solicitudes abiertas.');
});

test('con un ProblemDetails de validación usa el primer error de campo', () => {
    const datos = { title: 'One or more validation errors occurred.', errors: { Descripcion: ['La descripción no puede pasar de 500 caracteres.', 'otro'] } };
    assert.equal(mensajeDeError(datos, 400), 'La descripción no puede pasar de 500 caracteres.');
});

test('con un ProblemDetails sin errores usa el título', () => {
    assert.equal(mensajeDeError({ title: 'Solicitud no válida.' }, 400), 'Solicitud no válida.');
});

test('sin cuerpo o con un cuerpo desconocido cae al código', () => {
    for (const datos of [null, undefined, {}, { x: 1 }, { errors: {} }, { errors: { A: [] } }])
        assert.equal(mensajeDeError(datos, 502), 'Error 502');
});

// ---- pedir(): el navegador se simula con un document, un window y un fetch falsos ----
const fetchReal = globalThis.fetch;

// `respuesta` es lo que devuelve fetch y `error` lo que lanza; devuelve lo que la prueba necesita mirar
function entorno({ respuesta, error, token } = {}) {
    const llamadas = [];
    globalThis.document = {
        body: { dataset: { urlLogin: '/login', urlCambiarContrasena: '/cambiar' } },
        querySelector: () => (token ? { value: token } : null)
    };
    globalThis.window = { location: { href: '' } };
    globalThis.fetch = async (url, opciones) => {
        llamadas.push({ url, opciones });
        if (error) throw error;
        return respuesta;
    };
    return { llamadas, window: globalThis.window };
}

function limpiar() {
    delete globalThis.document;
    delete globalThis.window;
    globalThis.fetch = fetchReal;
}

// Response.redirected no se puede fijar al crearla
function conRedireccion(respuesta) {
    Object.defineProperty(respuesta, 'redirected', { value: true });
    return respuesta;
}

test('pedir: un 401 manda al login y lanza', async t => {
    t.after(limpiar);
    const { window } = entorno({ respuesta: new Response('', { status: 401 }) });

    await assert.rejects(pedir('GET', '/x'), { message: 'Sesión expirada' });
    assert.equal(window.location.href, '/login');
});

test('pedir: una redirección (la cookie venció) manda al login y lanza', async t => {
    t.after(limpiar);
    const { window } = entorno({ respuesta: conRedireccion(new Response('<html>', { status: 200 })) });

    await assert.rejects(pedir('GET', '/x'), { message: 'Sesión expirada' });
    assert.equal(window.location.href, '/login');
});

test('pedir: un 403 con cambiarContrasena manda a cambiar la contraseña con el mensaje de la API', async t => {
    t.after(limpiar);
    const cuerpo = JSON.stringify({ cambiarContrasena: true, mensaje: 'Cambia tu contraseña temporal.' });
    const { window } = entorno({ respuesta: new Response(cuerpo, { status: 403 }) });

    await assert.rejects(pedir('GET', '/x'), { message: 'Cambia tu contraseña temporal.' });
    assert.equal(window.location.href, '/cambiar');
});

test('pedir: un 403 sin cambiarContrasena se devuelve para que lo explique quien llamó, sin redirigir', async t => {
    t.after(limpiar);
    const { window } = entorno({ respuesta: new Response(JSON.stringify({ mensaje: 'No tienes permiso.' }), { status: 403 }) });

    const resp = await pedir('GET', '/x');

    assert.equal(resp.status, 403);
    assert.equal(window.location.href, '');
});

test('pedir: una red caída lanza un mensaje que la persona entiende', async t => {
    t.after(limpiar);
    entorno({ error: new TypeError('Failed to fetch') });

    await assert.rejects(pedir('GET', '/x'), { message: 'Sin conexión con el servidor, intenta más tarde.' });
});

test('pedir: una petición cancelada a propósito deja pasar el AbortError tal cual', async t => {
    t.after(limpiar);
    const abortada = new DOMException('cancelada', 'AbortError');
    entorno({ error: abortada });

    await assert.rejects(pedir('GET', '/x'), e => e === abortada);
});

test('pedir: un tiempo límite vencido (AbortSignal.timeout) deja pasar el TimeoutError tal cual', async t => {
    t.after(limpiar);
    const vencida = new DOMException('sin respuesta', 'TimeoutError');
    entorno({ error: vencida });

    await assert.rejects(pedir('PUT', '/x'), e => e === vencida);
});

test('pedir: manda el token antiforgery, el encabezado de fetch y el cuerpo como JSON', async t => {
    t.after(limpiar);
    const { llamadas } = entorno({ respuesta: new Response('{}', { status: 200 }), token: 'abc123' });

    await pedir('POST', '/x', { cuerpo: { a: 1 }, parametros: { p: 2 } });

    const { url, opciones } = llamadas[0];
    assert.equal(url, '/x?p=2');
    assert.equal(opciones.headers['RequestVerificationToken'], 'abc123');
    assert.equal(opciones.headers['X-Requested-With'], 'fetch');
    assert.equal(opciones.headers['Content-Type'], 'application/json');
    assert.equal(opciones.body, '{"a":1}');
});
