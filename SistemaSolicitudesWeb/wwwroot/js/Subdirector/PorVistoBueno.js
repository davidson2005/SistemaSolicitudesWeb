(function () {
    // "Por dar visto bueno": las órdenes cuyo gasto espera al subdirector, con su detalle (solicitud, dictamen y decisiones
    // anteriores) y dos acciones: dar el visto bueno o rechazar con motivo. Por ahora lee datos de ejemplo de
    // fuenteSubdirector.js (sin conectar: decisión de David); al conectar solo cambia la fuente (busca "CONECTAR:").
    // Todo texto de datos se escribe con textContent. La lógica sin DOM vive en vistoBueno.js.
    const raiz = document.getElementById('vistaVistoBueno');
    if (!raiz) return;

    // Una visita anterior a esta pantalla (Navegacion.js reemplaza el contenido sin recargar) no debe escribir en la nueva
    window.__sdVistoBuenoCancelar?.();
    let vigente = true;
    window.__sdVistoBuenoCancelar = () => { vigente = false; };

    // Los nodos se toman de esta vista una sola vez; así una respuesta tardía nunca toca los de otra
    const $ = id => raiz.querySelector('#' + id);
    const fuente = FuenteSubdirector.crear();
    // Tras cada cambio que mueve la página, los botones de acción ignoran clics un momento (el segundo clic de un doble clic)
    const pausa = VistoBueno.enfriamiento(VistoBueno.ESPERA_TRAS_CAMBIO_MS);

    const lista = raiz.querySelector('.JA-Lista');
    const detalle = raiz.querySelector('.JA-Detalle');
    const listaItems = $('listaPendientes');
    const estadoLista = $('estadoLista');
    const resumen = $('resumenPendientes');
    const aviso = $('avisoError');
    const resultado = $('avisoResultado');
    const botonVistoBueno = $('btnVistoBueno');
    const botonRechazar = $('btnRechazar');
    const botonNoRechazar = $('btnNoRechazar');
    const bloqueRechazo = $('bloqueRechazo');
    const formulario = $('formRechazo');
    const motivo = $('motivo');

    let ordenes = [];          // las pendientes que se muestran (OrdenListaDto)
    let seleccionada = null;   // número de la orden abierta en el detalle
    let seleccion = 0;         // cuenta las selecciones: una respuesta de una selección anterior se descarta
    let enviando = false;      // una acción está en vuelo: no se cambia de orden hasta que responda

    const poner = (id, texto) => { $(id).textContent = texto || '—'; };
    const mostrar = (id, si) => $(id).classList.toggle('d-none', !si);

    // Ancho: lista y detalle se ven a la vez. Angosto: solo uno (data-vista), así que el otro está oculto
    const esAncho = () => lista.offsetParent !== null && detalle.offsetParent !== null;

    // Los botones no usan `disabled`: un botón que se deshabilita con el foco lo pierde (cae a <body>)
    function bloquearBoton(boton, si) {
        boton.setAttribute('aria-disabled', String(si));
        boton.classList.toggle('disabled', si);
    }
    const bloqueado = boton => boton.getAttribute('aria-disabled') === 'true';

    // ---- Motivo: vacío o de más de 500 da el mismo texto que la API; el error sale después de interactuar (:user-invalid) ----
    function revisarMotivo() {
        const limpio = motivo.value.trim();
        const mensaje = limpio === '' ? 'Escribe el motivo del rechazo.'
            : limpio.length > VistoBueno.MAXIMO_MOTIVO ? 'El motivo no puede pasar de ' + VistoBueno.MAXIMO_MOTIVO + ' caracteres.'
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

    const pintarContador = () => { $('contador').textContent = VistoBueno.textoContador(motivo.value); };

    revisarMotivo();
    motivo.setAttribute('aria-invalid', 'false');
    motivo.addEventListener('input', () => { revisarMotivo(); pintarContador(); });
    ['blur', 'input', 'change', 'invalid'].forEach(e => motivo.addEventListener(e, sincronizar));

    // ---- Abrir y cerrar el rechazo ("Rechazar" y "No rechazar" ocupan la misma caja) ----
    function abrirRechazo() {
        bloqueRechazo.hidden = false;
        botonRechazar.classList.add('Sol-Oculto');
        botonRechazar.setAttribute('aria-expanded', 'true');
        botonNoRechazar.classList.remove('Sol-Oculto');
        bloquearBoton(botonVistoBueno, true);
        // El foco desplaza la página hasta el cuadro de texto: "Sí, rechazar" puede quedar bajo el puntero
        motivo.focus();
        pausa.marcar();
    }

    // Cierra y limpia el motivo. Se llama también al cambiar de orden: el motivo de una no se queda en otra
    function limpiarRechazo() {
        formulario.reset();
        revisarMotivo();
        pintarContador();
        // reset() quita :user-invalid después de su evento: se vuelve a leer en el siguiente turno
        setTimeout(sincronizar, 0);
        bloqueRechazo.hidden = true;
        botonNoRechazar.classList.add('Sol-Oculto');
        botonRechazar.classList.remove('Sol-Oculto');
        botonRechazar.setAttribute('aria-expanded', 'false');
        bloquearBoton(botonVistoBueno, false);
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
        resumen.textContent = VistoBueno.textoPendientes(ordenes.length);
        estadoLista.textContent = ordenes.length ? '' : 'Cuando una orden necesite tu visto bueno, aparecerá aquí.';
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
            const quien = VistoBueno.esExterna(o) ? 'Externa · ' + o.proveedorExterno : 'Interna · ' + (o.tecnico || 'sin técnico');
            meta.textContent = quien + ' · ' + VistoBueno.textoFecha(o.fechaRealizacion);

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
            ordenes = VistoBueno.ordenarPendientes(datos);
            pintarLista();
            // El aviso se quita solo cuando la carga salió bien: mientras se reintenta, "Reintentando..." sigue a la vista y con el
            // foco. Si el foco estaba en él, pasa a la primera orden (o al texto de la lista vacía, que tiene tabindex -1)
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
        // Un detalle que todavía estuviera cargando ya no se pinta (ni desbloquea los botones de una orden que nadie eligió)
        seleccion++;
        seleccionada = null;
        limpiarRechazo();
        raiz.dataset.vista = 'lista';
        mostrar('detalleContenido', false);
        mostrar('detCargando', false);
        $('detalleVacio').classList.remove('d-none');
        $('detalleVacio').textContent = texto;
        for (const boton of listaItems.querySelectorAll('.JA-Item')) boton.setAttribute('aria-current', 'false');
    }

    function pintarFotos(n, fotos) {
        $('dicFotos').replaceChildren(...fotos.map((foto, i) => {
            const li = document.createElement('li');
            const url = fuente.urlFoto(n, Number(foto.id));
            if (url === null) {
                // Sin conectar no hay imagen: un recuadro con el número de la foto
                li.className = 'SD-FotoEjemplo';
                const icono = document.createElement('i');
                icono.className = 'bi bi-image';
                icono.setAttribute('aria-hidden', 'true');
                const texto = document.createElement('span');
                texto.textContent = 'Foto ' + (i + 1);
                li.append(icono, texto);
                return li;
            }
            // Conectado: miniatura que abre la foto completa en otra pestaña (como Tecnico\MisOrdenes.js)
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

    function pintarDecisiones(decisiones) {
        mostrar('panelDecisiones', decisiones.length > 0);
        $('listaDecisiones').replaceChildren(...decisiones.map(d => {
            const li = document.createElement('li');
            const linea = document.createElement('span');
            linea.textContent = [VistoBueno.textoPaso(d.paso), VistoBueno.textoResolucion(d.resolucion), d.usuario, VistoBueno.textoFecha(d.fecha)]
                .filter(Boolean).join(' · ');
            li.appendChild(linea);
            if (d.motivo) {
                const motivoDecision = document.createElement('span');
                motivoDecision.className = 'SD-Motivo';
                motivoDecision.textContent = d.motivo;
                li.appendChild(motivoDecision);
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

        const externa = VistoBueno.esExterna(d);
        mostrar('panelExterna', externa);
        if (externa) poner('extProveedor', d.proveedorExterno);

        // != null: al conectar, el 404 del dictamen de una externa puede llegar como null o como undefined
        mostrar('panelDictamen', dictamen != null);
        if (dictamen) {
            poner('dicTecnico', dictamen.tecnico);
            poner('dicFecha', VistoBueno.textoFecha(dictamen.fecha));
            poner('dicDescripcion', dictamen.descripcion);
            poner('dicCosto', VistoBueno.textoMoneda(dictamen.costoEstimado));
            poner('dicRefacciones', dictamen.refacciones);
            poner('dicDias', dictamen.diasEstimados != null ? dictamen.diasEstimados + (dictamen.diasEstimados === 1 ? ' día' : ' días') : '');
            pintarFotos(d.numControl, dictamen.fotos ?? []);
        }

        pintarDecisiones(autorizacion.decisiones ?? []);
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
        // Mientras carga no se ve el detalle de la orden anterior (con otra marcada en la lista) ni sirven las acciones
        mostrar('detalleContenido', false);
        mostrar('detCargando', true);
        bloquearBoton(botonVistoBueno, true);
        bloquearBoton(botonRechazar, true);

        try {
            const [d, dictamen, autorizacion] = await Promise.all([fuente.detalle(n), fuente.dictamen(n), fuente.autorizacion(n)]);
            if (!vigente || mia !== seleccion) return;
            pintarDetalle(d, dictamen, autorizacion);
            mostrar('detCargando', false);
            mostrar('detalleContenido', true);
            bloquearBoton(botonVistoBueno, false);
            bloquearBoton(botonRechazar, false);
            if (enfocar) $('detTitulo').focus();
            // En angosto el detalle reemplaza a la lista (y el foco desplaza la página): el segundo clic de un doble clic sobre
            // la orden caería en el detalle recién pintado, quizá sobre "Dar visto bueno"
            pausa.marcar();
        } catch (e) {
            if (!vigente || mia !== seleccion) return;
            // CONECTAR: un 404 aquí (otra persona ya resolvió la orden) recarga la lista una sola vez; ver pantallas-web-por-rol
            vaciarDetalle();
            AvisoError.mostrarError(aviso, e.message || 'No se pudo abrir la orden.', () => seleccionar(n), { enfocar: true });
        }
    }

    $('btnVolverLista').addEventListener('click', () => {
        // Con una acción en vuelo no se vacía el detalle: si fallara, se perdería el motivo escrito
        if (enviando) return;
        const n = seleccionada;
        limpiarAnuncio();
        vaciarDetalle();
        listaItems.querySelector('.JA-Item[data-numero="' + n + '"]')?.focus();
        pausa.marcar();
    });

    // ---- Dar visto bueno y rechazar ----
    // La región role=status lo anuncia; no recibe el foco (el lector lo diría dos veces)
    function anunciar(texto) {
        resultado.className = 'SD-Resultado alert alert-success';
        resultado.textContent = texto;
    }
    function limpiarAnuncio() { resultado.className = 'SD-Resultado'; resultado.textContent = ''; }

    async function resolver(accion) {
        const n = seleccionada;
        if (n === null || enviando) return;
        if (accion === 'vistoBueno' && bloqueado(botonVistoBueno)) return;

        if (accion === 'rechazo') {
            revisarMotivo();
            // Sin motivo válido no sale nada: el navegador marca el campo, muestra el mensaje y le da el foco
            if (!formulario.reportValidity()) { sincronizar(); return; }
        }

        limpiarAnuncio();
        AvisoError.ocultarError(aviso, detalle);
        enviando = true;
        bloquearBoton(botonVistoBueno, true);
        bloquearBoton(botonRechazar, true);
        try {
            // La respuesta no se usa: la API contesta sin cuerpo (apiClient.put devuelve null). Si salió bien o no lo dice la excepción
            if (accion === 'vistoBueno') await fuente.darVistoBueno(n);
            else await fuente.rechazar(n, motivo.value);
        } catch (e) {
            if (!vigente) return;
            enviando = false;
            bloquearBoton(botonVistoBueno, !bloqueRechazo.hidden);
            bloquearBoton(botonRechazar, false);
            // CONECTAR: con 404 o 409 (otra persona ya la movió) se muestra el mensaje y se recargan la lista y el detalle,
            // con las acciones bloqueadas hasta que el detalle recargue (reglas de pantallas-web-por-rol)
            AvisoError.mostrarError(aviso, e.message || 'No se pudo completar la acción.');
            aviso.focus();
            pausa.marcar();
            return;
        }
        if (!vigente) return;
        enviando = false;
        limpiarRechazo();
        bloquearBoton(botonRechazar, false);

        anunciar(VistoBueno.textoResultado(accion, n, fuente.conectado));
        if (fuente.conectado) {
            // Conectado: la orden sale de la lista y el detalle NO salta a otra orden (un clic de más no le da el visto bueno a otra)
            ordenes = ordenes.filter(o => o.numControl !== n);
            pintarLista();
            vaciarDetalle(VistoBueno.textoDetalleVacio(ordenes.length));
            // El botón pulsado desapareció: el foco va a lo que queda a la vista (el texto del detalle o, en angosto, la lista)
            (esAncho() ? $('detalleVacio') : (listaItems.querySelector('.JA-Item') ?? estadoLista)).focus();
            cargar();
        } else if (accion === 'rechazo') {
            // "Sí, rechazar" quedó oculto con el bloque: el foco vuelve a "Rechazar"
            botonRechazar.focus();
        }
        // Al cerrarse el motivo la página cambia de alto: "Dar visto bueno" podría quedar bajo el puntero
        pausa.marcar();
    }

    // Un doble clic (o un Enter repetido) hace una sola acción; la acción pedida se lee en el momento de empezar
    let accionPedida = null;
    const unaVez = Resolucion.unaALaVez(() => resolver(accionPedida));
    const lanzar = accion => { accionPedida = accion; return unaVez(); };

    botonVistoBueno.addEventListener('click', () => { if (!pausa.activo()) lanzar('vistoBueno'); });
    formulario.addEventListener('submit', evento => {
        evento.preventDefault();
        if (!pausa.activo()) lanzar('rechazo');
    });

    cargar();
})();
