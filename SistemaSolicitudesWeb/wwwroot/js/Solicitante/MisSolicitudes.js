(function () {
    // "Mis solicitudes": lista paginada con filtros y detalle. Los datos llegan de la API por /Proxy/Solicitudes
    // (la API ya devuelve solo las solicitudes de quien inició sesión). Todo texto de la API se escribe con textContent.
    const raiz = document.getElementById('vistaMisSolicitudes');
    if (!raiz) return;

    // Una visita anterior a esta pantalla (Navegacion.js reemplaza el contenido sin recargar) no debe escribir en la nueva
    window.__misSolicitudesCancelar?.();

    // Los nodos se toman de esta vista una sola vez; así una respuesta tardía nunca toca los de otra
    const $ = id => raiz.querySelector('#' + id);
    const TAMANO_PAGINA = 10;

    const tbody = $('tbodyMisSolicitudes');
    const estadoLista = $('estadoLista');
    const paginacion = $('paginacion');
    const aviso = $('avisoError');
    const orden = $('ordenSolicitudes');

    let pagina = 1;
    let estado = '';
    let peticion = null;
    let peticionDetalle = null;
    window.__misSolicitudesCancelar = () => { peticion?.abort(); peticionDetalle?.abort(); };

    const fecha = valor => (valor ? new Date(valor).toLocaleDateString('es-MX') : '');

    function celda(etiqueta, contenido) {
        const td = document.createElement('td');
        td.setAttribute('role', 'cell');
        td.dataset.etiqueta = etiqueta;
        if (contenido instanceof Node) td.appendChild(contenido);
        else td.textContent = contenido ?? '';
        return td;
    }

    // Barra de pasos y texto del avance; el color se repite en el texto para no depender solo de él
    function avance(solicitud) {
        const datos = window.Avance.calcular(solicitud.estado, solicitud.estadoOrden);
        const caja = document.createElement('div');
        caja.className = 'Sol-Avance';

        const pasos = document.createElement('div');
        pasos.className = 'Sol-Pasos';
        pasos.setAttribute('aria-hidden', 'true');
        for (let i = 1; i <= datos.pasos; i++) {
            const paso = document.createElement('i');
            if (i < datos.actual || (i === datos.actual && datos.tono === 'ok')) paso.className = 'hecho';
            else if (i === datos.actual) paso.className = 'actual';
            pasos.appendChild(paso);
        }

        const texto = document.createElement('span');
        texto.className = 'Sol-Texto ' + datos.tono;
        texto.textContent = datos.texto;

        caja.append(pasos, texto);
        return caja;
    }

    function fila(solicitud) {
        const tr = document.createElement('tr');
        tr.setAttribute('role', 'row');

        const th = document.createElement('th');
        th.scope = 'row';
        th.setAttribute('role', 'rowheader');
        const folio = document.createElement('button');
        folio.type = 'button';
        folio.className = 'Sol-Folio';
        folio.textContent = solicitud.folio;
        folio.setAttribute('aria-label', 'Ver detalle de la solicitud ' + solicitud.folio);
        folio.addEventListener('click', () => abrirDetalle(solicitud.folio));
        th.appendChild(folio);

        tr.append(
            th,
            celda('Servicio', solicitud.tipoServicio),
            celda('Descripción', solicitud.descripcion),
            celda('Fecha', fecha(solicitud.fecha)),
            celda('Avance', avance(solicitud))
        );
        return tr;
    }

    function mostrarError(mensaje) {
        aviso.textContent = mensaje;
        aviso.classList.remove('d-none');
    }

    async function cargar() {
        peticion?.abort();
        peticion = new AbortController();

        aviso.classList.add('d-none');
        estadoLista.textContent = 'Cargando solicitudes...';
        estadoLista.classList.remove('d-none');

        try {
            const respuesta = await apiClient.get('/Proxy/Solicitudes',
                { pagina, tamanoPagina: TAMANO_PAGINA, estado, orden: orden.value },
                { signal: peticion.signal });

            tbody.replaceChildren(...respuesta.datos.map(fila));
            estadoLista.textContent = 'Aún no tienes solicitudes' + (estado ? ' con este estado.' : '.');
            estadoLista.classList.toggle('d-none', respuesta.datos.length > 0);

            const hasta = (respuesta.pagina - 1) * respuesta.tamanoPagina + respuesta.datos.length;
            $('paginacionTexto').textContent = 'Mostrando ' + hasta + ' de ' + respuesta.total + ' solicitudes';
            $('btnAnterior').disabled = respuesta.pagina <= 1;
            $('btnSiguiente').disabled = hasta >= respuesta.total;
            paginacion.classList.toggle('d-none', respuesta.total === 0);
        } catch (e) {
            if (e.name === 'AbortError') return;
            tbody.replaceChildren();
            paginacion.classList.add('d-none');
            estadoLista.classList.add('d-none');
            mostrarError(e.message || 'No se pudieron cargar tus solicitudes.');
        }
    }

    // ---- Detalle ----
    const modalEl = $('modalDetalle');
    const modal = new bootstrap.Modal(modalEl);
    function poner(id, texto) {
        $(id).textContent = texto || '—';
    }

    async function abrirDetalle(folio) {
        peticionDetalle?.abort();
        peticionDetalle = new AbortController();

        poner('detFolio', folio);
        $('detCargando').classList.remove('d-none');
        ['detError', 'detDatos', 'detMotivo', 'detOrden'].forEach(id => $(id).classList.add('d-none'));
        modal.show();

        try {
            const d = await apiClient.get('/Proxy/Solicitudes/' + encodeURIComponent(folio), null,
                { signal: peticionDetalle.signal });

            const av = window.Avance.calcular(d.estado, d.orden?.estado ?? null);
            poner('detEstado', av.texto);
            poner('detFecha', fecha(d.fecha));
            poner('detLugar', [d.edificio, d.lugarFalla].filter(Boolean).join(', '));
            poner('detDescripcion', d.descripcion);
            poner('detEjecucion', d.ejecucion);
            $('detDatos').classList.remove('d-none');

            if (d.motivoRechazo) {
                poner('detMotivoTexto', d.motivoRechazo);
                $('detMotivo').classList.remove('d-none');
            }

            if (d.orden) {
                poner('ordNumero', d.orden.numControl != null ? '#' + d.orden.numControl : '');
                poner('ordEstado', window.Avance.textoOrden(d.orden.estado));
                poner('ordTecnico', d.orden.tecnico);
                poner('ordTrabajo', d.orden.trabajoARealizar);
                poner('ordRealizado', d.orden.trabajoRealizado);
                poner('ordDias', d.orden.diasEstimados != null ? d.orden.diasEstimados + ' días' : '');
                $('detOrden').classList.remove('d-none');
            }
        } catch (e) {
            if (e.name === 'AbortError') return;
            $('detError').textContent = e.message || 'No se pudo cargar la solicitud.';
            $('detError').classList.remove('d-none');
        } finally {
            $('detCargando').classList.add('d-none');
        }
    }

    // ---- Eventos ----
    raiz.querySelectorAll('.Sol-Filtro').forEach(boton => boton.addEventListener('click', () => {
        raiz.querySelectorAll('.Sol-Filtro').forEach(b => b.setAttribute('aria-pressed', String(b === boton)));
        estado = boton.dataset.estado;
        pagina = 1;
        cargar();
    }));

    orden.addEventListener('change', () => { pagina = 1; cargar(); });
    $('btnAnterior').addEventListener('click', () => { pagina--; cargar(); });
    $('btnSiguiente').addEventListener('click', () => { pagina++; cargar(); });

    // Al volver de "Nueva solicitud" llega ?creada=folio; se avisa una vez y se quita de la barra de direcciones
    const creada = new URLSearchParams(window.location.search).get('creada');
    if (creada && /^[A-Za-z0-9_-]+$/.test(creada)) {
        const avisoCreada = $('avisoCreada');
        avisoCreada.className = 'alert alert-success';
        avisoCreada.textContent = 'Solicitud ' + creada + ' enviada. Tu jefe de área la revisará.';
        history.replaceState(null, '', window.location.pathname);
    }

    cargar();
})();
