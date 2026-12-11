(function () {
    // "Por aceptar" (jefe ejecutor): solicitudes que aprobó el jefe de área (aceptar o rechazar con motivo) y las aceptadas sin orden
    // (crear la orden en un modal). Mismo patrón que el subdirector: lista y detalle, ranura de rechazo, enfriamiento contra el doble
    // clic y `conectado`. Lee datos de ejemplo de fuenteEncargado.js. Todo texto de datos con textContent.
    const raiz = document.getElementById('vistaPorAceptar');
    if (!raiz) return;

    window.__encPorAceptarCancelar?.();
    let vigente = true;
    window.__encPorAceptarCancelar = () => { vigente = false; };

    const $ = id => raiz.querySelector('#' + id);
    const VB = window.VistoBueno;
    const E = window.Encargado;
    const fuente = FuenteEncargado.crear();
    const pausa = VB.enfriamiento(VB.ESPERA_TRAS_CAMBIO_MS);

    const lista = raiz.querySelector('.JA-Lista');
    const detalle = raiz.querySelector('.JA-Detalle');
    const items = $('listaSolicitudes');
    const estadoLista = $('estadoLista');
    const aviso = $('avisoError');
    const resultado = $('avisoResultado');
    const pestanas = [...raiz.querySelectorAll('[role="tab"]')];

    let pestana = 'porAceptar';
    let solicitudes = [];
    let seleccionada = null;   // folio abierto
    let seleccion = 0;
    let enviando = false;
    let catalogos = { tiposServicio: [], tecnicos: [] };

    const poner = (id, texto) => { $(id).textContent = texto || '—'; };
    const mostrar = (id, si) => $(id).classList.toggle('d-none', !si);
    const esAncho = () => lista.offsetParent !== null && detalle.offsetParent !== null;
    function bloquear(boton, si) {
        boton.setAttribute('aria-disabled', String(si));
        boton.classList.toggle('disabled', si);
    }
    const bloqueado = boton => boton.getAttribute('aria-disabled') === 'true';
    function opcion(valor, texto) {
        const o = document.createElement('option');
        o.value = valor;
        o.textContent = texto;
        return o;
    }
    function anunciar(texto) {
        resultado.className = 'SD-Resultado alert alert-success';
        resultado.textContent = texto;
    }
    function limpiarAnuncio() { resultado.className = 'SD-Resultado'; resultado.textContent = ''; }

    // ---- Rechazo (ranura "Rechazar / No rechazar") ----
    const pintarContador = () => { $('contador').textContent = $('motivo').value.length + ' de ' + E.MAXIMO_RECHAZO_SOLICITUD + ' caracteres'; };
    function errorMotivo(texto) {
        $('errMotivo').textContent = texto;
        if (texto) $('motivo').setAttribute('aria-invalid', 'true'); else $('motivo').removeAttribute('aria-invalid');
    }
    $('motivo').addEventListener('input', () => { pintarContador(); errorMotivo(''); });
    function abrirRechazo() {
        $('bloqueRechazo').hidden = false;
        $('btnRechazar').classList.add('Sol-Oculto');
        $('btnRechazar').setAttribute('aria-expanded', 'true');
        $('btnNoRechazar').classList.remove('Sol-Oculto');
        bloquear($('btnAceptar'), true);
        $('motivo').focus();
        pausa.marcar();
    }
    function limpiarRechazo() {
        $('formRechazo').reset();
        errorMotivo('');
        pintarContador();
        $('bloqueRechazo').hidden = true;
        $('btnNoRechazar').classList.add('Sol-Oculto');
        $('btnRechazar').classList.remove('Sol-Oculto');
        $('btnRechazar').setAttribute('aria-expanded', 'false');
        bloquear($('btnAceptar'), false);
    }
    $('btnRechazar').addEventListener('click', () => { if (!enviando && !pausa.activo() && !bloqueado($('btnRechazar'))) abrirRechazo(); });
    $('btnNoRechazar').addEventListener('click', () => {
        if (enviando || pausa.activo() || $('btnNoRechazar').classList.contains('Sol-Oculto')) return;
        limpiarRechazo();
        $('btnRechazar').focus();
        pausa.marcar();
    });

    // ---- Lista ----
    function pintarLista() {
        const porAceptar = pestana === 'porAceptar';
        $('resumenPendientes').textContent = porAceptar
            ? (solicitudes.length === 1 ? '1 solicitud por aceptar' : solicitudes.length + ' solicitudes por aceptar')
            : (solicitudes.length === 1 ? '1 solicitud sin orden' : solicitudes.length + ' solicitudes sin orden');
        estadoLista.textContent = solicitudes.length ? '' : porAceptar ? 'No hay solicitudes esperando que las aceptes.' : 'Todas las solicitudes aceptadas ya tienen orden.';
        estadoLista.classList.toggle('d-none', solicitudes.length > 0);
        items.replaceChildren(...solicitudes.map(s => {
            const li = document.createElement('li');
            const boton = document.createElement('button');
            boton.type = 'button';
            boton.className = 'JA-Item';
            boton.dataset.folio = s.folio;
            boton.setAttribute('aria-current', String(s.folio === seleccionada));
            const titulo = document.createElement('span');
            titulo.className = 'JA-Item-Folio';
            titulo.textContent = s.folio;
            const texto = document.createElement('span');
            texto.className = 'JA-Item-Texto';
            texto.textContent = s.descripcion;
            const meta = document.createElement('span');
            meta.className = 'JA-Item-Meta';
            meta.textContent = [s.area, s.ejecucion === 'Externo' ? 'Externa' : 'Interna', VB.textoFecha(s.fecha)].filter(Boolean).join(' · ');
            boton.append(titulo, texto, meta);
            boton.addEventListener('click', () => { if (!enviando) seleccionar(s.folio, { enfocar: !esAncho() }); });
            li.appendChild(boton);
            return li;
        }));
    }

    let carga = 0;
    async function cargar() {
        const mia = ++carga;
        try {
            const datos = pestana === 'porAceptar' ? await fuente.solicitudesPorAceptar() : await fuente.solicitudesSinOrden();
            if (!vigente || mia !== carga) return;
            solicitudes = datos.sort((a, b) => String(a.fecha).localeCompare(String(b.fecha)));
            pintarLista();
            AvisoError.ocultarError(aviso, items.querySelector('.JA-Item') ?? estadoLista);
        } catch (e) {
            if (!vigente || mia !== carga) return;
            AvisoError.mostrarError(aviso, e.message || 'No se pudieron cargar las solicitudes.', cargar);
        }
    }

    // ---- Detalle ----
    function vaciarDetalle(texto = 'Elige una solicitud de la lista para verla.') {
        seleccion++;
        seleccionada = null;
        limpiarRechazo();
        raiz.dataset.vista = 'lista';
        mostrar('detalleContenido', false);
        $('detalleVacio').classList.remove('d-none');
        $('detalleVacio').textContent = texto;
        for (const b of items.querySelectorAll('.JA-Item')) b.setAttribute('aria-current', 'false');
    }

    async function seleccionar(folio, { enfocar = true } = {}) {
        const mia = ++seleccion;
        seleccionada = folio;
        limpiarRechazo();
        // El aviso de la solicitud anterior se va: queda pegado arriba (Subdirector.css) y taparía la nueva
        limpiarAnuncio();
        AvisoError.ocultarError(aviso, detalle);
        for (const b of items.querySelectorAll('.JA-Item')) b.setAttribute('aria-current', String(b.dataset.folio === folio));
        raiz.dataset.vista = 'detalle';
        $('detalleVacio').classList.add('d-none');
        mostrar('detalleContenido', false);
        try {
            const s = await fuente.solicitud(folio);
            if (!vigente || mia !== seleccion) return;
            poner('detFolio', s.folio);
            poner('detSolicitante', s.solicitante);
            poner('detArea', s.area);
            poner('detLugar', [s.edificio, s.lugarFalla].filter(Boolean).join(', '));
            poner('detDescripcion', s.descripcion);
            poner('detEjecucion', s.ejecucion === 'Externo' ? 'Externa (la hace un proveedor)' : s.ejecucion === 'Interno' ? 'Interna (personal del instituto)' : '');
            poner('detFecha', VB.textoFecha(s.fecha));
            const porAceptar = pestana === 'porAceptar';
            mostrar('accionesAceptar', porAceptar);
            $('btnCrearOrden').textContent = 'Crear orden';
            mostrar('btnCrearOrden', !porAceptar);
            mostrar('detalleContenido', true);
            if (enfocar) $('detTitulo').focus();
            pausa.marcar();
        } catch (e) {
            if (!vigente || mia !== seleccion) return;
            vaciarDetalle();
            AvisoError.mostrarError(aviso, e.message || 'No se pudo abrir la solicitud.', () => seleccionar(folio), { enfocar: true });
        }
    }

    $('btnVolverLista').addEventListener('click', () => {
        if (enviando) return;
        const folio = seleccionada;
        limpiarAnuncio();
        vaciarDetalle();
        items.querySelector('.JA-Item[data-folio="' + folio + '"]')?.focus();
        pausa.marcar();
    });

    // ---- Pestañas (se eligen al activar; el motivo escrito no viaja de una a otra) ----
    function elegir(nueva) {
        if (enviando) return;
        pestana = nueva;
        for (const tab of pestanas) {
            const si = tab.dataset.pestana === pestana;
            tab.setAttribute('aria-selected', String(si));
            tab.toggleAttribute('focusgroupstart', si);
            if (si) $('panelSolicitudes').setAttribute('aria-labelledby', tab.id);
        }
        limpiarAnuncio();
        vaciarDetalle();
        solicitudes = [];
        items.replaceChildren();
        estadoLista.classList.remove('d-none');
        estadoLista.textContent = 'Cargando solicitudes...';
        cargar();
    }
    pestanas.forEach(tab => tab.addEventListener('click', () => { if (tab.getAttribute('aria-selected') !== 'true') elegir(tab.dataset.pestana); }));

    // ---- Aceptar y rechazar ----
    async function resolver(accion) {
        const folio = seleccionada;
        if (folio === null || enviando) return;
        if (accion === 'aceptar' && bloqueado($('btnAceptar'))) return;
        if (accion === 'rechazarSolicitud') {
            const falla = E.validarRechazoSolicitud($('motivo').value);
            if (falla) { errorMotivo(falla); $('motivo').focus(); return; }
        }
        limpiarAnuncio();
        enviando = true;
        bloquear($('btnAceptar'), true);
        bloquear($('btnRechazar'), true);
        try {
            if (accion === 'aceptar') await fuente.aceptar(folio);
            else await fuente.rechazarSolicitud(folio, $('motivo').value);
        } catch (e) {
            if (!vigente) return;
            enviando = false;
            bloquear($('btnAceptar'), !$('bloqueRechazo').hidden);
            bloquear($('btnRechazar'), false);
            if (e.status === 400 && accion === 'rechazarSolicitud') { errorMotivo(e.message); $('motivo').focus(); return; }
            AvisoError.mostrarError(aviso, e.message || 'No se pudo completar la acción.');
            aviso.focus();
            pausa.marcar();
            return;
        }
        if (!vigente) return;
        enviando = false;
        limpiarRechazo();
        bloquear($('btnRechazar'), false);
        anunciar(fuente.conectado
            ? (accion === 'aceptar' ? 'Solicitud ' + folio + ' aceptada. Ya puedes crear su orden.' : 'Solicitud ' + folio + ' rechazada.')
            : E.textoResultado(accion, folio, false));
        if (accion === 'aceptar') {
            // Extra: se ofrece crear la orden en ese momento (conectado, la solicitud sale de la lista pero su detalle sigue abierto)
            if (fuente.conectado) {
                mostrar('accionesAceptar', false);
                solicitudes = solicitudes.filter(s => s.folio !== folio);
                pintarLista();
            }
            $('btnCrearOrden').textContent = 'Crear la orden ahora';
            mostrar('btnCrearOrden', true);
            $('btnCrearOrden').focus();
        } else if (fuente.conectado) {
            vaciarDetalle(solicitudes.length > 1 ? 'Elige una solicitud de la lista.' : 'No quedan solicitudes por aceptar.');
            (esAncho() ? $('detalleVacio') : (items.querySelector('.JA-Item') ?? estadoLista)).focus();
            cargar();
        } else {
            $('btnRechazar').focus();
        }
        pausa.marcar();
    }
    let accionPedida = null;
    const unaVez = Resolucion.unaALaVez(() => resolver(accionPedida));
    const lanzar = accion => { accionPedida = accion; return unaVez(); };
    $('btnAceptar').addEventListener('click', () => { if (!pausa.activo()) lanzar('aceptar'); });
    $('formRechazo').addEventListener('submit', e => { e.preventDefault(); if (!pausa.activo()) lanzar('rechazarSolicitud'); });

    // ---- Crear orden (modal) ----
    const modalEl = $('modalOrden');
    const modal = () => bootstrap.Modal.getOrCreateInstance(modalEl);
    const CAMPOS = {
        tipoServicioId: ['oServicio', 'errOServicio'], trabajo: ['oTrabajo', 'errOTrabajo'], tipoGestion: ['oGestion', 'errOGestion'],
        programa: ['oPrograma', 'errOPrograma'], prioridad: ['oPrioridad', 'errOPrioridad'], ejecucion: ['oInterno', 'errOEjecucion'],
        tecnicoId: ['oTecnico', 'errOTecnico'], proveedor: ['oProveedor', 'errOProveedor'], contacto: ['oContacto', 'errOContacto']
    };
    let modalListo = false;
    let guardando = false;
    let folioOrden = null;
    const ejecucion = () => $('formOrden').querySelector('input[name="oEjecucion"]:checked')?.value ?? '';

    function limpiarErroresOrden() {
        $('errOrden').replaceChildren();
        for (const [control, mensaje] of Object.values(CAMPOS)) {
            $(control).removeAttribute('aria-invalid');
            $(control).classList.remove('is-invalid');
            $(mensaje).textContent = '';
        }
    }
    function marcarOrden(campo, mensaje) {
        const par = CAMPOS[campo];
        if (!par) {
            const caja = document.createElement('div');
            caja.className = 'alert alert-danger small mb-2';
            caja.textContent = mensaje;
            $('errOrden').replaceChildren(caja);
            $('errOrden').focus();
            return;
        }
        $(par[0]).setAttribute('aria-invalid', 'true');
        $(par[0]).classList.add('is-invalid');
        $(par[1]).textContent = mensaje;
        $(par[0]).focus();
    }
    for (const [control, mensaje] of Object.values(CAMPOS)) {
        const limpiar = () => { $(control).removeAttribute('aria-invalid'); $(control).classList.remove('is-invalid'); $(mensaje).textContent = ''; };
        $(control).addEventListener('input', limpiar);
        $(control).addEventListener('change', limpiar);
    }
    $('oTrabajo').addEventListener('input', () => { $('contadorTrabajo').textContent = $('oTrabajo').value.length + ' de ' + E.MAXIMO_TRABAJO + ' caracteres'; });

    // Programa solo con "Programada"; técnico solo en interna; proveedor solo en externa. Al cambiar, lo que no aplica se vacía
    function pintarCamposOrden() {
        const programada = $('oGestion').value === 'Programada';
        $('campoPrograma').hidden = !programada;
        if (!programada) $('oPrograma').value = '';
        const interna = ejecucion() === 'Interno';
        const externa = ejecucion() === 'Externo';
        $('campoTecnico').hidden = !interna;
        $('campoProveedor').hidden = !externa;
        if (!interna) $('oTecnico').value = '';
        if (!externa) { $('oProveedor').value = ''; $('oContacto').value = ''; }
        $('errOEjecucion').textContent = '';
        for (const radio of ['oInterno', 'oExterno']) { $(radio).removeAttribute('aria-invalid'); $(radio).classList.remove('is-invalid'); }
    }
    $('oGestion').addEventListener('change', pintarCamposOrden);
    $('formOrden').addEventListener('change', e => { if (e.target.name === 'oEjecucion') pintarCamposOrden(); });

    async function abrirOrden() {
        if (seleccionada === null || enviando) return;
        folioOrden = seleccionada;
        const sigue = () => vigente && raiz.isConnected;
        let s;
        try {
            catalogos = await fuente.catalogosOrden();
            s = solicitudes.find(x => x.folio === folioOrden) ?? await fuente.solicitud(folioOrden);
        } catch (e) {
            if (sigue()) AvisoError.mostrarError(aviso, e.message || 'No se pudieron cargar los tipos de servicio y los técnicos.', abrirOrden);
            return;
        }
        // Si ya se salió de la pantalla, no se abre un modal sobre otra (dejaría el fondo oscuro)
        if (!sigue()) return;
        $('formOrden').reset();
        limpiarErroresOrden();
        $('modalOrdenTitulo').textContent = 'Crear la orden de ' + folioOrden;
        $('ordenDescripcion').textContent = s.descripcion;
        $('oServicio').replaceChildren(opcion('', 'Elige el tipo de servicio'), ...catalogos.tiposServicio.filter(t => t.activo).map(t => opcion(t.id, t.nombre)));
        $('oGestion').replaceChildren(opcion('', 'Elige el tipo'), ...E.GESTIONES.map(g => opcion(g.valor, g.texto)));
        $('oGestion').value = 'Solicitud';
        $('oPrograma').replaceChildren(opcion('', 'Elige el programa'), ...E.PROGRAMAS.map(p => opcion(p.valor, p.texto)));
        $('oTecnico').replaceChildren(opcion('', 'Sin técnico por ahora (queda "Por asignar")'),
            ...catalogos.tecnicos.filter(t => t.activo).sort((a, b) => a.carga - b.carga).map(t => opcion(t.id, E.textoCarga(t))));
        // Se propone lo que pidió el solicitante (interna o externa)
        const propuesta = s.ejecucion === 'Externo' ? 'oExterno' : s.ejecucion === 'Interno' ? 'oInterno' : null;
        if (propuesta) $(propuesta).checked = true;
        $('contadorTrabajo').textContent = '0 de ' + E.MAXIMO_TRABAJO + ' caracteres';
        pintarCamposOrden();
        modalListo = false;
        modal().show();
    }
    $('btnCrearOrden').addEventListener('click', () => { if (!pausa.activo()) abrirOrden(); });
    modalEl.addEventListener('shown.bs.modal', () => { modalListo = true; $('oServicio').focus(); });
    modalEl.addEventListener('hide.bs.modal', e => { if (guardando) e.preventDefault(); else modalListo = false; });
    modalEl.addEventListener('hidden.bs.modal', () => {
        const destino = [$('btnCrearOrden'), $('detalleVacio'), items.querySelector('.JA-Item'), estadoLista].find(x => x?.checkVisibility());
        destino?.focus();
    });

    async function guardarOrden() {
        limpiarErroresOrden();
        const datos = {
            folio: folioOrden, tipoServicioId: $('oServicio').value ? Number($('oServicio').value) : 0, trabajo: $('oTrabajo').value,
            tipoGestion: $('oGestion').value, programa: $('oPrograma').value, prioridad: $('oPrioridad').value, ejecucion: ejecucion(),
            tecnicoId: $('oTecnico').value ? Number($('oTecnico').value) : null, proveedor: $('oProveedor').value, contacto: $('oContacto').value
        };
        const falla = E.validarOrden(datos, catalogos);
        if (falla) { marcarOrden(falla.campo, falla.mensaje); return; }
        guardando = true;
        bloquear($('btnGuardarOrden'), true);
        try {
            await fuente.crearOrden(datos);
            if (!vigente) return;
            guardando = false;
            anunciar(fuente.conectado ? 'Se creó la orden de la solicitud ' + folioOrden + '.' : E.textoResultado('crearOrden', folioOrden, false));
            modal().hide();
            if (fuente.conectado) { vaciarDetalle(solicitudes.length ? 'Elige una solicitud de la lista.' : 'No quedan solicitudes sin orden.'); cargar(); }
        } catch (e) {
            if (!vigente) return;
            marcarOrden(e.campo, e.message || 'No se pudo crear la orden.');
        } finally {
            guardando = false;
            bloquear($('btnGuardarOrden'), false);
        }
    }
    const guardarUnaVez = Resolucion.unaALaVez(guardarOrden);
    $('formOrden').addEventListener('submit', e => {
        e.preventDefault();
        if (modalListo && !bloqueado($('btnGuardarOrden'))) guardarUnaVez();
    });

    pintarContador();
    cargar();
})();
