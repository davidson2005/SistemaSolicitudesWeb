// Lógica pura de "Por aprobar" del jefe de área: el cuerpo del rechazo, los textos, qué folio queda seleccionado, cuándo recargar
// y la guarda contra el doble clic. Se corre con: node --test SistemaSolicitudes.Tests/Web/Js
const test = require('node:test');
const assert = require('node:assert/strict');
const { cuerpoRechazo, textoResultado, siguienteFolio, textoPendientes, debeRecargar, unaALaVez } =
    require('../../../SistemaSolicitudesWeb/wwwroot/js/JefeArea/resolucion.js');

test('cuerpoRechazo recorta el motivo y lo manda como { motivo }', () => {
    assert.deepEqual(cuerpoRechazo('  Falta indicar el aula  '), { motivo: 'Falta indicar el aula' });
});

test('cuerpoRechazo no manda nada con un motivo vacío o de solo espacios', () => {
    for (const motivo of ['', '   ', '\n\t ', null, undefined])
        assert.equal(cuerpoRechazo(motivo), null, String(motivo));
});

test('cuerpoRechazo acepta 250 caracteres y rechaza 251 (el límite de la API)', () => {
    assert.deepEqual(cuerpoRechazo('a'.repeat(250)), { motivo: 'a'.repeat(250) });
    assert.equal(cuerpoRechazo('a'.repeat(251)), null);
});

test('textoResultado dice qué pasó con qué folio', () => {
    assert.equal(textoResultado('aprobar', 'SOL-26-001'), 'Solicitud SOL-26-001 aprobada. Ya pasó a mantenimiento.');
    assert.equal(textoResultado('rechazar', 'SOL-26-001'), 'Solicitud SOL-26-001 rechazada. La persona verá tu motivo.');
});

test('siguienteFolio elige el que queda en el lugar del resuelto', () => {
    assert.equal(siguienteFolio(['A', 'B', 'C'], 'A'), 'B');
    assert.equal(siguienteFolio(['A', 'B', 'C'], 'B'), 'C');
});

test('siguienteFolio, si el resuelto era el último, elige el nuevo último', () => {
    assert.equal(siguienteFolio(['A', 'B', 'C'], 'C'), 'B');
});

test('siguienteFolio devuelve null cuando no queda ninguno', () => {
    assert.equal(siguienteFolio(['A'], 'A'), null);
    assert.equal(siguienteFolio([], 'A'), null);
});

test('siguienteFolio, si el resuelto ya no estaba en la lista, elige el primero (o null)', () => {
    assert.equal(siguienteFolio(['A', 'B'], 'Z'), 'A');
    assert.equal(siguienteFolio([], 'Z'), null);
});

test('siguienteFolio no modifica la lista que recibe', () => {
    const lista = ['A', 'B'];
    siguienteFolio(lista, 'A');
    assert.deepEqual(lista, ['A', 'B']);
});

test('textoPendientes concuerda en cero, singular y plural', () => {
    assert.equal(textoPendientes(0), 'No hay solicitudes por aprobar.');
    assert.equal(textoPendientes(1), '1 solicitud por aprobar');
    assert.equal(textoPendientes(3), '3 solicitudes por aprobar');
});

test('debeRecargar es verdadero cuando otro ya resolvió la solicitud (404 o 409) y falso en lo demás', () => {
    assert.equal(debeRecargar(404), true);
    assert.equal(debeRecargar(409), true);
    for (const status of [400, 403, 500, 0, undefined, null])
        assert.equal(debeRecargar(status), false, String(status));
});

test('unaALaVez ejecuta la acción una sola vez mientras la anterior no termina', async () => {
    let llamadas = 0;
    let terminar;
    const guardada = unaALaVez(() => { llamadas++; return new Promise(r => { terminar = r; }); });

    const primera = guardada();
    const segunda = await guardada();
    const tercera = await guardada();
    terminar('listo');

    assert.equal(llamadas, 1);
    assert.equal(segunda, undefined);
    assert.equal(tercera, undefined);
    assert.equal(await primera, 'listo');
});

test('unaALaVez vuelve a permitir la acción cuando la anterior terminó, también si falló', async () => {
    let llamadas = 0;
    const guardada = unaALaVez(async () => { llamadas++; if (llamadas === 1) throw new Error('falló'); return 'ok'; });

    await assert.rejects(guardada(), { message: 'falló' });
    assert.equal(await guardada(), 'ok');
    assert.equal(await guardada(), 'ok');
    assert.equal(llamadas, 3);
});
