(function () {
    // "Terminadas": las órdenes cerradas, de la más reciente a la más antigua, con detalle. Los datos llegan de la API por /Proxy/Ordenes.
    // Todo texto de la API se escribe con textContent. Misma estructura que Historial.js del jefe de área: paginador con aria-disabled,
    // un controlador por apertura del detalle, foco devuelto al cerrar y avisos con Reintentar.
    const raiz = document.getElementById('vistaTerminadas');
    if (!raiz) return;

    // Una visita anterior a esta pantalla (Navegacion.js reemplaza el contenido sin recargar) no debe escribir en la nueva
    window.__terminadasCancelar?.();

    // Los nodos se toman de esta vista una sola vez; así una respuesta tardía nunca toca los de otra
    const $ = id => raiz.querySelector('#' + id);
    const TAMANO_PAGINA = 10;

    const tbody = $('tbodyTerminadas');
    const estadoLista = $('estadoLista');
    const paginacion = $('paginacion');
    const aviso = $('avisoError');
    const botonAnterior = $('btnAnterior');
    const botonSiguiente = $('btnSiguiente');

    let pagina = 1;
    let peticion = null;
    let peticionDetalle = null;
    window.__terminadasCancelar = () => { peticion?.abort(); peticionDetalle?.abort(); };

    const fecha = valor => (valor ? new Date(valor).toLocaleDateString('es-MX') : '');

    function celda(etiqueta, contenido) {
        const td = document.createElement('td');
        td.setAttribute('role', 'cell');
        td.dataset.etiqueta = etiqueta;
        td.textContent = contenido ?? '';
        return td;
    }

    function fila(orden) {
        const tr = document.createElement('tr');
        tr.setAttribute('role', 'row');

        const th = document.createElement('th');
        th.scope = 'row';
        th.setAttribute('role', 'rowheader');
        const boton = document.createElement('button');
        boton.type = 'button';
        boton.className = 'Sol-Folio';
        boton.textContent = '#' + orden.numControl;
        boton.setAttribute('aria-label', 'Ver detalle de la orden ' + orden.numControl);
        boton.addEventListener('click', () => abrirDetalle(orden.numControl, boton));
        th.appendChild(boton);

        tr.append(
            th,
            celda('Servicio', orden.tipoServicio),
            celda('Técnico', orden.tecnico || orden.proveedorExterno || '—'),
            celda('Cerrada', fecha(orden.fechaVerificacion)),
            celda('Mantenimiento', orden.tipoGestion)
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

        estadoLista.textContent = 'Cargando órdenes...';
        estadoLista.classList.remove('d-none');

        try {
            const respuesta = await apiClient.get('/Proxy/Ordenes',
                { pagina, tamanoPagina: TAMANO_PAGINA, estado: 'Cerrada', orden: 'recientes' },
                { signal: peticion.signal });
            if (!Array.isArray(respuesta?.datos) || !Number.isInteger(respuesta.pagina)) throw new Error('El servidor respondió algo inesperado. Intenta de nuevo.');

            // La API puede devolver otra página que la pedida (por ejemplo la última si se pasó): se sigue la suya
            pagina = respuesta.pagina;
            tbody.replaceChildren(...respuesta.datos.map(fila));
            estadoLista.textContent = 'Todavía no hay órdenes cerradas.';
            estadoLista.classList.toggle('d-none', respuesta.datos.length > 0);

            const pie = Paginacion.estado(respuesta, 'órdenes', 'orden');
            $('paginacionTexto').textContent = pie.texto;
            disponible(botonAnterior, pie.hayAnterior);
            disponible(botonSiguiente, pie.haySiguiente);
            paginacion.classList.toggle('d-none', !pie.visible);
            // Si lo que se reintentó era esta carga, el foco que estaba en "Reintentar" pasa a la tabla
            AvisoError.ocultarError(aviso, raiz.querySelector('.Sol-Tabla'));
        } catch (e) {
            if (e.name === 'AbortError') return;
            // Lo que se oculta aquí puede tener el foco (Siguiente, Anterior o una orden): se pasa a "Reintentar" para no dejarlo en <body>
            const enfocar = paginacion.contains(document.activeElement) || tbody.contains(document.activeElement);
            tbody.replaceChildren();
            paginacion.classList.add('d-none');
            estadoLista.classList.add('d-none');
            mostrarError(e.message || 'No se pudieron cargar las órdenes.', { enfocar });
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

    async function abrirDetalle(numControl, boton) {
        peticionDetalle?.abort();
        // Cada apertura tiene su propio controlador: una respuesta de una apertura anterior no escribe en la actual
        const mia = new AbortController();
        peticionDetalle = mia;
        const vigente = () => peticionDetalle === mia;
        disparador = boton;

        poner('detFolio', '#' + numControl);
        $('detCargando').classList.remove('d-none');
        // Si lo que se oculta es el aviso de un reintento con el foco, el foco pasa al título del modal
        AvisoError.ocultarError($('detError'), $('modalDetalleTitulo'));
        $('detDatos').classList.add('d-none');
        modal().show();

        try {
            const d = await apiClient.get('/Proxy/Ordenes/' + encodeURIComponent(numControl), null, { signal: mia.signal });
            if (!vigente()) return;

            poner('detServicio', [d.tipoServicio, d.tipoGestion].filter(Boolean).join(' · '));
            poner('detTrabajo', d.trabajoARealizar);
            poner('detRealizado', d.trabajoRealizado);
            poner('detTecnico', d.tecnico || d.proveedorExterno);
            poner('detSolicitante', [d.solicitante, d.area].filter(Boolean).join(' · '));
            poner('detLugar', [d.edificio, d.lugarFalla].filter(Boolean).join(', '));
            poner('detFechas', [d.fechaRealizacion ? 'Generada el ' + fecha(d.fechaRealizacion) : '', window.Avance.textoDias(d.diasEstimados) ? 'Estimado: ' + window.Avance.textoDias(d.diasEstimados) : ''].filter(Boolean).join(' · '));
            $('detDatos').classList.remove('d-none');
        } catch (e) {
            if (e.name === 'AbortError' || !vigente()) return;
            AvisoError.mostrarError($('detError'), e.message || 'No se pudo cargar la orden.', () => abrirDetalle(numControl, boton));
        } finally {
            // finally también corre cuando la petición se abortó para abrir otra: el indicador de la nueva no se toca
            if (vigente()) $('detCargando').classList.add('d-none');
        }
    }

    botonAnterior.addEventListener('click', () => { if (estaDisponible(botonAnterior)) { pagina--; cargar(); } });
    botonSiguiente.addEventListener('click', () => { if (estaDisponible(botonSiguiente)) { pagina++; cargar(); } });

    cargar();
})();
