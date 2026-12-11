(function () {
    // "Mis solicitudes": lista paginada con filtros y detalle. Los datos llegan de la API por /Proxy/Solicitudes
    // con mias=true (solo las de quien inició sesión: todos los roles usan esta pantalla, y algunos también ven las ajenas).
    // Todo texto de la API se escribe con textContent.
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
    let folioAbierto = null;   // folio del detalle abierto (el que se cancelaría)
    let enviando = false;      // hay una cancelación en curso: el modal no se cierra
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
        folio.addEventListener('click', () => abrirDetalle(solicitud.folio, folio));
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

    const mostrarError = (mensaje, opciones) => AvisoError.mostrarError(aviso, mensaje, cargar, opciones);

    // Anterior y Siguiente no usan `disabled`: un botón que se deshabilita con el foco lo pierde (cae a <body>) y quien navega con
    // teclado vuelve al inicio de la página en cada clic. Con aria-disabled sigue enfocable y el clic se ignora aquí.
    const botonAnterior = $('btnAnterior');
    const botonSiguiente = $('btnSiguiente');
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
            // mias: solo las que creó quien consulta (el jefe ejecutor y el jefe de área también ven las ajenas)
            const respuesta = await apiClient.get('/Proxy/Solicitudes',
                { pagina, tamanoPagina: TAMANO_PAGINA, estado, orden: orden.value, mias: true },
                { signal: peticion.signal });
            if (!Array.isArray(respuesta?.datos) || !Number.isInteger(respuesta.pagina)) throw new Error('El servidor respondió algo inesperado. Intenta de nuevo.');

            // La API puede devolver otra página que la pedida (por ejemplo la última si se pasó): se sigue la suya.
            // Dos clics rápidos en "Siguiente" tampoco rompen nada: la última petición manda y la API la acota
            pagina = respuesta.pagina;
            tbody.replaceChildren(...respuesta.datos.map(fila));
            estadoLista.textContent = 'Aún no tienes solicitudes' + (estado ? ' con este estado.' : '.');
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
            mostrarError(e.message || 'No se pudieron cargar tus solicitudes.', { enfocar });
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
    // Mientras sale la cancelación el modal no se cierra (Esc, la X o el fondo): el resultado se ve aquí
    modalEl.addEventListener('hide.bs.modal', e => { if (enviando) e.preventDefault(); });
    modalEl.addEventListener('hidden.bs.modal', () => {
        peticionDetalle?.abort();
        const { elemento, preventScroll } = Cancelacion.focoAlCerrar({
            disparador, aviso: $('avisoCreada'), folios: [...tbody.querySelectorAll('.Sol-Folio')],
            folio: folioAbierto, respaldo: raiz.querySelector('.Sol-Tabla')
        });
        elemento.focus({ preventScroll });
        disparador = null;
    });

    // conservarAviso: la recarga que sigue a un fallo al cancelar deja visible el mensaje de la API
    async function abrirDetalle(folio, boton, { conservarAviso = false } = {}) {
        peticionDetalle?.abort();
        // Cada apertura tiene su propio controlador: una respuesta de una apertura anterior no escribe en la actual
        const mia = new AbortController();
        peticionDetalle = mia;
        const vigente = () => peticionDetalle === mia;
        disparador = boton;
        folioAbierto = folio;

        // Tras un fallo al cancelar el pie sigue a la vista con el motivo (y el foco); el botón espera a saber el estado real
        if (!conservarAviso) {
            $('detAcciones').classList.add('d-none');
            ocultarErrorCancelar();
            mostrarConfirmacion(false);
        }

        poner('detFolio', folio);
        $('detCargando').classList.remove('d-none');
        ['detError', 'detDatos', 'detMotivo', 'detOrden'].forEach(id => $(id).classList.add('d-none'));
        modal().show();

        try {
            const d = await apiClient.get('/Proxy/Solicitudes/' + encodeURIComponent(folio), null,
                { signal: mia.signal });
            if (!vigente()) return;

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

            // El pie solo aparece si aún se puede cancelar, o para dejar a la vista el motivo de un fallo al cancelar
            // Sin nada que cancelar se oculta la ranura entera: el "No" invisible conserva su alto y dejaría un hueco bajo el error
            const cancelable = Cancelacion.sePuedeCancelar(d.estado);
            if (!cancelable) mostrarConfirmacion(false);
            $('ranuraCancelar').hidden = !cancelable;
            const hayError = $('detCancelarError').hasChildNodes();
            $('detAcciones').classList.toggle('d-none', !cancelable && !hayError);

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

    // ---- Cancelar solicitud ----
    // La confirmación reemplaza al botón en el mismo modal: "No" queda donde estaba "Cancelar solicitud"
    const botonCancelar = $('btnCancelarSolicitud');
    const botonSi = $('btnSiCancelar');
    const botonNo = $('btnNoCancelar');
    const errorCancelar = $('detCancelarError');
    const ranura = $('ranuraCancelar');
    const TEXTO_SI = botonSi.textContent;

    function mostrarConfirmacion(si) {
        $('detConfirmar').hidden = !si;
        botonSi.hidden = !si;
        // "No" y "Cancelar solicitud" comparten su ranura: se alternan con visibility para que "No" quede donde estaba el otro
        botonNo.classList.toggle('Sol-Oculto', !si);
        botonCancelar.classList.toggle('Sol-Oculto', si);
    }

    // La región role=alert siempre está en la página; el recuadro rojo se pone y se quita dentro de ella
    function mostrarErrorCancelar(texto) {
        const caja = document.createElement('div');
        caja.className = 'alert alert-danger small mb-2';
        caja.textContent = texto;
        errorCancelar.replaceChildren(caja);
    }

    function ocultarErrorCancelar() {
        errorCancelar.replaceChildren();
    }

    // aria-disabled y no `disabled`: un botón deshabilitado con el foco lo suelta a <body>
    function bloquear(si) {
        [botonCancelar, botonSi, botonNo].forEach(b => disponible(b, !si));
    }

    function terminarEnvio() {
        enviando = false;
        bloquear(false);
        botonSi.textContent = TEXTO_SI;
    }

    botonCancelar.addEventListener('click', () => {
        if (!estaDisponible(botonCancelar) || !folioAbierto) return;
        ocultarErrorCancelar();
        $('detConfirmarTexto').textContent = '¿Cancelar la solicitud ' + folioAbierto + '?';
        mostrarConfirmacion(true);
        botonNo.focus();
    });

    botonNo.addEventListener('click', () => {
        if (!estaDisponible(botonNo)) return;
        mostrarConfirmacion(false);
        botonCancelar.focus();
    });

    function alCancelar(folio) {
        terminarEnvio();
        const avisoCreada = $('avisoCreada');
        avisoCreada.className = 'alert alert-success';
        avisoCreada.textContent = Cancelacion.textoCancelada(folio);
        // La fila del folio se vuelve a dibujar: al cerrar, el foco va al aviso y no a <body>
        disparador = avisoCreada;
        modal().hide();
        cargar();
    }

    function alFallarCancelar(folio, error) {
        terminarEnvio();
        mostrarErrorCancelar(Cancelacion.mensajeDeFallo(error));
        mostrarConfirmacion(false);
        if (Cancelacion.debeRecargar(error)) {
            // 409 (alguien la aceptó), 404 (ya no existe) o tiempo vencido: se muestra su estado real sin borrar el motivo.
            // La ranura se oculta hasta que el detalle recargue y diga si aún se puede cancelar
            ranura.hidden = true;
            errorCancelar.focus();
            cargar();
            abrirDetalle(folio, disparador, { conservarAviso: true });
        } else {
            botonCancelar.focus();
        }
    }

    async function cancelar() {
        const folio = folioAbierto;
        enviando = true;
        bloquear(true);
        botonSi.textContent = Cancelacion.TEXTO_ENVIANDO;
        try {
            await Cancelacion.ejecutar({
                enviar: () => apiClient.put(Cancelacion.rutaCancelar(folio), undefined,
                    { signal: AbortSignal.timeout(Cancelacion.TIEMPO_LIMITE_MS) }),
                // Si la persona se fue a otra pantalla (Navegacion.js quitó esta vista), la respuesta no toca nada
                vigente: () => raiz.isConnected,
                alExito: () => alCancelar(folio),
                alFallo: error => alFallarCancelar(folio, error)
            });
        } finally {
            terminarEnvio();
        }
    }

    const cancelarUnaVez = Resolucion.unaALaVez(cancelar);
    botonSi.addEventListener('click', () => { if (estaDisponible(botonSi)) cancelarUnaVez(); });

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
        // Sin suponer quién la revisa: si quien la envía dirige su área, pasa directo a mantenimiento (el avance de la fila lo dice)
        avisoCreada.textContent = 'Solicitud ' + creada + ' enviada. Aquí puedes ver en qué va.';
        history.replaceState(null, '', window.location.pathname);
    }

    cargar();
})();
