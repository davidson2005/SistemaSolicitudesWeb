// El layout carga bootstrap.bundle al FINAL de la página, después de los scripts de cada vista. Un script de vista que use
// `bootstrap` mientras se ejecuta (fuera de una función, aunque sea dentro de un if o un for, o antes del primer await de
// una función async que se llama al cargar) falla con "bootstrap is not defined" y deja la pantalla muerta; solo funciona al
// navegar por el menú porque Navegacion.js ya tiene Bootstrap cargado. Se usa dentro de funciones (al abrir un modal).
// Por eso cada script se ejecuta de verdad, con `bootstrap` sin definir y un DOM falso que responde a todo.
// Se corre con: node --test SistemaSolicitudes.Tests/Web/Js
const test = require('node:test');
const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const vm = require('node:vm');

const RAIZ = path.join(__dirname, '../../../SistemaSolicitudesWeb/wwwroot/js');
const CARPETAS = ['Solicitante', 'JefeArea', 'JefeOficina', 'Tecnico', 'Usuarios', 'Subdirector', 'Catalogos', 'Areas', 'Inventario', 'Compras', 'Reportes', 'Bitacora', 'Finanzas', 'Encargado'].map(c => path.join(RAIZ, c));

// Un objeto que acepta cualquier propiedad, llamada, construcción o iteración y devuelve otro igual.
// `then` no existe: así un `await` sobre él se resuelve al instante y el resto de la función corre (no se cuelga)
function comodin() {
    const p = new Proxy(function () {}, {
        get: (_, k) => (k === 'then' ? undefined : k === Symbol.toPrimitive ? () => '' : k === Symbol.iterator ? function* () {} : p),
        apply: () => p,
        construct: () => p
    });
    return p;
}

const esBootstrap = e => /bootstrap is not defined/.test(String(e?.message ?? e));
const turno = () => new Promise(r => setImmediate(r));

// Ejecuta el script como lo haría el navegador al cargarlo y dice si usó `bootstrap`. Cualquier OTRO error (un global que este
// entorno no define, por ejemplo) se relanza tal cual: es un problema de la prueba, no un uso de bootstrap
async function usaBootstrapAlCargar(codigo, nombre) {
    const rechazos = [];
    const alRechazar = e => rechazos.push(e);
    process.on('unhandledRejection', alRechazar);
    try {
        const global = comodin();
        const entorno = {
            document: global, window: global, history: global, apiClient: global, AvisoError: global,
            Avance: global, Paginacion: global, FormularioSolicitud: global, Resolucion: global, Cancelacion: global, Usuarios: global, FuenteUsuarios: global, Catalogos: global, FuenteCatalogos: global, Areas: global, FuenteAreas: global, Inventario: global, FuenteInventario: global, Compras: global, FuenteCompras: global, Reportes: global, FuenteReportes: global, Bitacora: global, FuenteBitacora: global, AutorizacionGasto: global, FuenteFinanzas: global, Encargado: global, FuenteEncargado: global, BandejaEncargado: global, VistoBueno: global, FuenteSubdirector: global, structuredClone, crypto, navigator: global, Asignacion: global, Trabajo: global, PanelDictamen: global, PanelEjecucion: global, Option: global,
            URLSearchParams, AbortController, setTimeout, clearTimeout, console
            // bootstrap NO se define a propósito
        };
        try { vm.runInNewContext(codigo, entorno, { filename: nombre }); }
        catch (e) { if (esBootstrap(e)) return true; throw e; }

        // Las funciones async que el script llama al cargar fallan con una promesa rechazada, no con una excepción.
// Es estricto a propósito: el comodín resuelve los await al instante, así que también marca un `bootstrap` usado DESPUÉS de un
// await de la carga (en el navegador ya estaría cargado). Se prefiere igual: bootstrap se toma al abrir un modal, no al cargar
        await turno();
        await turno();
        if (rechazos.some(esBootstrap)) return true;
        if (rechazos.length) throw rechazos[0];
        return false;
    } finally {
        process.off('unhandledRejection', alRechazar);
    }
}

test('la comprobación detecta bootstrap usado al cargar, incluso dentro de un if', async () => {
    assert.equal(await usaBootstrapAlCargar('const modal = new bootstrap.Modal(el);', 'a.js'), true);
    assert.equal(await usaBootstrapAlCargar('if (true) {\n        bootstrap.Modal.getInstance(x);\n    }', 'b.js'), true);
    assert.equal(await usaBootstrapAlCargar('const modal = () => bootstrap.Modal.getOrCreateInstance(el);', 'c.js'), false);
    assert.equal(await usaBootstrapAlCargar('function abrir() { bootstrap.Modal.getInstance(x); }', 'd.js'), false);
});

test('un error que no es de bootstrap se relanza con su mensaje, no se acusa a bootstrap', async () => {
    await assert.rejects(usaBootstrapAlCargar('globoQueNoExiste.x();', 'e.js'), /globoQueNoExiste is not defined/);
});

test('ningún script de las pantallas del solicitante ni del jefe de área usa bootstrap mientras se carga', async () => {
    let revisados = 0;
    for (const carpeta of CARPETAS) {
        for (const archivo of fs.readdirSync(carpeta).filter(f => f.endsWith('.js'))) {
            revisados++;
            assert.equal(await usaBootstrapAlCargar(fs.readFileSync(path.join(carpeta, archivo), 'utf8'), archivo), false,
                'Al cargarse, ' + path.basename(carpeta) + '/' + archivo + ' usa bootstrap, que el layout carga después');
        }
    }
    assert.ok(revisados > 0, 'no se encontró ningún script que revisar');
});
