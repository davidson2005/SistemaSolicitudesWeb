(function () {
    // "Por autorizar" (Finanzas): las órdenes cuyo gasto ya tiene el visto bueno del subdirector, con su detalle (solicitud,
    // dictamen y decisiones anteriores) y dos acciones: autorizar con partida, monto y cotización, o rechazar con motivo.
    // Mismo patrón que Subdirector\PorVistoBueno.js (enfriamiento contra el doble clic, ranura de rechazo, `conectado`).
    // Lee datos de ejemplo de fuenteFinanzas.js (sin conectar: decisión de David); al conectar solo cambia la fuente.
    // Todo texto de datos se escribe con textContent. La cotización no se lee ni se guarda aquí: solo su nombre, tipo y tamaño.
    const raiz = document.getElementById('vistaPorAutorizar');
    if (!raiz) return;

    window.__finPorAutorizarCancelar?.();
    let vigente = true;
    window.__finPorAutorizarCancelar = () => { vigente = false; };

    const $ = id => raiz.querySelector('#' + id);
    const VB = window.VistoBueno;
    const AG = window.AutorizacionGasto;
    const fuente = FuenteFinanzas.crear();
    const pausa = VB.enfriamiento(VB.ESPERA_TRAS_CAMBIO_MS);

    const lista = raiz.querySelector('.JA-Lista');
    const detalle = raiz.querySelector('.JA-Detalle');
    const listaItems = $('listaPendientes');
    const estadoLista = $('estadoLista');
    const resumen = $('resumenPendientes');
    const aviso = $('avisoError');
    const resultado = $('avisoResultado');
    const botonAutorizar = $('btnAutorizar');
    const botonRechazar = $('btnRechazar');
    const botonNoRechazar = $('btnNoRechazar');
    const bloqueRechazo = $('bloqueRechazo');
    const formAutorizar = $('formAutorizar');
    const formulario = $('formRechazo');
    const motivo = $('motivo');

    let ordenes = [];
    let seleccionada = null;
    let costoEstimado = null;   // el del dictamen de la orden abierta (null si es externa)
    let seleccion = 0;
    let enviando = false;

    const poner = (id, texto) => { $(id).textContent = texto || '—'; };
    const mostrar = (id, si) => $(id).classList.toggle('d-none', !si);
    const esAncho = () => lista.offsetParent !== null && detalle.offsetParent !== null;

    function bloquearBoton(boton, si) {
        boton.setAttribute('aria-disabled', String(si));
        boton.classList.toggle('disabled', si);
    }
    const bloqueado = boton => boton.getAttribute('aria-disabled') === 'true';

    // ---- Formulario de autorización ----
    const CAMPOS = {
        partida: ['aPartida', 'errAPartida'], monto: ['aMonto', 'errAMonto'],
        motivo: ['aMotivo', 'errAMotivo'], cotizacion: ['aCotizacion', 'errACotizacion']
    };
    function limpiarErrores() {
        $('errAutorizar').replaceChildren();
        for (const [control, mensaje] of Object.values(CAMPOS)) {
            $(control).removeAttribute('aria-invalid');
            $(control).classList.remove('is-invalid');
            $(mensaje).textContent = '';
        }
    }
    function marcar(campo, mensaje) {
        const par = CAMPOS[campo];
        if (!par) {
            const caja = document.createElement('div');
            caja.className = 'alert alert-danger small mb-0';
            caja.textContent = mensaje;
            $('errAutorizar').replaceChildren(caja);
            $('errAutorizar').focus();
            return;
        }
        $(par[0]).setAttribute('aria-invalid', 'true');
        $(par[0]).classList.add('is-invalid');
        $(par[1]).textContent = mensaje;
        $(par[0]).focus();
    }
    for (const [campo, [control, mensaje]] of Object.entries(CAMPOS)) {
        const limpiar = () => { $(control).removeAttribute('aria-invalid'); $(control).classList.remove('is-invalid'); $(mensaje).textContent = ''; };
        $(control).addEventListener('input', limpiar);
        $(control).addEventListener('change', limpiar);
        if (campo === 'monto') $(control).addEventListener('input', pintarMonto);
    }

    // El motivo del cambio aparece solo si el monto es distinto al costo estimado; la diferencia se dice al escribir
    function pintarMonto() {
        const necesita = AG.necesitaMotivo(costoEstimado, $('aMonto').value);
        $('campoMotivo').hidden = !necesita;
        $('aDiferencia').textContent = AG.textoDiferencia(costoEstimado, $('aMonto').value);
    }

    // Vacía el formulario: al cambiar de orden y tras una acción (la cotización elegida no se queda en el navegador)
    function limpiarAutorizacion() {
        formAutorizar.reset();
        limpiarErrores();
        $('aMonto').value = costoEstimado != null ? costoEstimado.toFixed(2) : '';
        pintarMonto();
    }

    // ---- Motivo del rechazo (igual que el subdirector) ----
    function revisarMotivo() {
        const limpio = motivo.value.trim();
        const mensaje = limpio === '' ? 'Escribe el motivo del rechazo.'
            : limpio.length > VB.MAXIMO_MOTIVO ? 'El motivo no puede pasar de ' + VB.MAXIMO_MOTIVO + ' caracteres.'
            : '';
        motivo.setCustomValidity(mensaje);
        if (mensaje) $('errMotivoTexto').textContent = mensaje;
    }
    function sincronizar() {
        const idError = motivo.dataset.error;
        const invalido = motivo.matches(':user-invalid');
        motivo.setAttribute('aria-invalid', String(invalido));
        const ids = (motivo.getAttribute('aria-describedby') || '').split(/\s+/).filter(id => id && id !== idError);
        if (invalido) ids.push(idError);
        motivo.setAttribute('aria-describedby', ids.join(' '));
    }
    const pintarContador = () => { $('contador').textContent = VB.textoContador(motivo.value); };
    revisarMotivo();
    motivo.setAttribute('aria-invalid', 'false');
    motivo.addEventListener('input', () => { revisarMotivo(); pintarContador(); });
    ['blur', 'input', 'change', 'invalid'].forEach(e => motivo.addEventListener(e, sincronizar));

    function abrirRechazo() {
        bloqueRechazo.hidden = false;
        botonRechazar.classList.add('Sol-Oculto');
        botonRechazar.setAttribute('aria-expanded', 'true');
        botonNoRechazar.classList.remove('Sol-Oculto');
        bloquearBoton(botonAutorizar, true);
        motivo.focus();
        pausa.marcar();
    }
    function limpiarRechazo() {
        formulario.reset();
        revisarMotivo();
        pintarContador();
        setTimeout(sincronizar, 0);
        bloqueRechazo.hidden = true;
        botonNoRechazar.classList.add('Sol-Oculto');
        botonRechazar.classList.remove('Sol-Oculto');
        botonRechazar.setAttribute('aria-expanded', 'false');
        bloquearBoton(botonAutorizar, false);
    }
    botonRechazar.addEventListener('click', () => {
        if (!enviando && !pausa.activo() && !bloqueado(botonRechazar)) abrirRechazo();
    });
    botonNoRechazar.addEventListener('click', () => {
        if (enviando || pausa.activo() || botonNoRechazar.classList.contains('Sol-Oculto')) return;
        limpiarRechazo();
        botonRechazar.focus();
        pausa.marcar();
    });

    // ---- Lista ----
    function pintarLista() {
        resumen.textContent = AG.textoPendientes(ordenes.length);
        estadoLista.textContent = ordenes.length ? '' : 'Cuando un gasto tenga el visto bueno del subdirector, aparecerá aquí.';
        estadoLista.classList.toggle('d-none', ordenes.length > 0);
        listaItems.replaceChildren(...ordenes.map(o => {
            const li = document.createElement('li');
            const boton = document.createElement('button');
            boton.type = 'button';
            boton.className = 'JA-Item';
            boton.dataset.numero = String(o.numControl);
            boton.setAttribute('aria-current', String(o.numControl === seleccionada));
            const titulo = document.createElement('span');
            titulo.className = 'JA-Item-Folio';
            titulo.textContent = 'Orden ' + o.numControl;
            if (o.prioridad === 'Urgente') {
                const urgente = document.createElement('span');
                urgente.className = 'SD-Urgente';
                urgente.textContent = 'Urgente';
                titulo.append(' ', urgente);
            }
            const servicio = document.createElement('span');
            servicio.className = 'JA-Item-Texto';
            servicio.textContent = o.tipoServicio;
            const meta = document.createElement('span');
            meta.className = 'JA-Item-Meta';
            const quien = VB.esExterna(o) ? 'Externa · ' + o.proveedorExterno : 'Interna · ' + (o.tecnico || 'sin técnico');
            meta.textContent = quien + ' · ' + VB.textoFecha(o.fechaRealizacion);
            boton.append(titulo, servicio, meta);
            boton.addEventListener('click', () => { if (!enviando) seleccionar(o.numControl, { enfocar: !esAncho() }); });
            li.appendChild(boton);
            return li;
        }));
    }

    async function cargar() {
        try {
            const datos = await fuente.pendientes();
            if (!vigente) return;
            ordenes = VB.ordenarPendientes(datos);
            pintarLista();
            AvisoError.ocultarError(aviso, listaItems.querySelector('.JA-Item') ?? estadoLista);
        } catch (e) {
            if (!vigente) return;
            resumen.textContent = '';
            estadoLista.textContent = '';
            AvisoError.mostrarError(aviso, e.message || 'No se pudieron cargar las órdenes.', cargar);
        }
    }

    // ---- Detalle ----
    function vaciarDetalle(texto = 'Elige una orden de la lista para verla.') {
        seleccion++;
        seleccionada = null;
        costoEstimado = null;
        limpiarRechazo();
        limpiarAutorizacion();
        raiz.dataset.vista = 'lista';
        mostrar('detalleContenido', false);
        mostrar('detCargando', false);
        $('detalleVacio').classList.remove('d-none');
        $('detalleVacio').textContent = texto;
        for (const boton of listaItems.querySelectorAll('.JA-Item')) boton.setAttribute('aria-current', 'false');
    }

    function pintarDecisiones(decisiones) {
        mostrar('panelDecisiones', decisiones.length > 0);
        $('listaDecisiones').replaceChildren(...decisiones.map(d => {
            const li = document.createElement('li');
            const linea = document.createElement('span');
            linea.textContent = [VB.textoPaso(d.paso), VB.textoResolucion(d.resolucion), d.usuario, VB.textoFecha(d.fecha)].filter(Boolean).join(' · ');
            li.appendChild(linea);
            if (d.motivo) {
                const texto = document.createElement('span');
                texto.className = 'SD-Motivo';
                texto.textContent = d.motivo;
                li.appendChild(texto);
            }
            return li;
        }));
    }

    function pintarDetalle(d, dictamen, autorizacion) {
        poner('detNumero', String(d.numControl));
        mostrar('detUrgente', d.prioridad === 'Urgente');
        poner('detFolio', d.folioSolicitud);
        poner('detSolicitante', d.solicitante);
        poner('detArea', d.area);
        poner('detLugar', [d.edificio, d.lugarFalla].filter(Boolean).join(', '));
        poner('detDescripcion', d.descripcionSolicitud);
        poner('detServicio', d.tipoServicio);
        poner('detTrabajo', d.trabajoARealizar);
        const externa = VB.esExterna(d);
        mostrar('panelExterna', externa);
        if (externa) poner('extProveedor', d.proveedorExterno);
        mostrar('panelDictamen', dictamen != null);
        if (dictamen) {
            poner('dicTecnico', dictamen.tecnico);
            poner('dicFecha', VB.textoFecha(dictamen.fecha));
            poner('dicDescripcion', dictamen.descripcion);
            poner('dicCosto', VB.textoMoneda(dictamen.costoEstimado));
            poner('dicRefacciones', dictamen.refacciones);
        }
        pintarDecisiones(autorizacion.decisiones ?? []);
        // El costo estimado que cuenta es el de la autorización (el mismo que compara la API)
        costoEstimado = autorizacion.costoEstimado ?? null;
        limpiarAutorizacion();
    }

    async function seleccionar(n, { enfocar = true } = {}) {
        const mia = ++seleccion;
        seleccionada = n;
        limpiarRechazo();
        // El aviso de la orden anterior se va: queda pegado arriba (Subdirector.css) y taparía la orden nueva
        limpiarAnuncio();
        AvisoError.ocultarError(aviso, detalle);
        for (const boton of listaItems.querySelectorAll('.JA-Item')) boton.setAttribute('aria-current', String(boton.dataset.numero === String(n)));
        raiz.dataset.vista = 'detalle';
        $('detalleVacio').classList.add('d-none');
        mostrar('detalleContenido', false);
        mostrar('detCargando', true);
        bloquearBoton(botonAutorizar, true);
        bloquearBoton(botonRechazar, true);
        try {
            const [d, dictamen, autorizacion] = await Promise.all([fuente.detalle(n), fuente.dictamen(n), fuente.autorizacion(n)]);
            if (!vigente || mia !== seleccion) return;
            pintarDetalle(d, dictamen, autorizacion);
            mostrar('detCargando', false);
            mostrar('detalleContenido', true);
            bloquearBoton(botonAutorizar, false);
            bloquearBoton(botonRechazar, false);
            if (enfocar) $('detTitulo').focus();
            pausa.marcar();
        } catch (e) {
            if (!vigente || mia !== seleccion) return;
            vaciarDetalle();
            AvisoError.mostrarError(aviso, e.message || 'No se pudo abrir la orden.', () => seleccionar(n), { enfocar: true });
        }
    }

    $('btnVolverLista').addEventListener('click', () => {
        if (enviando) return;
        const n = seleccionada;
        limpiarAnuncio();
        vaciarDetalle();
        listaItems.querySelector('.JA-Item[data-numero="' + n + '"]')?.focus();
        pausa.marcar();
    });

    // ---- Autorizar y rechazar ----
    function anunciar(texto) {
        resultado.className = 'SD-Resultado alert alert-success';
        resultado.textContent = texto;
    }
    function limpiarAnuncio() { resultado.className = 'SD-Resultado'; resultado.textContent = ''; }

    function leerAutorizacion() {
        const archivo = $('aCotizacion').files?.[0] ?? null;
        return {
            datos: { partida: $('aPartida').value, monto: $('aMonto').value, motivo: $('campoMotivo').hidden ? '' : $('aMotivo').value },
            archivo
        };
    }

    async function resolver(accion) {
        const n = seleccionada;
        if (n === null || enviando) return;
        let pedido = null;
        if (accion === 'autorizar') {
            if (bloqueado(botonAutorizar)) return;
            limpiarErrores();
            pedido = leerAutorizacion();
            // Lo mismo que respondería la API, en su orden, sin mandar nada
            const falla = AG.validarAutorizacion({ ...pedido.datos, archivo: pedido.archivo }, { costoEstimado });
            if (falla) { marcar(falla.campo, falla.mensaje); pausa.marcar(); return; }
        } else {
            revisarMotivo();
            if (!formulario.reportValidity()) { sincronizar(); return; }
        }

        limpiarAnuncio();
        AvisoError.ocultarError(aviso, detalle);
        enviando = true;
        bloquearBoton(botonAutorizar, true);
        bloquearBoton(botonRechazar, true);
        try {
            if (accion === 'autorizar') await fuente.autorizar(n, pedido.datos, pedido.archivo);
            else await fuente.rechazar(n, motivo.value);
        } catch (e) {
            if (!vigente) return;
            enviando = false;
            bloquearBoton(botonAutorizar, !bloqueRechazo.hidden);
            bloquearBoton(botonRechazar, false);
            if (accion === 'autorizar' && e.status === 400) { marcar(e.campo, e.message); pausa.marcar(); return; }
            // CONECTAR: con 404 o 409 (otra persona ya la movió) se recargan la lista y el detalle (reglas de pantallas-web-por-rol)
            AvisoError.mostrarError(aviso, e.message || 'No se pudo completar la acción.');
            aviso.focus();
            pausa.marcar();
            return;
        }
        if (!vigente) return;
        enviando = false;
        limpiarRechazo();
        limpiarAutorizacion();
        bloquearBoton(botonRechazar, false);

        anunciar(AG.textoResultado(accion, n, fuente.conectado));
        if (fuente.conectado) {
            ordenes = ordenes.filter(o => o.numControl !== n);
            pintarLista();
            vaciarDetalle(ordenes.length ? 'Elige una orden de la lista.' : 'No quedan gastos esperando tu autorización.');
            (esAncho() ? $('detalleVacio') : (listaItems.querySelector('.JA-Item') ?? estadoLista)).focus();
            cargar();
        } else if (accion === 'rechazo') {
            botonRechazar.focus();
        } else {
            botonAutorizar.focus();
        }
        pausa.marcar();
    }

    let accionPedida = null;
    const unaVez = Resolucion.unaALaVez(() => resolver(accionPedida));
    const lanzar = accion => { accionPedida = accion; return unaVez(); };

    formAutorizar.addEventListener('submit', evento => {
        evento.preventDefault();
        if (!pausa.activo()) lanzar('autorizar');
    });
    formulario.addEventListener('submit', evento => {
        evento.preventDefault();
        if (!pausa.activo()) lanzar('rechazo');
    });

    cargar();
})();
