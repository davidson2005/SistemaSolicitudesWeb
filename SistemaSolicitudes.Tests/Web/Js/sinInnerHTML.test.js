// El texto que llega de la API (descripciones, motivos, nombres) puede traer marcado: en estas pantallas se escribe siempre con
// textContent. Ningún script de las pantallas del solicitante o del jefe de área debe armar HTML a partir de texto.
// Se corre con: node --test SistemaSolicitudes.Tests/Web/Js
const test = require('node:test');
const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');

const RAIZ = path.join(__dirname, '../../../SistemaSolicitudesWeb/wwwroot/js');
const CARPETAS = ['Solicitante', 'JefeArea', 'JefeOficina', 'Tecnico', 'Usuarios', 'Subdirector', 'Catalogos', 'Areas', 'Inventario', 'Compras', 'Reportes', 'Bitacora', 'Finanzas', 'Encargado'].map(c => path.join(RAIZ, c));
const PROHIBIDO = /\b(innerHTML|outerHTML|insertAdjacentHTML)\b|document\s*\.\s*write\b/;

// Quita los comentarios (que sí pueden mencionar innerHTML para explicar por qué no se usa) antes de buscar
function usaHtmlCrudo(codigo) {
    const sinComentarios = codigo.replace(/\/\*[\s\S]*?\*\//g, '').replace(/\/\/.*$/gm, '');
    return PROHIBIDO.test(sinComentarios);
}

test('el detector encuentra el patrón en código y lo ignora en comentarios', () => {
    assert.equal(usaHtmlCrudo('el.innerHTML = texto;'), true);
    assert.equal(usaHtmlCrudo('el.insertAdjacentHTML("beforeend", x)'), true);
    assert.equal(usaHtmlCrudo('document.write(x)'), true);
    assert.equal(usaHtmlCrudo('x.outerHTML = y'), true);
    assert.equal(usaHtmlCrudo('// nunca innerHTML\nel.textContent = texto;'), false);
    assert.equal(usaHtmlCrudo('/* innerHTML no */ el.textContent = texto;'), false);
});

test('ningún script de Solicitante ni de JefeArea arma HTML a partir de texto', () => {
    let revisados = 0;
    for (const carpeta of CARPETAS) {
        for (const archivo of fs.readdirSync(carpeta).filter(f => f.endsWith('.js'))) {
            revisados++;
            assert.equal(usaHtmlCrudo(fs.readFileSync(path.join(carpeta, archivo), 'utf8')), false, path.basename(carpeta) + '/' + archivo);
        }
    }
    assert.ok(revisados > 0, 'no se encontró ningún script que revisar');
});
