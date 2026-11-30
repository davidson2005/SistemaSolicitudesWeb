(function () {
    // "Historial" del jefe de área: todas las solicitudes de su área (y subáreas) con filtros y detalle. Los datos llegan de la API
    // por /Proxy/Solicitudes (la API decide qué le toca ver). Todo texto de la API se escribe con textContent.
    // Sigue la misma estructura que MisSolicitudes.js (solicitante): paginador con aria-disabled, un controlador por apertura del
    // detalle, foco devuelto al cerrar y avisos con Reintentar.
    const raiz = document.getElementById('vistaHistorial');
    if (!raiz) return;

    // Una visita anterior a esta pantalla (Navegacion.js reemplaza el contenido sin recargar) no debe escribir en la nueva
    window.__historialCancelar?.();

    // Los nodos se toman de esta vista una sola vez; así una respuesta tardía nunca toca los de otra
    const $ = id => raiz.querySelector('#' + id);
    const TAMANO_PAGINA = 10;

    const tbody = $('tbodyHistorial');
    const estadoLista = $('estadoLista');
    const paginacion = $('paginacion');
    const aviso = $('avisoError');
    const orden = $('ordenSolicitudes');
    const botonAnterior = $('btnAnterior');
    const botonSiguiente = $('btnSiguiente');

    let pagina = 1;
    let estado = '';
    let peticion = null;
    let peticionDetalle = null;
    window.__historialCancelar = () => { peticion?.abort(); peticionDetalle?.abort(); };

    const fecha = valor => (valor ? new Date(valor).toLocaleDateString('es-MX') : '');

    // Para quien aprueba, "Esperando visto bueno de tu jefe de área" (el texto del solicitante) no tiene sentido: espera el suyo
    function estadoDe(estadoSolicitud, estadoOrden) {
        const avance = window.Avance.calcular(estadoSolicitud, estadoOrden);
        return estadoSolicitud === 'PorAprobar' ? { ...avance, texto: 'Esperando tu visto bueno' } : avance;
    }

    function celda(etiqueta, contenido) {
        const td = document.createElement('td');
        td.setAttribute('role', 'cell');
        td.dataset.etiqueta = etiqueta;
        if (contenido instanceof Node) td.appendChild(contenido);
        else td.textContent = contenido ?? '';
        return td;
    }

    // Barra de pasos y texto del estado; el color se repite en el texto para no depender solo de él
    function avance(solicitud) {
        const datos = estadoDe(solicitud.estado, solicitud.estadoOrden);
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
        folio.addEventListener('click', () => abrirDetalle(solicitud.folio, folio));
        th.appendChild(folio);

        tr.append(
            th,
            celda('Quién pidió', solicitud.solicitante),
            celda('Servicio', solicitud.tipoServicio),
            celda('Fecha', fecha(solicitud.fecha)),
            celda('Estado', avance(solicitud))
        );
        return tr;
    }

    const mostrarError = (mensaje, opciones) => AvisoError.mostrarError(aviso, mensaje, cargar, opciones);

    // Anterior y Siguiente no usan `disabled`: un botón que se deshabilita con el foco lo pierde (cae a <body>).
    // Con aria-disabled sigue enfocable y el clic se ignora aquí.
    function disponible(boton, hay) {
        boton.setAttribute('aria-disabled', String(!hay));
        boton.classList.toggle('disabled', !hay);
    }
    const estaDisponible = boton => boton.getAttribute('aria-disabled') !== 'true';

    async function cargar() {
        peticion?.abort();
        peticion = new AbortController();

        estadoLista.textContent = 'Cargando solicitudes...';
        estadoLista.classList.remove('d-none');

        try {
            const respuesta = await apiClient.get('/Proxy/Solicitudes',
                { pagina, tamanoPagina: TAMANO_PAGINA, estado, orden: orden.value },
                { signal: peticion.signal });
            if (!Array.isArray(respuesta?.datos) || !Number.isInteger(respuesta.pagina)) throw new Error('El servidor respondió algo inesperado. Intenta de nuevo.');

            // La API puede devolver otra página que la pedida (por ejemplo la última si se pasó): se sigue la suya
            pagina = respuesta.pagina;
            tbody.replaceChildren(...respuesta.datos.map(fila));
            estadoLista.textContent = 'No hay solicitudes' + (estado ? ' con este estado.' : ' en tu área.');
            estadoLista.classList.toggle('d-none', respuesta.datos.length > 0);

            const pie = Paginacion.estado(respuesta);
            $('paginacionTexto').textContent = pie.texto;
            disponible(botonAnterior, pie.hayAnterior);
            disponible(botonSiguiente, pie.haySiguiente);
            paginacion.classList.toggle('d-none', !pie.visible);
            // Si lo que se reintentó era esta carga, el foco que estaba en "Reintentar" pasa a la tabla
            AvisoError.ocultarError(aviso, raiz.querySelector('.Sol-Tabla'));
        } catch (e) {
            if (e.name === 'AbortError') return;
            // Lo que se oculta aquí puede tener el foco (Siguiente, Anterior o un folio): se pasa a "Reintentar" para no dejarlo en <body>
            const enfocar = paginacion.contains(document.activeElement) || tbody.contains(document.activeElement);
            tbody.replaceChildren();
            paginacion.classList.add('d-none');
            estadoLista.classList.add('d-none');
            mostrarError(e.message || 'No se pudieron cargar las solicitudes.', { enfocar });
        }
    }

    // ---- Detalle ----
    const modalEl = $('modalDetalle');
    // bootstrap.bundle se carga al final del layout: se toma al abrir, no al correr el script
    const modal = () => bootstrap.Modal.getOrCreateInstance(modalEl);
    function poner(id, texto) {
        $(id).textContent = texto || '—';
    }

    // Bootstrap solo devuelve el foco al botón que abrió el modal cuando se abre con data-bs-toggle, no con show() desde código:
    // sin esto, al cerrar el foco cae en <body> y quien navega con teclado o lector de pantalla pierde su lugar en la tabla
    let disparador = null;
    modalEl.addEventListener('hidden.bs.modal', () => {
        peticionDetalle?.abort();
        if (disparador?.isConnected) disparador.focus({ preventScroll: true });
        disparador = null;
    });

    async function abrirDetalle(folio, boton) {
        peticionDetalle?.abort();
        // Cada apertura tiene su propio controlador: una respuesta de una apertura anterior no escribe en la actual
        const mia = new AbortController();
        peticionDetalle = mia;
        const vigente = () => peticionDetalle === mia;
        disparador = boton;

        poner('detFolio', folio);
        $('detCargando').classList.remove('d-none');
        ['detError', 'detDatos', 'detMotivo', 'detOrden'].forEach(id => $(id).classList.add('d-none'));
        modal().show();

        try {
            const d = await apiClient.get('/Proxy/Solicitudes/' + encodeURIComponent(folio), null, { signal: mia.signal });
            if (!vigente()) return;

            poner('detSolicitante', d.solicitante);
            poner('detEstado', estadoDe(d.estado, d.orden?.estado ?? null).texto);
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
                poner('ordDias', window.Avance.textoDias(d.orden.diasEstimados));
                $('detOrden').classList.remove('d-none');
            }
        } catch (e) {
            if (e.name === 'AbortError' || !vigente()) return;
            $('detError').textContent = e.message || 'No se pudo cargar la solicitud.';
            $('detError').classList.remove('d-none');
        } finally {
            // finally también corre cuando la petición se abortó para abrir otra: el indicador de la nueva no se toca
            if (vigente()) $('detCargando').classList.add('d-none');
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
    botonAnterior.addEventListener('click', () => { if (estaDisponible(botonAnterior)) { pagina--; cargar(); } });
    botonSiguiente.addEventListener('click', () => { if (estaDisponible(botonSiguiente)) { pagina++; cargar(); } });

    // Al volver de "Nueva solicitud" llega ?creada=folio; se avisa una vez y se quita de la barra de direcciones
    const creada = new URLSearchParams(window.location.search).get('creada');
    if (creada && /^[A-Za-z0-9_-]+$/.test(creada)) {
        const avisoCreada = $('avisoCreada');
        avisoCreada.className = 'alert alert-success';
        avisoCreada.textContent = 'Solicitud ' + creada + ' enviada.';
        history.replaceState(null, '', window.location.pathname);
    }

    cargar();
})();
