(function () {
    // "Asignar técnico": las órdenes internas que esperan técnico (o que se pueden reasignar), con su detalle y la carga de cada
    // técnico para decidir. Los datos llegan de la API por /Proxy/Ordenes (la API decide qué se puede asignar y a quién).
    // Todo texto de la API se escribe con textContent. La lógica sin DOM vive en asignacion.js y en js/JefeArea/resolucion.js.
    const raiz = document.getElementById('vistaAsignar');
    if (!raiz) return;

    // Una visita anterior a esta pantalla (Navegacion.js reemplaza el contenido sin recargar) no debe escribir en la nueva
    window.__asignarCancelar?.();

    // Los nodos se toman de esta vista una sola vez; así una respuesta tardía nunca toca los de otra
    const $ = id => raiz.querySelector('#' + id);
    const TAMANO_PAGINA = 50; // el máximo de la API
    const MAXIMO_PAGINAS = 5; // cuántas páginas se piden para saltar las externas antes de rendirse

    const lista = raiz.querySelector('.JA-Lista');
    const detalle = raiz.querySelector('.JA-Detalle');
    const listaItems = $('listaOrdenes');
    const estadoLista = $('estadoLista');
    const resumen = $('resumenOrdenes');
    const aviso = $('avisoError');
    const avisoTecnicos = $('avisoTecnicos');
    const resultado = $('avisoResultado');
    const listaTecnicos = $('listaTecnicos');
    const botonAsignar = $('btnAsignar');
    const formulario = $('formAsignar');

    let filtro = 'PorAsignar';  // estado de las órdenes que se listan: PorAsignar o Asignada
    let ordenes = [];           // las que se muestran: { id, numero, servicio, gestion, prioridad, fecha, tecnico }
    let hayMas = false;         // la API tiene más de las que caben en la página
    let tecnicos = [];          // { tecnicoId, nombre, ordenesAbiertas }
    let tecnicosListos = false; // ya se pidió la carga una vez con éxito
    let sinTecnicos = false;
    let tecnicoActual = null;   // técnico que ya tiene la orden abierta (viene marcado)
    let seleccionado = null;    // id (número de control como texto) de la orden abierta en el detalle
    let peticion = null;
    let peticionDetalle = null;
    let peticionTecnicos = null;
    let bloqueado = false;      // cargando el detalle o enviando la asignación
    let enviando = false;       // la asignación está en vuelo: no se cambia de orden ni de filtro hasta que responda
    let recargandoPorDetalle = false; // un 404/409 del detalle ya disparó una recarga de la lista (solo una por selección)
    window.__asignarCancelar = () => { peticion?.abort(); peticionDetalle?.abort(); peticionTecnicos?.abort(); };

    const fecha = valor => (valor ? new Date(valor).toLocaleDateString('es-MX') : '');
    const poner = (id, texto) => { $(id).textContent = texto || '—'; };

    // Ancho: lista y detalle se ven a la vez. Angosto: solo uno (data-vista), así que el otro está oculto
    const esAncho = () => lista.offsetParent !== null && detalle.offsetParent !== null;

    const puedeAsignar = () => tecnicosListos && !sinTecnicos;

    // Asignar no usa `disabled`: un botón que se deshabilita con el foco lo pierde (cae a <body>)
    function bloquear(si) {
        bloqueado = si;
        const sinSalida = si || !puedeAsignar();
        botonAsignar.setAttribute('aria-disabled', String(sinSalida));
        botonAsignar.classList.toggle('disabled', sinSalida);
    }

    // ---- Técnicos: el error sale después de interactuar (:user-invalid) y aria-invalid lo sigue ----
    const radios = () => [...listaTecnicos.querySelectorAll('input[name="tecnico"]')];

    function sincronizarRadios() {
        for (const campo of radios()) {
            const idError = campo.dataset.error;
            const invalido = campo.matches(':user-invalid');
            campo.setAttribute('aria-invalid', String(invalido));
            const ids = (campo.getAttribute('aria-describedby') || '').split(/\s+/).filter(id => id && id !== idError);
            if (invalido) ids.push(idError);
            if (ids.length) campo.setAttribute('aria-describedby', ids.join(' '));
            else campo.removeAttribute('aria-describedby');
        }
    }
    listaTecnicos.addEventListener('change', sincronizarRadios);
    listaTecnicos.addEventListener('blur', sincronizarRadios, true);
    listaTecnicos.addEventListener('invalid', sincronizarRadios, true); // 'invalid' no burbujea

    function pintarTecnicos() {
        // Lo que la persona ya eligió se conserva al volver a pintar; si no eligió, viene marcado el técnico actual de la orden
        const elegido = radios().find(r => r.checked)?.value ?? (tecnicoActual != null ? String(tecnicoActual) : null);
        const ordenados = Asignacion.ordenarPorCarga(tecnicos);
        const maximo = Math.max(0, ...tecnicos.map(t => t.ordenesAbiertas));
        const conMenos = Asignacion.hayUnoConMenosCarga(tecnicos) ? new Set(Asignacion.idsConMenosCarga(tecnicos)) : new Set();
        // Volver a pintar recrea los radios: si uno tenía el foco, se le devuelve al del mismo técnico para no dejarlo en <body>
        const valorConFoco = listaTecnicos.contains(document.activeElement) ? document.activeElement.value : null;

        listaTecnicos.replaceChildren(...ordenados.map(t => {
            const li = document.createElement('li');
            const etiqueta = document.createElement('label');
            etiqueta.className = 'JO-Tecnico';

            const radio = document.createElement('input');
            radio.type = 'radio';
            radio.name = 'tecnico';
            radio.value = String(t.tecnicoId);
            radio.required = true;
            radio.dataset.error = 'errTecnico';
            radio.setAttribute('aria-invalid', 'false');
            radio.checked = elegido === radio.value;

            const nombre = document.createElement('span');
            nombre.className = 'JO-Tecnico-Nombre';
            nombre.textContent = t.nombre;
            if (conMenos.has(t.tecnicoId)) {
                const marca = document.createElement('span');
                marca.className = 'JO-Etiqueta';
                marca.textContent = 'Menos carga';
                // El espacio es de texto (no solo margen): sin él el lector de pantalla lee "TorresMenos"
                nombre.append(' ', marca);
            }

            const carga = document.createElement('span');
            carga.className = 'JO-Tecnico-Carga';
            carga.textContent = Asignacion.textoCarga(t.ordenesAbiertas);

            const barra = document.createElement('span');
            barra.className = 'JO-Barra';
            barra.setAttribute('aria-hidden', 'true');
            const relleno = document.createElement('i');
            relleno.style.inlineSize = Asignacion.porcentajeDeCarga(t.ordenesAbiertas, maximo) + '%';
            barra.appendChild(relleno);

            etiqueta.append(radio, nombre, carga, barra);
            li.appendChild(etiqueta);
            return li;
        }));

        if (valorConFoco !== null) radios().find(r => r.value === valorConFoco)?.focus();

        sinTecnicos = tecnicos.length === 0;
        $('sinTecnicos').hidden = !sinTecnicos;
        bloquear(bloqueado);
    }

    async function cargarTecnicos() {
        peticionTecnicos?.abort();
        peticionTecnicos = new AbortController();
        try {
            const respuesta = await apiClient.get('/Proxy/Ordenes/CargaTecnicos', null, { signal: peticionTecnicos.signal });
            if (!Array.isArray(respuesta)) throw new Error('El servidor respondió algo inesperado. Intenta de nuevo.');
            tecnicos = respuesta;
            tecnicosListos = true;
            AvisoError.ocultarError(avisoTecnicos, $('detTitulo'));
            pintarTecnicos();
        } catch (e) {
            if (e.name === 'AbortError') return;
            AvisoError.mostrarError(avisoTecnicos, e.message || 'No se pudo cargar a los técnicos.', cargarTecnicos);
            bloquear(bloqueado);
        }
    }

    // ---- Lista ----
    function pintarResumen() {
        resumen.textContent = Asignacion.textoOrdenes(filtro, ordenes.length) + (hayMas ? ' (se muestran las primeras ' + TAMANO_PAGINA + ')' : '');
    }

    function pintarLista() {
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
            // La urgencia va con palabras, no solo con color
            meta.textContent = [o.prioridad === 'Urgente' ? 'Urgente' : '', fecha(o.fecha), o.tecnico ? 'Técnico: ' + o.tecnico : '']
                .filter(Boolean).join(' · ');

            boton.append(folio, texto, meta);
            boton.addEventListener('click', () => { if (!enviando) seleccionar(o.id, { enfocar: !esAncho() }); });
            li.appendChild(boton);
            return li;
        }));
        estadoLista.textContent = Asignacion.textoOrdenes(filtro, 0);
        estadoLista.classList.toggle('d-none', ordenes.length > 0);
    }

    const botonDe = id => listaItems.querySelector('button[data-id="' + CSS.escape(id) + '"]');

    const mostrarError = (mensaje, opciones) => AvisoError.mostrarError(aviso, mensaje, cargar, opciones);

    async function cargar() {
        peticion?.abort();
        peticion = new AbortController();
        estadoLista.textContent = 'Cargando órdenes...';
        estadoLista.classList.remove('d-none');

        try {
            // Las externas las hace un proveedor y no llevan técnico: no se ofrecen. Si una página entera son externas la lista
            // quedaría vacía con órdenes detrás: se pide la siguiente (hasta MAXIMO_PAGINAS) hasta que haya algo que mostrar
            const visibles = [];
            let respuesta;
            let paginaApi = 0;
            do {
                paginaApi++;
                respuesta = await apiClient.get('/Proxy/Ordenes',
                    { pagina: paginaApi, tamanoPagina: TAMANO_PAGINA, estado: filtro, orden: 'antiguas' },
                    { signal: peticion.signal });
                if (!Array.isArray(respuesta?.datos) || !Number.isInteger(respuesta.total)) throw new Error('El servidor respondió algo inesperado. Intenta de nuevo.');
                visibles.push(...respuesta.datos.filter(d => !Asignacion.esExterna(d)));
            } while (visibles.length === 0 && paginaApi * TAMANO_PAGINA < respuesta.total && paginaApi < MAXIMO_PAGINAS);

            ordenes = visibles.map(d => ({
                id: String(d.numControl), numero: d.numControl, servicio: d.tipoServicio, gestion: d.tipoGestion,
                prioridad: d.prioridad, fecha: d.fechaRealizacion, tecnico: d.tecnico
            }));
            hayMas = paginaApi * TAMANO_PAGINA < respuesta.total;
            // La orden abierta se conserva si sigue en la lista; si no, se elige otra o se vacía el detalle
            if (!ordenes.some(o => o.id === seleccionado)) seleccionado = null;
            pintarResumen();
            pintarLista();
            AvisoError.ocultarError(aviso, listaItems);

            if (seleccionado) botonDe(seleccionado)?.setAttribute('aria-current', 'true');
            else if (esAncho() && ordenes.length) seleccionar(ordenes[0].id, { enfocar: false });
            else vaciarDetalle();
        } catch (e) {
            if (e.name === 'AbortError') return;
            const enfocar = listaItems.contains(document.activeElement) || detalle.contains(document.activeElement);
            ordenes = [];
            listaItems.replaceChildren();
            estadoLista.classList.add('d-none');
            resumen.textContent = '';
            // La lista quedó vacía: el detalle que estaba abierto ya no corresponde a nada y Asignar no debe quedar activo sobre él
            peticionDetalle?.abort();
            vaciarDetalle();
            mostrarError(e.message || 'No se pudieron cargar las órdenes.', { enfocar });
        }
    }

    // ---- Detalle ----
    function vaciarDetalle() {
        seleccionado = null;
        raiz.dataset.vista = 'lista';
        $('detalleContenido').classList.add('d-none');
        $('detalleVacio').classList.remove('d-none');
        $('detalleVacio').textContent = ordenes.length
            ? 'Elige una orden de la lista para verla.'
            : 'Cuando mantenimiento genere una orden para tu oficina, aparecerá aquí.';
    }

    function marcarTecnico(tecnicoId) {
        tecnicoActual = tecnicoId ?? null;
        for (const r of radios()) r.checked = tecnicoActual != null && r.value === String(tecnicoActual);
    }

    async function seleccionar(id, { enfocar = true } = {}) {
        peticionDetalle?.abort();
        // Cada apertura tiene su propio controlador: una respuesta de una apertura anterior no escribe en la actual
        const mia = new AbortController();
        peticionDetalle = mia;
        const vigente = () => peticionDetalle === mia;

        seleccionado = id;
        raiz.dataset.vista = 'detalle';
        listaItems.querySelectorAll('.JA-Item').forEach(b => b.setAttribute('aria-current', String(b.dataset.id === id)));
        $('detalleVacio').classList.add('d-none');
        $('detalleContenido').classList.remove('d-none');
        $('detFolio').textContent = '#' + id;
        for (const campo of ['detTrabajo', 'detServicio', 'detGestion', 'detPrioridad', 'detLugar', 'detSolicitante', 'detDescripcion', 'detTecnico']) poner(campo, '');
        botonAsignar.textContent = 'Asignar técnico';
        // Si lo que se oculta es el aviso de un reintento con el foco, el foco pasa al título
        AvisoError.ocultarError($('detError'), $('detTitulo'));
        $('detCargando').classList.remove('d-none');
        marcarTecnico(null);
        setTimeout(sincronizarRadios, 0); // quitar la marca borra :user-invalid después del evento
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
            poner('detTecnico', d.tecnico || 'Sin técnico');
            botonAsignar.textContent = d.tecnicoId ? 'Cambiar técnico' : 'Asignar técnico';
            marcarTecnico(d.tecnicoId);
            bloquear(false);
        } catch (e) {
            if (e.name === 'AbortError' || !vigente()) return;
            const reintentar = () => seleccionar(id, { enfocar: false });
            // La orden ya no existe o ya no se ve (otra persona la movió): se actualiza la lista para que salga, una sola vez por
            // selección (si la lista sigue mostrándola, Reintentar sería repetir el mismo 404)
            if (Resolucion.debeRecargar(e.status) && !recargandoPorDetalle) {
                recargandoPorDetalle = true;
                cargar().finally(() => {
                    recargandoPorDetalle = false;
                    AvisoError.mostrarError(aviso, e.message || 'La orden ya no está disponible.');
                    if (seleccionado === id) AvisoError.mostrarError($('detError'), e.message || 'No se pudo cargar la orden.', reintentar);
                });
                return;
            }
            // Asignar sigue bloqueado (no se asigna lo que no se pudo ver): Reintentar es la salida
            AvisoError.mostrarError($('detError'), e.message || 'No se pudo cargar la orden.', reintentar);
        } finally {
            if (vigente()) $('detCargando').classList.add('d-none');
        }
        // El título recibe el foco para que quien navega con teclado o lector de pantalla oiga qué se abrió. Quien elige en la lista
        // con lista y detalle a la vez no lo pide: no se le quita su lugar en la lista
        if (enfocar && vigente()) $('detTitulo').focus();
    }

    $('btnVolverLista').addEventListener('click', () => {
        if (enviando) return;
        const id = seleccionado;
        raiz.dataset.vista = 'lista';
        if (id) botonDe(id)?.focus();
    });

    // ---- Asignar ----
    function anunciar(texto) {
        resultado.className = 'alert alert-success';
        resultado.textContent = texto;
    }

    const sinFoco = () => !document.activeElement || document.activeElement === document.body || document.activeElement === document.documentElement;

    // Dónde queda el foco cuando lo que lo tenía (el botón de asignar) desaparece o se oculta. En teléfono el detalle queda
    // oculto con la lista a la vista: ahí el foco va a la siguiente orden o, si no queda ninguna, al aviso de la lista
    function enfocarTrasAsignar(siguiente) {
        const destino = siguiente ? botonDe(siguiente) : (detalle.offsetParent !== null ? $('detalleVacio') : estadoLista);
        destino?.focus();
    }

    async function asignar() {
        const id = seleccionado;
        if (!id || bloqueado || !puedeAsignar()) return;

        const radio = radios().find(r => r.checked);
        // Sin técnico elegido no sale ninguna petición: el campo queda marcado y con el foco
        if (!radio) { radios()[0]?.reportValidity(); return; }
        const tecnicoId = Number(radio.value);
        const nombre = tecnicos.find(t => t.tecnicoId === tecnicoId)?.nombre ?? '';

        resultado.className = '';
        resultado.textContent = '';
        AvisoError.ocultarError(aviso, detalle);
        // Solo la PUT va esperada dentro del guard y de `enviando`: lo que sigue actualiza la pantalla al instante y las cargas
        // (técnicos, detalle, lista) van sin esperar. Si una de ellas se cuelga, Asignar y la lista no quedan bloqueados
        enviando = true;
        bloquear(true);
        try {
            await apiClient.put('/Proxy/Ordenes/' + encodeURIComponent(id) + '/Tecnico', { tecnicoId });
        } catch (e) {
            enviando = false;
            bloquear(false);
            // Otra persona ya movió la orden (empezó el diagnóstico, se canceló): se dice y se actualiza todo para que se vea cómo está
            if (Resolucion.debeRecargar(e.status)) {
                refrescarTrasConflicto(id, e.message);
                return;
            }
            AvisoError.mostrarError(aviso, e.message || 'No se pudo asignar el técnico.');
            return;
        }

        anunciar(Asignacion.textoAsignada(Number(id), nombre));
        cargarTecnicos(); // la carga cambió

        if (filtro === 'Asignada') {
            // Sigue en la lista, con el técnico nuevo
            const orden = ordenes.find(o => o.id === id);
            if (orden) orden.tecnico = nombre;
            pintarLista();
            enviando = false;
            bloquear(false);
            seleccionar(id);
            return;
        }

        const siguiente = Resolucion.siguienteFolio(ordenes.map(o => o.id), id);
        ordenes = ordenes.filter(o => o.id !== id);
        seleccionado = null;
        pintarResumen();
        pintarLista();
        enviando = false;
        bloquear(false);

        if (ordenes.length === 0 && hayMas) { // quedan más de las que se mostraban
            cargar().then(() => { if (sinFoco()) enfocarTrasAsignar(ordenes[0]?.id ?? null); });
            return;
        }
        if (siguiente && esAncho()) seleccionar(siguiente);
        else { vaciarDetalle(); enfocarTrasAsignar(siguiente); }
    }

    // Tras un 404/409 se vuelve a pedir todo; si la orden sigue en la lista su detalle era el de antes del cambio ajeno, así que también
    // se vuelve a pedir. El mensaje de la API va al final porque cargar() quita los avisos de la lista al terminar bien
    function refrescarTrasConflicto(id, mensaje) {
        Promise.all([cargar(), cargarTecnicos()]).then(() => {
            if (seleccionado === id) seleccionar(id, { enfocar: false });
            if (sinFoco()) enfocarTrasAsignar(ordenes[0]?.id ?? null);
            AvisoError.mostrarError(aviso, mensaje || 'La orden ya no se puede asignar.');
        });
    }

    // Un doble clic (o un Enter repetido) manda una sola petición
    const unaVez = Resolucion.unaALaVez(() => asignar());
    formulario.addEventListener('submit', evento => {
        evento.preventDefault();
        unaVez();
    });

    // ---- Filtros ----
    raiz.querySelectorAll('.Sol-Filtro').forEach(boton => boton.addEventListener('click', () => {
        if (enviando) return;
        raiz.querySelectorAll('.Sol-Filtro').forEach(b => b.setAttribute('aria-pressed', String(b === boton)));
        filtro = boton.dataset.estado;
        seleccionado = null;
        resultado.className = '';
        resultado.textContent = '';
        cargar();
    }));

    cargarTecnicos();
    cargar();
})();
