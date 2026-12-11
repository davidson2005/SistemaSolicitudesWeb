(function () {
    // "Reportes": tres reportes en pestañas, filtros con atajos de periodo, totales en tarjetas, búsqueda dentro del reporte, CSV e
    // impresión. Sin conectar todavía: los datos vienen de FuenteReportes (fuenteReportes.js). Todo texto se escribe con textContent.
    const raiz = document.getElementById('vistaReportes');
    if (!raiz) return;

    window.__reportesCancelar?.();
    let vigente = true;
    window.__reportesCancelar = () => { vigente = false; };
    const sigue = () => vigente && raiz.isConnected;

    const $ = id => raiz.querySelector('#' + id);
    const R = window.Reportes;
    const FR = window.FuenteReportes;
    const fuente = FR.crear();

    let tipo = 'ordenes';
    let catalogos = { tecnicos: [], areas: [], edificios: [], lugares: [] };
    let reporte = null; // el último que se pintó
    const pestanas = [...raiz.querySelectorAll('[role="tab"]')];
    const errFiltros = $('errFiltros');

    function opcion(valor, etiqueta) {
        const o = document.createElement('option');
        o.value = valor;
        o.textContent = etiqueta;
        return o;
    }
    function mostrarError(mensaje) {
        const caja = document.createElement('div');
        caja.className = 'alert alert-danger small m-0';
        caja.textContent = mensaje;
        errFiltros.replaceChildren(caja);
        errFiltros.focus();
    }
    const fechaLarga = texto => new Date(texto.slice(0, 10) + 'T12:00:00').toLocaleDateString('es-MX', { day: 'numeric', month: 'short', year: 'numeric' });
    const idDe = control => control.value === '' ? null : Number(control.value);

    // ---- Filtros ----
    function llenarEstados() {
        $('fEstado').replaceChildren(opcion('', 'Todos'), ...R.estadosDe(tipo).map(e => opcion(e.valor, e.texto)));
    }
    function llenarLugares() {
        const edificioId = idDe($('fEdificio'));
        const lugares = R.lugaresDe(catalogos.lugares, edificioId);
        $('fLugar').replaceChildren(opcion('', edificioId == null ? 'Elige un edificio' : 'Todos los lugares'), ...lugares.map(l => opcion(l.id, l.nombre)));
        $('fLugar').disabled = edificioId == null;
    }
    function llenarCatalogos() {
        $('fTecnico').replaceChildren(opcion('', 'Todos'), ...catalogos.tecnicos.map(t => opcion(t.id, t.nombre)));
        $('fArea').replaceChildren(opcion('', 'Todas'), ...catalogos.areas.map(a => opcion(a.id, a.nombre)));
        $('fEdificio').replaceChildren(opcion('', 'Todos'), ...catalogos.edificios.map(e => opcion(e.id, e.nombre)));
        llenarLugares();
    }
    // Cambiar de edificio limpia el lugar (el de antes podría ser de otro edificio)
    $('fEdificio').addEventListener('change', llenarLugares);
    raiz.querySelectorAll('#formFiltros input, #formFiltros select').forEach(c => c.addEventListener('change', () => errFiltros.replaceChildren()));

    function leerFiltro() {
        return {
            desde: $('fDesde').value, hasta: $('fHasta').value, estado: $('fEstado').value || null,
            tecnicoId: idDe($('fTecnico')), areaId: idDe($('fArea')), edificioId: idDe($('fEdificio')), lugarId: idDe($('fLugar'))
        };
    }

    // ---- Reporte ----
    function pintarTabla() {
        const filas = R.filtrarFilas(reporte.filas, $('buscarEnReporte').value);
        $('cuerpoReporte').replaceChildren(...filas.map(fila => {
            const tr = document.createElement('tr');
            tr.setAttribute('role', 'row');
            fila.forEach((valor, i) => {
                const celda = document.createElement(i === 0 ? 'th' : 'td');
                if (i === 0) { celda.scope = 'row'; celda.setAttribute('role', 'rowheader'); } else celda.setAttribute('role', 'cell');
                celda.dataset.etiqueta = reporte.columnas[i];
                celda.textContent = valor;
                tr.append(celda);
            });
            return tr;
        }));
        const total = reporte.filas.length;
        $('conteoFilas').textContent = filas.length === total ? total + (total === 1 ? ' fila' : ' filas') : filas.length + ' de ' + total + ' filas';
        const buscado = $('buscarEnReporte').value.trim();
        // En papel no se ve el buscador: se imprime qué búsqueda recortó la tabla
        $('busquedaImpresa').textContent = buscado ? 'Búsqueda: «' + buscado + '» (' + filas.length + ' de ' + total + ' filas; los totales son de todo el reporte)' : '';
        $('sinFilas').textContent = total === 0 ? 'No hay datos con estos filtros en el periodo.' : 'Ninguna fila coincide con la búsqueda.';
        $('sinFilas').classList.toggle('d-none', filas.length > 0);
        disponibleCsv(filas.length > 0);
    }
    function disponibleCsv(si) {
        $('btnCsv').setAttribute('aria-disabled', String(!si));
        $('btnCsv').classList.toggle('disabled', !si);
    }

    function pintarReporte(r) {
        reporte = r;
        $('tituloReporte').textContent = r.titulo;
        $('periodoReporte').textContent = 'Del ' + fechaLarga(r.desde) + ' al ' + fechaLarga(r.hasta);
        $('generadoReporte').textContent = 'Generado el ' + new Date(r.generado).toLocaleString('es-MX', { dateStyle: 'medium', timeStyle: 'short' }) + ' por ' + r.generadoPor;
        $('filtrosReporte').replaceChildren(...r.filtros.map(f => Object.assign(document.createElement('li'), { textContent: f })));
        $('totalesReporte').replaceChildren(...r.totales.map(t => Object.assign(document.createElement('li'), { textContent: t })));
        $('encabezadoReporte').replaceChildren(...r.columnas.map(c => {
            const th = document.createElement('th');
            th.scope = 'col';
            th.setAttribute('role', 'columnheader');
            th.textContent = c;
            return th;
        }));
        $('buscarEnReporte').value = '';
        pintarTabla();
        $('areaReporte').hidden = false;
    }

    // Un reporte que no salió no deja a la vista el anterior (ni su CSV ni su impresión)
    function ocultarReporte() {
        reporte = null;
        $('areaReporte').hidden = true;
        disponibleCsv(false);
    }

    // Una sola petición a la vez: la API limita a 2 por usuario (el limitador "pdf" también frena el JSON) y no cancela las viejas.
    // Si se pide otro reporte mientras uno se genera, se guarda solo el último pedido y sale al terminar el actual
    let generando = false;
    let otroPendiente = false;
    async function generar() {
        if (generando) { otroPendiente = true; return; }
        generando = true;
        $('panelReporte').setAttribute('aria-busy', 'true');
        try {
            do {
                otroPendiente = false;
                await generarAhora();
            } while (otroPendiente && sigue());
        } finally {
            generando = false;
            $('panelReporte').removeAttribute('aria-busy');
        }
    }

    async function generarAhora() {
        errFiltros.replaceChildren();
        AvisoError.ocultarError($('avisoError'), $('btnGenerar'));
        const filtro = leerFiltro();
        const tipoPedido = tipo;
        // Lo mismo que respondería la API, sin esperar: fechas, periodo, estado y lugar
        const error = R.validarFiltro(filtro, { hoy: FR.hoyLocal(), lugares: catalogos.lugares, estados: R.estadosDe(tipoPedido) });
        if (error) { $('estadoReporte').textContent = ''; ocultarReporte(); mostrarError(error); return; }
        $('estadoReporte').textContent = 'Generando el reporte...';
        try {
            // CONECTAR: GET /Proxy/Reportes/{Ordenes|Prestamos|Materiales}?{R.aConsulta(filtro)}
            const r = await fuente[tipoPedido](filtro);
            if (!sigue() || otroPendiente) return; // llegó otro pedido: este ya no es el que se quiere ver
            pintarReporte(r);
            const n = r.filas.length;
            $('estadoReporte').textContent = 'Listo: ' + r.titulo.toLowerCase() + ', ' + n + (n === 1 ? ' fila.' : ' filas.');
        } catch (e) {
            if (!sigue() || otroPendiente) return;
            $('estadoReporte').textContent = '';
            ocultarReporte();
            if (e.status === 400) { mostrarError(e.message); return; }
            AvisoError.mostrarError($('avisoError'), R.mensajeDeFallo(e), generar);
        }
    }

    $('formFiltros').addEventListener('submit', e => { e.preventDefault(); generar(); });
    raiz.querySelectorAll('[data-atajo]').forEach(b => b.addEventListener('click', () => {
        const rango = R.atajo(b.dataset.atajo, FR.hoyLocal());
        $('fDesde').value = rango.desde;
        $('fHasta').value = rango.hasta;
        generar();
    }));
    $('btnLimpiar').addEventListener('click', () => {
        $('formFiltros').reset();
        llenarEstados();
        llenarLugares();
        generar();
        $('fDesde').focus();
    });
    $('buscarEnReporte').addEventListener('input', () => {
        if (!reporte) return;
        pintarTabla();
        $('estadoReporte').textContent = $('conteoFilas').textContent + '.';
    });

    // ---- Pestañas (se eligen al activar; las flechas solo mueven el foco). El estado no viaja de un reporte a otro ----
    function elegir(nuevo) {
        tipo = nuevo;
        for (const tab of pestanas) {
            const elegida = tab.dataset.tipo === tipo;
            tab.setAttribute('aria-selected', String(elegida));
            tab.toggleAttribute('focusgroupstart', elegida);
            if (elegida) $('panelReporte').setAttribute('aria-labelledby', tab.id);
        }
        llenarEstados();
        ocultarReporte();
        generar();
    }
    pestanas.forEach(tab => tab.addEventListener('click', () => {
        if (tab.getAttribute('aria-selected') !== 'true') elegir(tab.dataset.tipo);
    }));

    // ---- Descargas ----
    $('btnCsv').addEventListener('click', e => {
        if (!reporte || e.currentTarget.getAttribute('aria-disabled') === 'true') return;
        const filas = R.filtrarFilas(reporte.filas, $('buscarEnReporte').value);
        const completo = R.nombreArchivo(reporte.titulo, reporte.desde.slice(0, 10), reporte.hasta.slice(0, 10), 'csv');
        const nombre = filas.length === reporte.filas.length ? completo : completo.replace(/\.csv$/, '-filtrado.csv');
        const enlace = document.createElement('a');
        enlace.href = URL.createObjectURL(new Blob([R.aCsv(reporte.columnas, filas)], { type: 'text/csv;charset=utf-8' }));
        enlace.download = nombre;
        enlace.click();
        setTimeout(() => URL.revokeObjectURL(enlace.href), 1000);
        $('estadoReporte').textContent = 'Se generó ' + nombre + ' con ' + filas.length + (filas.length === 1 ? ' fila.' : ' filas.');
    });
    $('btnImprimir').addEventListener('click', () => { if (reporte) window.print(); });
    // CONECTAR: el PDF es GET /Proxy/Reportes/{tipo}?{R.aConsulta(filtro)}&formato=pdf (descarga; nombre con R.nombreArchivo(..., 'pdf'))
    $('btnPdf').addEventListener('click', e => e.preventDefault());

    // ---- Inicio: catálogos y el reporte de los últimos 30 días ----
    llenarEstados();
    disponibleCsv(false);
    (async () => {
        try {
            catalogos = await fuente.catalogos();
            if (!sigue()) return;
            llenarCatalogos();
        } catch {
            if (!sigue()) return;
            llenarCatalogos(); // sin catálogos los filtros quedan en "Todos"; el reporte sale igual
        }
        generar();
    })();
})();
