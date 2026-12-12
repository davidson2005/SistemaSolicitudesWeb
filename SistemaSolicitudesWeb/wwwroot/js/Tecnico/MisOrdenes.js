(function () {
    // "Mis órdenes" del técnico: sus órdenes abiertas con su detalle y el panel de lo que toca hacer según el estado. Los datos llegan de
    // la API por /Proxy/Ordenes (la API solo le devuelve las suyas y decide qué puede hacer). Todo texto de la API se escribe con
    // textContent. La lógica sin DOM vive en trabajo.js y en js/JefeArea/resolucion.js; el dictamen y la ejecución, en sus paneles.
    const raiz = document.getElementById('vistaMisOrdenes');
    if (!raiz) return;

    // Una visita anterior a esta pantalla (Navegacion.js reemplaza el contenido sin recargar) no debe escribir en la nueva
    window.__misOrdenesCancelar?.();

    // Los nodos se toman de esta vista una sola vez; así una respuesta tardía nunca toca los de otra
    const $ = id => raiz.querySelector('#' + id);
    const ESTADOS_ABIERTOS = 'Asignada,EnDiagnostico,EnProceso,EnPausa,FinalizadaTecnico';
    const TAMANO_PAGINA = 50; // el máximo de la API

    const lista = raiz.querySelector('.JA-Lista');
    const detalle = raiz.querySelector('.JA-Detalle');
    const listaItems = $('listaOrdenes');
    const estadoLista = $('estadoLista');
    const resumen = $('resumenOrdenes');
    const aviso = $('avisoError');
    const resultado = $('avisoResultado');
    const PANELES = ['panelEmpezar', 'panelDictamen', 'panelDictamenLeido', 'panelAutorizacion', 'panelEjecucion', 'panelInforme', 'panelEspera'];

    let ordenes = [];           // las que se muestran: { id, numero, servicio, gestion, prioridad, fecha, estado }
    let hayMas = false;
    let seleccionado = null;    // id (número de control como texto) de la orden abierta en el detalle
    let abierta = null;         // { id, estado } de la orden abierta, ya con su detalle cargado
    let peticion = null;
    let peticionDetalle = null;
    let bloqueado = false;      // cargando el detalle o enviando una acción
    let enviando = false;       // una acción está en vuelo: no se cambia de orden hasta que responda
    let recargandoPorDetalle = false; // un 404/409 del detalle ya disparó una recarga de la lista (solo una por selección)
    const alMostrar = [];       // lo que los paneles piden que se haga cada vez que se muestra una orden
    window.__misOrdenesCancelar = () => { peticion?.abort(); peticionDetalle?.abort(); };

    const fecha = valor => (valor ? new Date(valor).toLocaleDateString('es-MX') : '');
    const poner = (id, texto) => { $(id).textContent = texto || '—'; };

    // Ancho: lista y detalle se ven a la vez. Angosto: solo uno (data-vista), así que el otro está oculto
    const esAncho = () => lista.offsetParent !== null && detalle.offsetParent !== null;

    // Los botones de acción no usan `disabled`: un botón que se deshabilita con el foco lo pierde (cae a <body>)
    function bloquear(si) {
        bloqueado = si;
        for (const boton of raiz.querySelectorAll('.TE-Accion')) {
            boton.setAttribute('aria-disabled', String(si));
            boton.classList.toggle('disabled', si);
        }
    }

    // ---- Lista ----
    function pintarLista() {
        // Al reconstruir los botones el que tenía el foco desaparece: se devuelve al equivalente
        const idConFoco = document.activeElement?.closest?.('.JA-Item')?.dataset.id;
        listaItems.replaceChildren(...ordenes.map(o => {
            const li = document.createElement('li');
            const boton = document.createElement('button');
            boton.type = 'button';
            boton.className = 'JA-Item';
            boton.dataset.id = o.id;
            boton.setAttribute('aria-current', String(o.id === seleccionado));

            const folio = document.createElement('span');
            folio.className = 'JA-Item-Folio';
            folio.textContent = 'Orden #' + o.numero;
            const texto = document.createElement('span');
            texto.className = 'JA-Item-Texto';
            texto.textContent = [o.servicio, o.gestion].filter(Boolean).join(' · ');
            const meta = document.createElement('span');
            meta.className = 'JA-Item-Meta';
            // El estado y la urgencia van con palabras, no solo con color
            meta.textContent = [Trabajo.textoEstado(o.estado), o.prioridad === 'Urgente' ? 'Urgente' : '', fecha(o.fecha)].filter(Boolean).join(' · ');

            boton.append(folio, texto, meta);
            boton.addEventListener('click', () => { if (!enviando) seleccionar(o.id, { enfocar: !esAncho() }); });
            li.appendChild(boton);
            return li;
        }));
        resumen.textContent = Trabajo.textoOrdenes(ordenes.length) + (hayMas ? ' (se muestran las primeras ' + TAMANO_PAGINA + ')' : '');
        estadoLista.textContent = Trabajo.textoOrdenes(0);
        estadoLista.classList.toggle('d-none', ordenes.length > 0);
        if (idConFoco) botonDe(idConFoco)?.focus();
    }

    const botonDe = id => listaItems.querySelector('button[data-id="' + CSS.escape(id) + '"]');

    const mostrarError = (mensaje, opciones) => AvisoError.mostrarError(aviso, mensaje, cargar, opciones);

    // Devuelve true si la lista quedó al día, false si falló (el aviso con Reintentar ya está en pantalla) y null si otra carga la sustituyó
    async function cargar() {
        peticion?.abort();
        peticion = new AbortController();
        estadoLista.textContent = 'Cargando órdenes...';
        estadoLista.classList.remove('d-none');

        try {
            const respuesta = await apiClient.get('/Proxy/Ordenes',
                { pagina: 1, tamanoPagina: TAMANO_PAGINA, estado: ESTADOS_ABIERTOS, orden: 'antiguas' },
                { signal: peticion.signal });
            if (!Array.isArray(respuesta?.datos) || !Number.isInteger(respuesta.total)) throw new Error('El servidor respondió algo inesperado. Intenta de nuevo.');

            ordenes = respuesta.datos.map(d => ({
                id: String(d.numControl), numero: d.numControl, servicio: d.tipoServicio, gestion: d.tipoGestion,
                prioridad: d.prioridad, fecha: d.fechaRealizacion, estado: d.estado
            }));
            hayMas = respuesta.total > respuesta.datos.length;
            // La orden abierta se conserva si sigue en la lista; si no, se elige otra o se vacía el detalle
            if (!ordenes.some(o => o.id === seleccionado)) seleccionado = null;
            pintarLista();
            AvisoError.ocultarError(aviso, listaItems);

            if (seleccionado) botonDe(seleccionado)?.setAttribute('aria-current', 'true');
            else if (esAncho() && ordenes.length) seleccionar(ordenes[0].id, { enfocar: false });
            else vaciarDetalle();
            return true;
        } catch (e) {
            if (e.name === 'AbortError') return null;
            const enfocar = listaItems.contains(document.activeElement) || detalle.contains(document.activeElement);
            // Lo que ya estaba en pantalla se conserva: una caída de red al recargar no debe borrar la lista ni la orden abierta.
            // Solo si no había nada que mostrar el aviso lo dice en el lugar de la lista
            if (!ordenes.length) {
                estadoLista.textContent = 'No se pudieron cargar las órdenes.';
                estadoLista.classList.remove('d-none');
                resumen.textContent = '';
            }
            mostrarError(e.message || 'No se pudieron cargar las órdenes.', { enfocar });
            return false;
        }
    }

    // ---- Detalle ----
    function ocultarPaneles() {
        for (const id of PANELES) $(id).classList.add('d-none');
    }

    function vaciarDetalle() {
        seleccionado = null;
        abierta = null;
        raiz.dataset.vista = 'lista';
        $('detCargando').textContent = '';
        $('detalleContenido').classList.add('d-none');
        $('detalleVacio').classList.remove('d-none');
        $('detalleVacio').textContent = ordenes.length
            ? 'Elige una orden de la lista para verla.'
            : 'Cuando te asignen una orden, aparecerá aquí.';
    }

    function pintarDictamen(d) {
        poner('leDescripcion', d.descripcion);
        poner('leResolucion', d.requiereCompra ? 'Necesita compra o proveedor' : 'Se repara con lo que hay');
        poner('leCosto', d.requiereCompra && d.costoEstimado != null ? '$' + Number(d.costoEstimado).toLocaleString('es-MX', { minimumFractionDigits: 2 }) : '');
        poner('leRefacciones', d.refacciones);
        poner('leDias', d.diasEstimados != null ? d.diasEstimados + (d.diasEstimados === 1 ? ' día' : ' días') : '');

        // El src se arma con números (nunca con texto de la API); cada miniatura abre la foto completa en otra pestaña
        const numero = Number(abierta.id);
        $('leFotos').replaceChildren(...d.fotos.map((foto, i) => {
            const url = '/Proxy/Ordenes/' + numero + '/Dictamen/Fotos/' + Number(foto.id);
            const li = document.createElement('li');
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

    function pintarAutorizacion(a) {
        $('textoAutorizacion').textContent = Trabajo.textoAutorizacion(a.autorizacion);
        $('listaDecisiones').replaceChildren(...(a.decisiones ?? []).map(dec => {
            const li = document.createElement('li');
            li.textContent = [dec.paso, dec.resolucion, dec.usuario].filter(Boolean).join(' · ') + (dec.motivo ? ': ' + dec.motivo : '');
            return li;
        }));
    }

    // Muestra solo los paneles que aplican al estado de la orden y avisa a los paneles que montaron un callback
    function mostrarPaneles(d, dictamen, autorizacion) {
        ocultarPaneles();
        const mostrar = id => $(id).classList.remove('d-none');
        const accion = Trabajo.accionDe(d.estado, dictamen != null);
        const conDictamen = () => { if (dictamen) { pintarDictamen(dictamen); mostrar('panelDictamenLeido'); } };

        if (accion === 'empezar') mostrar('panelEmpezar');
        else if (accion === 'dictamen') mostrar('panelDictamen');
        else if (accion === 'esperarAutorizacion') {
            conDictamen();
            if (autorizacion) { pintarAutorizacion(autorizacion); mostrar('panelAutorizacion'); }
            $('textoEspera').textContent = 'Tu dictamen ya está enviado. Cuando se resuelva el gasto, la orden pasa a "En proceso".';
            mostrar('panelEspera');
        } else if (accion === 'ejecutar' || accion === 'reanudar') {
            conDictamen();
            mostrar('panelEjecucion');
        } else if (accion === 'esperarCierre') {
            conDictamen();
            poner('leTrabajoRealizado', d.trabajoRealizado);
            mostrar('panelInforme');
            $('textoEspera').textContent = 'Terminaste este trabajo. El jefe ejecutor lo cierra.';
            mostrar('panelEspera');
        }
        for (const f of alMostrar) f(abierta);
    }

    // Un lugar visible para el foco cuando no queda orden abierta: la primera de la lista o, sin lista, su texto de estado
    function enfocarAlgo() {
        (listaItems.querySelector('button') ?? (estadoLista.classList.contains('d-none') ? $('detalleVacio') : estadoLista)).focus();
    }

    async function seleccionar(id, { enfocar = true } = {}) {
        peticionDetalle?.abort();
        // Cada apertura tiene su propio controlador: una respuesta de una apertura anterior no escribe en la actual
        const mia = new AbortController();
        peticionDetalle = mia;
        const vigente = () => peticionDetalle === mia;

        seleccionado = id;
        abierta = null;
        raiz.dataset.vista = 'detalle';
        listaItems.querySelectorAll('.JA-Item').forEach(b => b.setAttribute('aria-current', String(b.dataset.id === id)));
        $('detalleVacio').classList.add('d-none');
        $('detalleContenido').classList.remove('d-none');
        $('detFolio').textContent = '#' + id;
        $('detEstado').textContent = '';
        for (const campo of ['detTrabajo', 'detServicio', 'detGestion', 'detPrioridad', 'detLugar', 'detSolicitante', 'detDescripcion']) poner(campo, '');
        ocultarPaneles();
        // Si lo que se oculta es el aviso de un reintento con el foco, el foco pasa al título
        AvisoError.ocultarError($('detError'), $('detTitulo'));
        $('detCargando').textContent = 'Cargando la orden...'; // región viva que ya estaba en la página: los lectores anuncian el cambio
        bloquear(true);

        try {
            const d = await apiClient.get('/Proxy/Ordenes/' + encodeURIComponent(id), null, { signal: mia.signal });
            if (!vigente()) return;

            poner('detTrabajo', d.trabajoARealizar);
            poner('detServicio', d.tipoServicio);
            poner('detGestion', [d.tipoGestion, d.programa].filter(Boolean).join(' · '));
            poner('detPrioridad', d.prioridad);
            poner('detLugar', [d.edificio, d.lugarFalla].filter(Boolean).join(', '));
            poner('detSolicitante', [d.solicitante, d.area].filter(Boolean).join(' · '));
            poner('detDescripcion', d.descripcionSolicitud);
            $('detEstado').textContent = Trabajo.textoEstado(d.estado);

            // El dictamen (404 = todavía no hay) decide qué panel toca en diagnóstico; la autorización solo importa mientras se espera
            let dictamen = null;
            try {
                dictamen = await apiClient.get('/Proxy/Ordenes/' + encodeURIComponent(id) + '/Dictamen', null, { signal: mia.signal });
            } catch (e) {
                if (e.name === 'AbortError' || e.status !== 404) throw e;
            }
            if (!vigente()) return;
            let autorizacion = null;
            if (dictamen && d.estado === 'EnDiagnostico')
                autorizacion = await apiClient.get('/Proxy/Ordenes/' + encodeURIComponent(id) + '/Autorizacion', null, { signal: mia.signal });
            if (!vigente()) return;

            abierta = { id, estado: d.estado };
            mostrarPaneles(d, dictamen, autorizacion);
            bloquear(false);
        } catch (e) {
            if (e.name === 'AbortError' || !vigente()) return;
            const reintentar = () => seleccionar(id, { enfocar: false });
            // La orden ya no existe o ya no se ve (otra persona la movió): se actualiza la lista para que salga, una sola vez por
            // selección (si la lista sigue mostrándola, Reintentar sería repetir el mismo 404)
            if (Resolucion.debeRecargar(e.status) && !recargandoPorDetalle) {
                recargandoPorDetalle = true;
                cargar().then(ok => {
                    recargandoPorDetalle = false;
                    // Si la recarga falló, su aviso con Reintentar ya está en pantalla y este mensaje no debe taparlo
                    if (ok !== false) AvisoError.mostrarError(aviso, e.message || 'La orden ya no está disponible.');
                    if (seleccionado === id) {
                        AvisoError.mostrarError($('detError'), e.message || 'No se pudo cargar la orden.', reintentar);
                        if (enfocar) $('detTitulo').focus();
                    } else if (enfocar) enfocarAlgo();
                });
                return;
            }
            // Las acciones siguen bloqueadas (no se actúa sobre lo que no se pudo ver): Reintentar es la salida
            AvisoError.mostrarError($('detError'), e.message || 'No se pudo cargar la orden.', reintentar);
        } finally {
            if (vigente()) $('detCargando').textContent = '';
        }
        // El título recibe el foco para que quien navega con teclado o lector de pantalla oiga qué se abrió (y que un Enter repetido no
        // dispare la siguiente acción sin verla). Quien elige en la lista con lista y detalle a la vez no lo pide: no se le quita su lugar
        if (enfocar && vigente()) $('detTitulo').focus();
    }

    $('btnVolverLista').addEventListener('click', () => {
        if (enviando) return;
        const id = seleccionado;
        raiz.dataset.vista = 'lista';
        if (id) botonDe(id)?.focus();
    });

    // ---- Acciones: el contexto que usan los paneles ----
    function anunciar(texto) {
        resultado.className = 'alert alert-success';
        resultado.textContent = texto;
    }

    const sinFoco = () => !document.activeElement || document.activeElement === document.body || document.activeElement === document.documentElement;

    // Tras un 404/409 se vuelve a pedir todo; si la orden sigue abierta su detalle era el de antes del cambio ajeno, así que también se
    // vuelve a pedir. El mensaje de la API va al final porque cargar() quita los avisos de la lista al terminar bien
    function manejarError(id, e) {
        if (!Resolucion.debeRecargar(e.status)) {
            // El formulario conserva lo escrito: el aviso está arriba de la página, así que recibe el foco para que se vea y se lea
            bloquear(false);
            AvisoError.mostrarError(aviso, e.message || 'No se pudo completar la acción.');
            aviso.focus(); // sin botón Reintentar AvisoError no mueve el foco: el aviso lo recibe (tabindex -1)
            return;
        }
        // Las acciones siguen bloqueadas mientras se recarga: el estado en pantalla es el de antes del cambio ajeno.
        // El foco se mide ahora: al recargar se ocultan los paneles y el navegador lo suelta a <body> sin avisar
        const teniaFoco = detalle.contains(document.activeElement) || sinFoco();
        cargar().then(ok => {
            if (seleccionado === id) seleccionar(id, { enfocar: teniaFoco });
            else if (teniaFoco) enfocarAlgo();
            // Si la recarga falló, su aviso con Reintentar ya está en pantalla y este mensaje no debe taparlo
            if (ok !== false) AvisoError.mostrarError(aviso, e.message || 'La orden cambió. Revisa cómo quedó.');
        });
    }

    // Solo la petición va esperada dentro del guard y de `enviando`: al terminar bien se anuncia y se recarga sin esperar, para que una
    // recarga colgada no deje las acciones muertas
    let pendiente = null;
    async function ejecutar({ accion, textoExito }) {
        const id = seleccionado;
        resultado.className = '';
        resultado.textContent = '';
        AvisoError.ocultarError(aviso, detalle);
        enviando = true;
        bloquear(true);
        try {
            await accion();
        } catch (e) {
            enviando = false;
            manejarError(id, e); // desbloquea solo si no hay nada que recargar
            return false;
        }
        enviando = false;
        anunciar(textoExito);
        seleccionar(id); // el estado cambió: detalle y panel nuevos (y el foco al título)
        cargar();        // y la lista con el estado nuevo
        return true;
    }
    const unaVez = Resolucion.unaALaVez(() => ejecutar(pendiente));

    const ctx = {
        raiz,
        $,
        orden: () => abierta,
        // accion(): función que devuelve la promesa de la petición. Devuelve true si salió bien y false si falló o ya había otra en curso
        enviar(accion, textoExito) {
            if (bloqueado || enviando || !abierta) return Promise.resolve(false);
            pendiente = { accion, textoExito };
            return unaVez().then(r => r ?? false);
        },
        error: (mensaje, status) => manejarError(seleccionado, { message: mensaje, status }),
        alMostrar: funcion => { alMostrar.push(funcion); }
    };

    // ---- Empezar el diagnóstico ----
    $('btnEmpezar').addEventListener('click', () => {
        const orden = ctx.orden();
        if (!orden) return;
        ctx.enviar(() => apiClient.put('/Proxy/Ordenes/' + encodeURIComponent(orden.id) + '/Diagnostico'), 'Diagnóstico iniciado en la orden ' + orden.id + '.');
    });

    window.PanelDictamen?.montar(ctx);
    window.PanelEjecucion?.montar(ctx);

    cargar();
})();
