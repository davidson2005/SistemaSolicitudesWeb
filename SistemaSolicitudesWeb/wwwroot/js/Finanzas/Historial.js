(function () {
    // "Historial" de Finanzas: una fila por orden con la última decisión de Finanzas (autorizada o rechazada), con partida y monto,
    // y en qué va la orden. Filtros por decisión y por partida, orden por fecha y el total autorizado de lo que se ve.
    // Lee datos de ejemplo de fuenteFinanzas.js (sin conectar). Todo texto con textContent.
    const raiz = document.getElementById('vistaHistorialFinanzas');
    if (!raiz) return;

    window.__finHistorialCancelar?.();
    let vigente = true;
    window.__finHistorialCancelar = () => { vigente = false; };

    const $ = id => raiz.querySelector('#' + id);
    const VB = window.VistoBueno;
    const AG = window.AutorizacionGasto;
    const fuente = FuenteFinanzas.crear();
    const filtros = [...raiz.querySelectorAll('.Sol-Filtro')];

    let filas = [];
    let filtro = '';

    function celda(etiqueta, contenido, clase) {
        const td = document.createElement('td');
        td.setAttribute('role', 'cell');
        td.dataset.etiqueta = etiqueta;
        if (clase) td.className = clase;
        td.textContent = contenido;
        return td;
    }

    function fila(f) {
        const tr = document.createElement('tr');
        tr.setAttribute('role', 'row');
        const th = document.createElement('th');
        th.scope = 'row';
        th.setAttribute('role', 'rowheader');
        th.textContent = 'Orden ' + f.numControl;
        const autorizada = f.resolucion === 'Aprobada';
        const decision = celda('Decisión', autorizada ? 'Autorizada' : 'Rechazada', autorizada ? 'Fin-Aprobada' : 'Fin-Rechazada');
        // El motivo del rechazo, o el del cambio de monto en una autorizada
        if (f.motivo) {
            const motivo = document.createElement('span');
            motivo.className = 'd-block small text-muted fw-normal';
            motivo.textContent = autorizada ? 'Cambio de monto: ' + f.motivo : f.motivo;
            decision.append(motivo);
        }
        tr.append(th,
            celda('Servicio', f.tipoServicio),
            decision,
            celda('Partida', f.partida ?? '—'),
            celda('Monto', f.montoAutorizado != null ? VB.textoMoneda(f.montoAutorizado) : '—'),
            celda('Fecha', VB.textoFecha(f.fecha)),
            celda('Quién', f.usuario),
            celda('En qué va', f.dondeVa));
        return tr;
    }

    function pintar() {
        const vistas = VB.ordenarHistorial(AG.filtrarPorPartida(VB.filtrarHistorial(filas, filtro), $('buscarPartida').value), $('ordenHistorial').value);
        $('tbodyHistorial').replaceChildren(...vistas.map(fila));
        $('estadoLista').textContent = filas.length === 0 ? 'Todavía no pasa ninguna orden por Finanzas.' : 'No hay decisiones con estos filtros.';
        $('estadoLista').classList.toggle('d-none', vistas.length > 0);
        const autorizadas = vistas.filter(f => f.resolucion === 'Aprobada').length;
        $('totalAutorizado').textContent = vistas.length === 0 ? $('estadoLista').textContent : autorizadas === 0 ? vistas.length + (vistas.length === 1 ? ' decisión, ninguna autorizada.' : ' decisiones, ninguna autorizada.')
            : 'Autorizado en lo que se ve: ' + VB.textoMoneda(AG.totalAutorizado(vistas)) + ' en ' + autorizadas + (autorizadas === 1 ? ' orden' : ' órdenes') + '.';
    }

    filtros.forEach(b => b.addEventListener('click', () => {
        filtro = b.dataset.filtro;
        filtros.forEach(x => x.setAttribute('aria-pressed', String(x === b)));
        pintar();
    }));
    $('buscarPartida').addEventListener('input', pintar);
    $('ordenHistorial').addEventListener('change', pintar);

    async function cargar() {
        try {
            // CONECTAR: ver fuenteFinanzas.historial()
            const items = await fuente.historial();
            if (!vigente) return;
            filas = AG.filasHistorial(items);
            pintar();
            AvisoError.ocultarError($('avisoError'), $('buscarPartida'));
        } catch (e) {
            if (!vigente) return;
            $('estadoLista').classList.add('d-none');
            AvisoError.mostrarError($('avisoError'), e.message || 'No se pudo cargar el historial.', cargar);
        }
    }
    cargar();
})();
