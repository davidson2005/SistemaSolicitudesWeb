(function () {
    // "Historial" del subdirector: una fila por orden que pasó por el visto bueno, con la última decisión de ese paso y en qué
    // va el gasto, y el detalle en un modal. Por ahora lee datos de ejemplo de fuenteSubdirector.js (sin conectar: decisión de
    // David); al conectar solo cambia la fuente (busca "CONECTAR:"). Todo texto de datos se escribe con textContent.
    const raiz = document.getElementById('vistaHistorialSD');
    if (!raiz) return;

    // Una visita anterior a esta pantalla (Navegacion.js reemplaza el contenido sin recargar) no debe escribir en la nueva
    window.__sdHistorialCancelar?.();
    let vigente = true;
    window.__sdHistorialCancelar = () => { vigente = false; };

    const $ = id => raiz.querySelector('#' + id);
    const fuente = FuenteSubdirector.crear();
    const TAMANO_PAGINA = 10;

    const tbody = $('tbodyHistorial');
    const estadoLista = $('estadoLista');
    const aviso = $('avisoError');
    const orden = $('ordenHistorial');
    const paginacion = $('paginacion');
    const botonAnterior = $('btnAnterior');
    const botonSiguiente = $('btnSiguiente');

    let todas = [];      // filas de todas las órdenes (FilaHistorial)
    let filtro = '';
    let pagina = 1;

    const poner = (id, texto) => { $(id).textContent = texto || '—'; };
    const mostrar = (id, si) => $(id).classList.toggle('d-none', !si);

    function celda(etiqueta, contenido) {
        const td = document.createElement('td');
        td.setAttribute('role', 'cell');
        td.dataset.etiqueta = etiqueta;
        td.textContent = contenido;
        return td;
    }

    function fila(f) {
        const tr = document.createElement('tr');
        tr.setAttribute('role', 'row');

        const th = document.createElement('th');
        th.scope = 'row';
        th.setAttribute('role', 'rowheader');
        const numero = document.createElement('button');
        numero.type = 'button';
        numero.className = 'Sol-Folio';
        numero.textContent = 'Orden ' + f.numControl;
        numero.setAttribute('aria-label', 'Ver detalle de la orden ' + f.numControl);
        numero.addEventListener('click', () => abrirDetalle(f.numControl, numero));
        th.appendChild(numero);

        tr.append(
            th,
            celda('Servicio', f.tipoServicio),
            celda('Decisión', VistoBueno.textoDecision(f.resolucion)),
            celda('Fecha', VistoBueno.textoFecha(f.fecha)),
            celda('Quién', f.usuario),
            celda('Dónde va', f.dondeVa)
        );
        return tr;
    }

    // Anterior y Siguiente no usan `disabled`: un botón que se deshabilita con el foco lo pierde (cae a <body>)
    function disponible(boton, hay) {
        boton.setAttribute('aria-disabled', String(!hay));
        boton.classList.toggle('disabled', !hay);
    }
    const estaDisponible = boton => boton.getAttribute('aria-disabled') !== 'true';

    // Filtra, ordena y pagina en el navegador (CONECTAR: si la API llega a paginar este historial, se le pasan filtro, orden y página)
    function pintar() {
        const filas = VistoBueno.ordenarHistorial(VistoBueno.filtrarHistorial(todas, filtro), orden.value);
        const paginas = Math.max(1, Math.ceil(filas.length / TAMANO_PAGINA));
        pagina = Math.min(Math.max(1, pagina), paginas);
        const datos = filas.slice((pagina - 1) * TAMANO_PAGINA, pagina * TAMANO_PAGINA);

        tbody.replaceChildren(...datos.map(fila));
        estadoLista.textContent = filtro ? 'No hay órdenes con ese filtro.' : 'Todavía no pasa ninguna orden por el visto bueno.';
        estadoLista.classList.toggle('d-none', datos.length > 0);

        const pie = Paginacion.estado({ pagina, tamanoPagina: TAMANO_PAGINA, datos, total: filas.length }, 'órdenes', 'orden');
        $('paginacionTexto').textContent = pie.texto;
        disponible(botonAnterior, pie.hayAnterior);
        disponible(botonSiguiente, pie.haySiguiente);
        paginacion.classList.toggle('d-none', !pie.visible);
    }

    async function cargar() {
        estadoLista.textContent = 'Cargando órdenes...';
        estadoLista.classList.remove('d-none');
        try {
            const items = await fuente.historial();
            if (!vigente) return;
            todas = VistoBueno.filasHistorial(items);
            pintar();
            AvisoError.ocultarError(aviso, raiz.querySelector('.Sol-Tabla'));
        } catch (e) {
            if (!vigente) return;
            tbody.replaceChildren();
            paginacion.classList.add('d-none');
            estadoLista.classList.add('d-none');
            AvisoError.mostrarError(aviso, e.message || 'No se pudo cargar el historial.', cargar);
        }
    }

    raiz.querySelectorAll('.Sol-Filtro').forEach(boton => boton.addEventListener('click', () => {
        raiz.querySelectorAll('.Sol-Filtro').forEach(b => b.setAttribute('aria-pressed', String(b === boton)));
        filtro = boton.dataset.filtro;
        pagina = 1;
        pintar();
    }));
    orden.addEventListener('change', () => { pagina = 1; pintar(); });
    botonAnterior.addEventListener('click', () => { if (estaDisponible(botonAnterior)) { pagina--; pintar(); } });
    botonSiguiente.addEventListener('click', () => { if (estaDisponible(botonSiguiente)) { pagina++; pintar(); } });

    // ---- Detalle ----
    const modalEl = $('modalDetalle');
    // bootstrap.bundle se carga al final del layout: se toma al abrir, no al correr el script
    const modal = () => bootstrap.Modal.getOrCreateInstance(modalEl);

    // Bootstrap solo devuelve el foco al botón que abrió el modal cuando se abre con data-bs-toggle, no con show() desde código
    let disparador = null;
    let apertura = 0;
    let abierta = null;
    modalEl.addEventListener('hidden.bs.modal', () => {
        apertura++;
        if (disparador?.isConnected) disparador.focus({ preventScroll: true });
        disparador = null;
    });

    function pintarFotos(n, fotos) {
        $('dicFotos').replaceChildren(...fotos.map((foto, i) => {
            const li = document.createElement('li');
            const url = fuente.urlFoto(n, Number(foto.id));
            if (url === null) {
                li.className = 'SD-FotoEjemplo';
                const icono = document.createElement('i');
                icono.className = 'bi bi-image';
                icono.setAttribute('aria-hidden', 'true');
                const texto = document.createElement('span');
                texto.textContent = 'Foto ' + (i + 1);
                li.append(icono, texto);
                return li;
            }
            const enlace = document.createElement('a');
            enlace.href = url;
            enlace.target = '_blank';
            enlace.rel = 'noopener';
            enlace.setAttribute('aria-label', 'Abrir la foto ' + (i + 1) + ' del dictamen (se abre en otra pestaña)');
            const imagen = document.createElement('img');
            imagen.src = url;
            imagen.alt = 'Foto ' + (i + 1) + ' del dictamen';
            imagen.loading = 'lazy';
            enlace.appendChild(imagen);
            li.appendChild(enlace);
            return li;
        }));
    }

    function pintarDetalle(d, dictamen, a) {
        mostrar('detUrgente', d.prioridad === 'Urgente');
        poner('detFolio', d.folioSolicitud);
        poner('detSolicitante', d.solicitante);
        poner('detArea', d.area);
        poner('detLugar', [d.edificio, d.lugarFalla].filter(Boolean).join(', '));
        poner('detDescripcion', d.descripcionSolicitud);
        poner('detServicio', d.tipoServicio);
        poner('detEstado', VistoBueno.textoEstadoOrden(d.estado));
        mostrar('detDatos', true);

        const externa = VistoBueno.esExterna(d);
        mostrar('detExterna', externa);
        if (externa) poner('extProveedor', d.proveedorExterno);
        mostrar('detDictamen', dictamen != null);
        if (dictamen) {
            poner('dicTecnico', dictamen.tecnico);
            poner('dicDescripcion', dictamen.descripcion);
            poner('dicCosto', VistoBueno.textoMoneda(dictamen.costoEstimado));
            poner('dicDias', dictamen.diasEstimados != null ? dictamen.diasEstimados + (dictamen.diasEstimados === 1 ? ' día' : ' días') : '');
            pintarFotos(d.numControl, dictamen.fotos ?? []);
        }

        // Partida, monto y cotización solo existen cuando Finanzas ya autorizó el gasto
        const autorizada = a.autorizacion === 'Autorizada';
        mostrar('detGasto', autorizada);
        $('detAviso').textContent = '';
        if (autorizada) {
            poner('gasPartida', a.partida);
            poner('gasMonto', VistoBueno.textoMoneda(a.montoAutorizado));
            // Conectado, la cotización se abre en otra pestaña y el botón lo dice; sin conectar solo muestra el aviso
            const abreOtraPestana = fuente.urlCotizacion(d.numControl) !== null;
            $('btnCotizacion').setAttribute('aria-label', abreOtraPestana ? 'Ver cotización (se abre en otra pestaña)' : 'Ver cotización');
        }

        const decisiones = a.decisiones ?? [];
        mostrar('detDecisiones', decisiones.length > 0);
        $('listaDecisiones').replaceChildren(...decisiones.map(dec => {
            const li = document.createElement('li');
            const linea = document.createElement('span');
            linea.textContent = [VistoBueno.textoPaso(dec.paso), VistoBueno.textoResolucion(dec.resolucion), dec.usuario, VistoBueno.textoFecha(dec.fecha)]
                .filter(Boolean).join(' · ');
            li.appendChild(linea);
            if (dec.motivo) {
                const motivo = document.createElement('span');
                motivo.className = 'SD-Motivo';
                motivo.textContent = dec.motivo;
                li.appendChild(motivo);
            }
            return li;
        }));
    }

    async function abrirDetalle(n, boton) {
        const mia = ++apertura;
        disparador = boton;
        abierta = n;
        poner('detNumero', String(n));
        mostrar('detCargando', true);
        ['detError', 'detDatos', 'detDictamen', 'detExterna', 'detGasto', 'detDecisiones', 'detUrgente'].forEach(id => mostrar(id, false));
        modal().show();

        try {
            const [d, dictamen, a] = await Promise.all([fuente.detalle(n), fuente.dictamen(n), fuente.autorizacion(n)]);
            if (!vigente || mia !== apertura) return;
            mostrar('detCargando', false);
            pintarDetalle(d, dictamen, a);
        } catch (e) {
            if (!vigente || mia !== apertura) return;
            mostrar('detCargando', false);
            $('detError').textContent = e.message || 'No se pudo abrir la orden.';
            mostrar('detError', true);
        }
    }

    $('btnCotizacion').addEventListener('click', () => {
        if (abierta === null) return;
        const url = fuente.urlCotizacion(abierta);
        if (url === null) {
            $('detAviso').textContent = 'Pendiente de conectar: aquí se abriría la cotización de la orden ' + abierta + '.';
            return;
        }
        // Conectado: la cotización (PDF o imagen) se abre en otra pestaña
        window.open(url, '_blank', 'noopener');
    });

    cargar();
})();
