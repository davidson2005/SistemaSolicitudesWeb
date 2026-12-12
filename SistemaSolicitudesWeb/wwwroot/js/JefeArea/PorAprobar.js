(function () {
    // "Por aprobar": las solicitudes de su área que esperan el visto bueno del jefe, con detalle y dos acciones: aprobar o
    // rechazar con motivo. Los datos llegan de la API por /Proxy/Solicitudes (la API decide qué le toca ver y aprobar).
    // Todo texto de la API se escribe con textContent. La lógica sin DOM vive en resolucion.js.
    const raiz = document.getElementById('vistaPorAprobar');
    if (!raiz) return;

    // Una visita anterior a esta pantalla (Navegacion.js reemplaza el contenido sin recargar) no debe escribir en la nueva
    window.__porAprobarCancelar?.();

    // Los nodos se toman de esta vista una sola vez; así una respuesta tardía nunca toca los de otra
    const $ = id => raiz.querySelector('#' + id);
    const TAMANO_PAGINA = 20;

    const lista = raiz.querySelector('.JA-Lista');
    const detalle = raiz.querySelector('.JA-Detalle');
    const listaItems = $('listaPorAprobar');
    const estadoLista = $('estadoLista');
    const resumen = $('resumenPendientes');
    const aviso = $('avisoError');
    const resultado = $('avisoResultado');
    const motivo = $('motivo');
    const botonAprobar = $('btnAprobar');
    const botonRechazar = $('btnRechazar');
    const formulario = $('formRechazo');

    let solicitudes = [];      // las que se muestran: { folio, descripcion, solicitante, fecha }
    let total = 0;             // las que esperan en la API (puede pasar de las mostradas)
    let seleccionado = null;   // folio abierto en el detalle
    let peticion = null;
    let peticionDetalle = null;
    let bloqueado = false;     // cargando el detalle o enviando una acción
    let enviando = false;      // una acción (aprobar o rechazar) está en vuelo: no se cambia de solicitud hasta que responda
    window.__porAprobarCancelar = () => { peticion?.abort(); peticionDetalle?.abort(); };

    const fecha = valor => (valor ? new Date(valor).toLocaleDateString('es-MX') : '');
    const poner = (id, texto) => { $(id).textContent = texto || '—'; };

    // Ancho: lista y detalle se ven a la vez. Angosto: solo uno (data-vista), así que el otro está oculto
    const esAncho = () => lista.offsetParent !== null && detalle.offsetParent !== null;

    // Aprobar y Rechazar no usan `disabled`: un botón que se deshabilita con el foco lo pierde (cae a <body>)
    function bloquear(si) {
        bloqueado = si;
        for (const boton of [botonAprobar, botonRechazar]) {
            boton.setAttribute('aria-disabled', String(si));
            boton.classList.toggle('disabled', si);
        }
    }

    // ---- Validación del motivo: el error sale después de interactuar (:user-invalid) y aria-invalid lo sigue ----
    function sincronizar(campo) {
        const idError = campo.dataset.error;
        const invalido = campo.matches(':user-invalid');
        campo.setAttribute('aria-invalid', String(invalido));
        const ids = (campo.getAttribute('aria-describedby') || '').split(/\s+/).filter(id => id && id !== idError);
        if (invalido) ids.push(idError);
        if (ids.length) campo.setAttribute('aria-describedby', ids.join(' '));
        else campo.removeAttribute('aria-describedby');
    }
    FormularioSolicitud.exigirTexto(motivo, 'El motivo del rechazo es obligatorio.');
    motivo.setAttribute('aria-invalid', 'false');
    ['blur', 'input', 'change', 'invalid'].forEach(e => motivo.addEventListener(e, () => sincronizar(motivo)));
    motivo.addEventListener('input', () => {
        $('contador').textContent = motivo.value.length + ' de ' + motivo.maxLength + ' caracteres';
    });

    function limpiarFormulario() {
        formulario.reset();
        $('contador').textContent = '0 de ' + motivo.maxLength + ' caracteres';
        // reset() quita :user-invalid después de su evento: se vuelve a leer en el siguiente turno
        setTimeout(() => sincronizar(motivo), 0);
    }

    // ---- Lista ----
    function pintarResumen() {
        resumen.textContent = Resolucion.textoPendientes(total);
    }

    function pintarLista() {
        listaItems.replaceChildren(...solicitudes.map(s => {
            const li = document.createElement('li');
            const boton = document.createElement('button');
            boton.type = 'button';
            boton.className = 'JA-Item';
            boton.dataset.folio = s.folio;
            boton.setAttribute('aria-current', String(s.folio === seleccionado));

            const folio = document.createElement('span');
            folio.className = 'JA-Item-Folio';
            folio.textContent = s.folio;
            const texto = document.createElement('span');
            texto.className = 'JA-Item-Texto';
            texto.textContent = s.descripcion;
            const meta = document.createElement('span');
            meta.className = 'JA-Item-Meta';
            meta.textContent = [s.solicitante, fecha(s.fecha)].filter(Boolean).join(' · ');

            boton.append(folio, texto, meta);
            boton.addEventListener('click', () => { if (!enviando) seleccionar(s.folio, { enfocar: !esAncho() }); });
            li.appendChild(boton);
            return li;
        }));
        estadoLista.textContent = Resolucion.textoPendientes(0);
        estadoLista.classList.toggle('d-none', solicitudes.length > 0);
    }

    const botonDe = folio => listaItems.querySelector('button[data-folio="' + CSS.escape(folio) + '"]');

    const mostrarError = (mensaje, opciones) => AvisoError.mostrarError(aviso, mensaje, cargar, opciones);

    async function cargar() {
        peticion?.abort();
        peticion = new AbortController();
        estadoLista.textContent = 'Cargando solicitudes...';
        estadoLista.classList.remove('d-none');

        try {
            const respuesta = await apiClient.get('/Proxy/Solicitudes',
                { pagina: 1, tamanoPagina: TAMANO_PAGINA, estado: 'PorAprobar', orden: 'antiguas' },
                { signal: peticion.signal });
            if (!Array.isArray(respuesta?.datos) || !Number.isInteger(respuesta.total)) throw new Error('El servidor respondió algo inesperado. Intenta de nuevo.');

            solicitudes = respuesta.datos.map(d => ({ folio: d.folio, descripcion: d.descripcion, solicitante: d.solicitante, fecha: d.fecha }));
            total = respuesta.total;
            // El folio abierto se conserva si sigue en la lista; si no, se elige otro o se vacía el detalle
            if (!solicitudes.some(s => s.folio === seleccionado)) seleccionado = null;
            pintarResumen();
            pintarLista();
            AvisoError.ocultarError(aviso, listaItems);

            if (seleccionado) botonDe(seleccionado)?.setAttribute('aria-current', 'true');
            else if (esAncho() && solicitudes.length) seleccionar(solicitudes[0].folio, { enfocar: false });
            else vaciarDetalle();
        } catch (e) {
            if (e.name === 'AbortError') return;
            const enfocar = listaItems.contains(document.activeElement);
            solicitudes = [];
            listaItems.replaceChildren();
            estadoLista.classList.add('d-none');
            resumen.textContent = '';
            mostrarError(e.message || 'No se pudieron cargar las solicitudes.', { enfocar });
        }
    }

    // ---- Detalle ----
    function vaciarDetalle() {
        seleccionado = null;
        raiz.dataset.vista = 'lista';
        $('detalleContenido').classList.add('d-none');
        $('detalleVacio').classList.remove('d-none');
        $('detalleVacio').textContent = solicitudes.length
            ? 'Elige una solicitud de la lista para verla.'
            : 'Cuando tu personal pida un trabajo, aparecerá aquí.';
    }

    async function seleccionar(folio, { enfocar = true } = {}) {
        peticionDetalle?.abort();
        // Cada apertura tiene su propio controlador: una respuesta de una apertura anterior no escribe en la actual
        const mia = new AbortController();
        peticionDetalle = mia;
        const vigente = () => peticionDetalle === mia;

        seleccionado = folio;
        raiz.dataset.vista = 'detalle';
        listaItems.querySelectorAll('.JA-Item').forEach(b => b.setAttribute('aria-current', String(b.dataset.folio === folio)));
        $('detalleVacio').classList.add('d-none');
        $('detalleContenido').classList.remove('d-none');
        $('detFolio').textContent = folio;
        for (const id of ['detSolicitante', 'detFecha', 'detLugar', 'detDescripcion', 'detEjecucion']) poner(id, '');
        // Si lo que se oculta es el aviso de un reintento con el foco, el foco pasa al título
        AvisoError.ocultarError($('detError'), $('detTitulo'));
        $('detCargando').classList.remove('d-none');
        limpiarFormulario();
        bloquear(true);

        try {
            const d = await apiClient.get('/Proxy/Solicitudes/' + encodeURIComponent(folio), null, { signal: mia.signal });
            if (!vigente()) return;

            poner('detSolicitante', [d.solicitante, d.area].filter(Boolean).join(' · '));
            poner('detFecha', fecha(d.fecha));
            poner('detLugar', [d.edificio, d.lugarFalla].filter(Boolean).join(', '));
            poner('detDescripcion', d.descripcion);
            poner('detEjecucion', d.ejecucion);
            bloquear(false);
        } catch (e) {
            if (e.name === 'AbortError' || !vigente()) return;
            // Aprobar y Rechazar siguen bloqueados (no se resuelve lo que no se pudo ver): Reintentar es la salida
            AvisoError.mostrarError($('detError'), e.message || 'No se pudo cargar la solicitud.', () => seleccionar(folio, { enfocar: false }));
        } finally {
            if (vigente()) $('detCargando').classList.add('d-none');
        }
        // El título recibe el foco para que quien navega con teclado o lector de pantalla oiga qué se abrió (y que un Enter
        // repetido no apruebe la siguiente sin verla). Quien elige en la lista con lista y detalle a la vez no lo pide:
        // no se le quita su lugar en la lista
        if (enfocar && vigente()) $('detTitulo').focus();
    }

    $('btnVolverLista').addEventListener('click', () => {
        if (enviando) return;
        const folio = seleccionado;
        raiz.dataset.vista = 'lista';
        if (folio) botonDe(folio)?.focus();
    });

    // ---- Aprobar y rechazar ----
    function anunciar(texto) {
        resultado.className = 'alert alert-success';
        resultado.textContent = texto;
    }

    async function resolver(accion) {
        const folio = seleccionado;
        if (!folio || bloqueado) return;

        let cuerpo;
        if (accion === 'rechazar') {
            cuerpo = Resolucion.cuerpoRechazo(motivo.value);
            // Sin motivo válido no sale ninguna petición: el campo queda marcado y con el foco
            if (!cuerpo) { motivo.reportValidity(); return; }
        }

        resultado.className = '';
        resultado.textContent = '';
        AvisoError.ocultarError(aviso, detalle);
        enviando = true;
        bloquear(true);
        try {
            await apiClient.put('/Proxy/Solicitudes/' + encodeURIComponent(folio) + '/' + (accion === 'aprobar' ? 'Aprobar' : 'Rechazar'), cuerpo);
        } catch (e) {
            enviando = false;
            bloquear(false);
            // Otra persona ya la resolvió (o ya no es de este jefe): se dice y se actualiza la lista para que desaparezca
            if (Resolucion.debeRecargar(e.status)) {
                await cargar();
                if (sinFoco()) enfocarTrasResolver(solicitudes[0]?.folio ?? null);
                AvisoError.mostrarError(aviso, e.message || 'La solicitud ya no está por aprobar.');
                return;
            }
            AvisoError.mostrarError(aviso, e.message || 'No se pudo completar la acción.');
            return;
        }
        enviando = false;
        bloquear(false);

        const siguiente = Resolucion.siguienteFolio(solicitudes.map(s => s.folio), folio);
        solicitudes = solicitudes.filter(s => s.folio !== folio);
        total = Math.max(0, total - 1);
        seleccionado = null;
        pintarResumen();
        pintarLista();
        anunciar(Resolucion.textoResultado(accion, folio));

        if (solicitudes.length === 0 && total > 0) { // quedan más de las que se mostraban
            await cargar();
            if (sinFoco()) enfocarTrasResolver(solicitudes[0]?.folio ?? null);
            return;
        }
        if (siguiente && esAncho()) await seleccionar(siguiente);
        else { vaciarDetalle(); enfocarTrasResolver(siguiente); }
    }

    const sinFoco = () => !document.activeElement || document.activeElement === document.body || document.activeElement === document.documentElement;

    // Dónde queda el foco cuando lo que lo tenía (el botón de la acción) desaparece o se oculta. En teléfono el detalle queda
    // oculto con la lista a la vista: ahí el foco va al siguiente folio o, si no queda ninguno, al aviso de la lista
    function enfocarTrasResolver(siguiente) {
        const destino = siguiente ? botonDe(siguiente) : (detalle.offsetParent !== null ? $('detalleVacio') : estadoLista);
        destino?.focus();
    }

    // Un doble clic (o un Enter repetido) manda una sola petición; la acción pedida se lee en el momento de empezar
    let accionPedida = null;
    const unaVez = Resolucion.unaALaVez(() => resolver(accionPedida));
    const lanzar = accion => { accionPedida = accion; return unaVez(); };

    botonAprobar.addEventListener('click', () => lanzar('aprobar'));
    formulario.addEventListener('submit', evento => {
        evento.preventDefault();
        lanzar('rechazar');
    });

    cargar();
})();
