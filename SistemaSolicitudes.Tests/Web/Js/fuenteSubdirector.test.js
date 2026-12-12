// Pruebas de la fuente de ejemplo del subdirector: datos en memoria con la misma forma que el JSON de api/Ordenes.
// Las acciones no cambian nada (decisión de David: los botones terminan en "pendiente de conectar").
// Se corren con: node --test SistemaSolicitudes.Tests/Web/Js
const test = require('node:test');
const assert = require('node:assert/strict');
const { crear, EJEMPLO } = require('../../../SistemaSolicitudesWeb/wwwroot/js/Subdirector/fuenteSubdirector.js');

const de = n => EJEMPLO.ordenes[n];
const pendientes = () => EJEMPLO.pendientes.map(de);
const historial = () => EJEMPLO.historial.map(de);
const textos = o => JSON.stringify(o);

test('las pendientes cubren lo que la pantalla debe mostrar', () => {
    const p = pendientes();
    assert.equal(p.length, 6);
    for (const o of p) {
        assert.equal(o.autorizacion.autorizacion, 'PorVoBo', 'orden ' + o.orden.numControl);
        assert.ok(['EnDiagnostico', 'Asignada'].includes(o.detalle.estado), 'orden ' + o.orden.numControl);
    }
    assert.ok(p.some(o => o.orden.prioridad === 'Urgente'));
    assert.ok(p.some(o => o.dictamen === null && o.detalle.ejecucion === 'Externo' && o.detalle.estado === 'Asignada'
        && o.autorizacion.decisiones.length === 0));
    assert.ok(p.some(o => o.autorizacion.decisiones.some(d => d.resolucion === 'Rechazada')
        && o.autorizacion.decisiones.some(d => d.resolucion === 'Reabierta')));
    assert.ok(p.some(o => o.dictamen?.fotos.length === 6));
    assert.ok(p.some(o => o.detalle.descripcionSolicitud.length === 500 && o.dictamen?.descripcion.length === 500));
    assert.ok(p.some(o => textos(o).includes('<b>')), 'falta un texto con <b> para comprobar textContent');
    // Una palabra larga sin espacios (una dirección web en el nombre) prueba que el ítem de la lista no se desborda
    assert.ok(p.some(o => /\S{40,}/.test(o.orden.proveedorExterno ?? '')), 'falta un proveedor con una palabra de 40 caracteres o más');
});

test('una orden terminada trae el trabajo realizado y una cerrada también la fecha de verificación', () => {
    for (const o of Object.values(EJEMPLO.ordenes)) {
        const estado = o.orden.estado;
        if (estado === 'FinalizadaTecnico' || estado === 'Cerrada') {
            assert.ok(o.orden.trabajoRealizado, 'orden ' + o.orden.numControl);
            assert.equal(o.detalle.trabajoRealizado, o.orden.trabajoRealizado);
        }
        if (estado === 'Cerrada') assert.ok(o.orden.fechaVerificacion, 'orden ' + o.orden.numControl);
    }
});

test('el historial cubre cada paso por el que puede ir el gasto', () => {
    const h = historial();
    assert.equal(h.length, 12);
    for (const o of h) assert.ok(o.autorizacion.decisiones.some(d => d.paso === 'PorVoBo'), 'orden ' + o.orden.numControl);

    const con = (autorizacion, estado) => h.some(o => o.autorizacion.autorizacion === autorizacion && (!estado || o.detalle.estado === estado));
    assert.ok(con('PorPresupuesto'));
    assert.ok(con('Autorizada', 'EnProceso'));
    assert.ok(con('Autorizada', 'Cerrada'));
    assert.ok(con('Rechazada', 'EnDiagnostico'));
    assert.ok(h.some(o => o.detalle.estado === 'Cancelada'));
    assert.ok(con('PorValidar'));
    const otraVez = h.filter(o => o.autorizacion.autorizacion === 'PorVoBo');
    assert.ok(otraVez.length > 0 && otraVez.every(o => EJEMPLO.pendientes.includes(o.orden.numControl)));

    for (const o of h.filter(o => o.autorizacion.autorizacion === 'Autorizada')) {
        assert.match(o.autorizacion.partida, /^\d{5}$/);
        assert.ok(o.autorizacion.montoAutorizado > 0);
        assert.notEqual(o.autorizacion.cotizacion, null);
    }
    const quienes = new Set(h.flatMap(o => o.autorizacion.decisiones.filter(d => d.paso === 'PorVoBo').map(d => d.usuario)));
    assert.ok(quienes.size >= 2);
});

test('los datos de cada orden son coherentes entre sí', () => {
    for (const [n, o] of Object.entries(EJEMPLO.ordenes)) {
        const externa = o.detalle.ejecucion === 'Externo';
        assert.equal(Number(n), o.orden.numControl);
        assert.equal(o.detalle.numControl, o.orden.numControl);
        assert.equal(o.autorizacion.numControl, o.orden.numControl);
        assert.equal(o.orden.estado, o.detalle.estado);
        assert.equal(externa, typeof o.orden.proveedorExterno === 'string', 'orden ' + n);
        assert.equal(o.orden.proveedorExterno, o.detalle.proveedorExterno);
        if (externa) {
            assert.equal(o.orden.tecnico, null);
            assert.equal(o.dictamen, null);
            assert.equal(o.autorizacion.costoEstimado, null);
        } else {
            assert.equal(o.autorizacion.costoEstimado, o.dictamen.costoEstimado, 'orden ' + n);
        }
    }
});

// Las propiedades públicas de cada clase de un archivo de DTO de la API, como las serializa System.Text.Json (camelCase)
function propiedadesDe(archivo) {
    const fs = require('node:fs');
    const path = require('node:path');
    const texto = fs.readFileSync(path.join(__dirname, '../../../SistemaSolicitudesApplication/Ordenes', archivo), 'utf8');
    const clases = {};
    for (const bloque of texto.split(/public class /).slice(1)) {
        const nombre = bloque.match(/^\w+/)[0];
        const cuerpo = bloque.slice(0, bloque.indexOf('\n    }'));
        clases[nombre] = [...cuerpo.matchAll(/public [\w<>?,\s]+? (\w+) \{ get; set; \}/g)]
            .map(m => m[1][0].toLowerCase() + m[1].slice(1)).sort();
    }
    return clases;
}

test('los datos de ejemplo tienen exactamente los campos de los DTO de la API (un cambio de nombre en la API falla aquí)', () => {
    const dtos = { ...propiedadesDe('OrdenDtos.cs'), ...propiedadesDe('DictamenDtos.cs'), ...propiedadesDe('AutorizacionDtos.cs') };
    const claves = o => Object.keys(o).sort();
    for (const [n, o] of Object.entries(EJEMPLO.ordenes)) {
        assert.deepEqual(claves(o.orden), dtos.OrdenListaDto, 'OrdenListaDto de la orden ' + n);
        assert.deepEqual(claves(o.detalle), dtos.OrdenDetalleDto, 'OrdenDetalleDto de la orden ' + n);
        assert.deepEqual(claves(o.autorizacion), dtos.AutorizacionDto, 'AutorizacionDto de la orden ' + n);
        for (const d of o.autorizacion.decisiones) assert.deepEqual(claves(d), dtos.DecisionAutorizacionDto, 'decisión de la orden ' + n);
        if (o.autorizacion.cotizacion) assert.deepEqual(claves(o.autorizacion.cotizacion), dtos.EvidenciaDto, 'cotización de la orden ' + n);
        if (o.dictamen) {
            assert.deepEqual(claves(o.dictamen), dtos.DictamenDto, 'DictamenDto de la orden ' + n);
            for (const f of o.dictamen.fotos) assert.deepEqual(claves(f), dtos.EvidenciaDto, 'foto de la orden ' + n);
        }
    }
});

test('la lectura de los DTO encuentra sus propiedades (si no, la prueba anterior compararía listas vacías)', () => {
    const dtos = propiedadesDe('OrdenDtos.cs');
    assert.ok(dtos.OrdenListaDto.includes('proveedorExterno'));
    assert.ok(dtos.OrdenDetalleDto.length >= 20);
});

test('dos fuentes no comparten datos y lo devuelto son copias', async () => {
    const a = crear(), b = crear();
    const antes = structuredClone(EJEMPLO);
    const lista = await a.pendientes();
    lista[0].tipoServicio = 'cambiado';
    (await a.detalle(lista[0].numControl)).descripcionSolicitud = 'cambiado';
    assert.notEqual((await a.pendientes())[0].tipoServicio, 'cambiado');
    assert.equal((await b.pendientes()).length, 6);
    assert.equal((await a.historial()).length, 12);
    assert.deepEqual(EJEMPLO, antes);
});

test('una orden que no existe responde 404 con el texto de la API', async () => {
    const f = crear();
    for (const leer of [n => f.detalle(n), n => f.dictamen(n), n => f.autorizacion(n)])
        await assert.rejects(leer(999), { status: 404, message: 'No existe la orden 999.' });
});

test('la externa no tiene dictamen', async () => {
    const f = crear();
    const externa = pendientes().find(o => o.detalle.ejecucion === 'Externo');
    assert.equal(await f.dictamen(externa.orden.numControl), null);
});

test('las acciones responden sin conectar y no cambian nada', async () => {
    const f = crear();
    const n = EJEMPLO.pendientes[0];
    // La pantalla decide con fuente.conectado; las acciones no devuelven nada, como apiClient.put con una respuesta sin cuerpo
    assert.equal(f.conectado, false);
    assert.equal(await f.darVistoBueno(n), undefined);
    assert.equal(await f.rechazar(n, 'Motivo'), undefined);
    assert.equal((await f.pendientes()).length, 6);
    assert.equal((await f.autorizacion(n)).autorizacion, 'PorVoBo');
});

test('rechazar valida el motivo como la API', async () => {
    const f = crear();
    const n = EJEMPLO.pendientes[0];
    await assert.rejects(f.rechazar(n, '   '), { status: 400, message: 'Escribe el motivo del rechazo.' });
    await assert.rejects(f.rechazar(n, 'a'.repeat(501)), { status: 400, message: 'El motivo no puede pasar de 500 caracteres.' });
    await assert.rejects(f.rechazar(999, 'Motivo'), { status: 404 });
});

test('sin conectar no hay direcciones de fotos ni de cotización', () => {
    const f = crear();
    assert.equal(f.urlFoto(EJEMPLO.pendientes[0], 1), null);
    assert.equal(f.urlCotizacion(EJEMPLO.historial[0]), null);
});
