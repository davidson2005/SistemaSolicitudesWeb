(function () {
    // "Préstamos" (jefe ejecutor): pedidas (entregar o rechazar), prestadas (recibir o reportar pérdida) y perdidas (cobrar).
    // Una tabla por pestaña; las acciones con texto van en un modal (motivo, observaciones, condición, cuánto se cobraría).
    // Datos de ejemplo de fuenteEncargado.js: sin conectar nada cambia y se dice "Pendiente de conectar". Todo texto con textContent.
    const raiz = document.getElementById('vistaPrestamos');
    if (!raiz) return;

    window.__encPrestamosCancelar?.();
    let vigente = true;
    window.__encPrestamosCancelar = () => { vigente = false; };
    const sigue = () => vigente && raiz.isConnected;

    const $ = id => raiz.querySelector('#' + id);
    const VB = window.VistoBueno;
    const E = window.Encargado;
    const fuente = FuenteEncargado.crear();
    const pausa = VB.enfriamiento(VB.ESPERA_TRAS_CAMBIO_MS);
    const pestanas = [...raiz.querySelectorAll('[role="tab"]')];
    const cuerpo = $('cuerpoPrestamos');
    const tabla = raiz.querySelector('.Sol-Tabla');

    let estado = 'Solicitada';
    let prestamos = [];
    let condiciones = [];
    let enviando = false;

    // Qué se puede hacer en cada pestaña. texto: null = sin modal
    const ACCIONES = {
        Solicitada: [
            { id: 'entregar', boton: 'Entregar', clase: 'btn-primary', ejecutar: p => fuente.entregar(p.id) },
            { id: 'rechazarPrestamo', boton: 'Rechazar', clase: 'btn-outline-danger', titulo: 'Rechazar la petición', etiqueta: 'Motivo del rechazo', obligatorio: true,
              accionApi: 'rechazo', confirmar: 'Sí, rechazar', claseConfirmar: 'btn-danger', ejecutar: (p, d) => fuente.rechazarPrestamo(p.id, d.texto) }
        ],
        Prestada: [
            { id: 'devolucion', boton: 'Recibir', clase: 'btn-primary', titulo: 'Recibir la herramienta', etiqueta: 'Observaciones (opcional)', condicion: true,
              accionApi: 'devolucion', confirmar: 'Recibir', ejecutar: (p, d) => fuente.recibir(p.id, { observaciones: d.texto, condicionId: d.condicionId }) },
            { id: 'perdida', boton: 'Reportar pérdida', clase: 'btn-outline-danger', titulo: 'Reportar la pérdida', etiqueta: 'Qué pasó', obligatorio: true, monto: true,
              accionApi: 'perdida', confirmar: 'Sí, reportar la pérdida', claseConfirmar: 'btn-danger', ejecutar: (p, d) => fuente.perdida(p.id, d.texto) }
        ],
        Perdida: [
            { id: 'cobro', boton: 'Registrar cobro', clase: 'btn-primary', titulo: 'Registrar el cobro', etiqueta: 'Observaciones (opcional)', monto: true,
              accionApi: 'cobro', confirmar: 'Registrar el cobro', ejecutar: (p, d) => fuente.cobrar(p.id, d.texto) }
        ]
    };

    function bloquear(boton, si) {
        boton.setAttribute('aria-disabled', String(si));
        boton.classList.toggle('disabled', si);
    }
    const bloqueado = boton => boton.getAttribute('aria-disabled') === 'true';
    function anunciar(texto) { $('avisoResultado').className = 'SD-Resultado alert alert-success'; $('avisoResultado').textContent = texto; }
    function limpiarAnuncio() { $('avisoResultado').className = 'SD-Resultado'; $('avisoResultado').textContent = ''; }
    function celda(etiqueta, contenido) {
        const td = document.createElement('td');
        td.setAttribute('role', 'cell');
        td.dataset.etiqueta = etiqueta;
        if (contenido instanceof Node) td.append(contenido); else td.textContent = contenido;
        return td;
    }
    const valor = p => {
        const monto = E.montoACobrar(p);
        return monto == null ? 'Sin valor de reposición' : VB.textoMoneda(monto);
    };

    // ---- Tabla ----
    function fila(p) {
        const tr = document.createElement('tr');
        tr.setAttribute('role', 'row');
        tr.dataset.id = String(p.id);
        const th = document.createElement('th');
        th.scope = 'row';
        th.setAttribute('role', 'rowheader');
        th.textContent = p.herramienta;
        const acciones = document.createElement('div');
        acciones.className = 'd-flex flex-wrap gap-2';
        for (const a of ACCIONES[estado]) {
            const b = document.createElement('button');
            b.type = 'button';
            b.className = 'btn btn-sm Sol-Boton ' + a.clase;
            b.textContent = a.boton;
            b.dataset.accion = a.id;
            b.setAttribute('aria-label', a.boton + ': ' + p.herramienta + ' de ' + p.tecnico + ' (préstamo ' + p.id + ')');
            acciones.append(b);
        }
        tr.append(th,
            celda('Piezas', String(p.cantidad)),
            celda('Técnico', p.tecnico),
            celda('Orden', String(p.numControl)),
            celda('Desde', VB.textoFecha(p.fechaPrestamo)),
            celda('Valor', valor(p)),
            celda('Acciones', acciones));
        return tr;
    }
    function pintar() {
        const textos = { Solicitada: ['petición por entregar', 'peticiones por entregar'], Prestada: ['herramienta prestada', 'herramientas prestadas'], Perdida: ['pérdida por cobrar', 'pérdidas por cobrar'] };
        $('resumenPrestamos').textContent = prestamos.length + ' ' + textos[estado][prestamos.length === 1 ? 0 : 1];
        cuerpo.replaceChildren(...prestamos.map(fila));
        const vacios = { Solicitada: 'No hay peticiones esperando la entrega.', Prestada: 'No hay herramientas prestadas.', Perdida: 'No hay pérdidas por cobrar.' };
        $('estadoTabla').textContent = prestamos.length ? '' : vacios[estado];
        $('estadoTabla').classList.toggle('d-none', prestamos.length > 0);
    }
    let carga = 0;
    async function cargar() {
        const mia = ++carga;
        try {
            const datos = await fuente.prestamos(estado);
            if (!sigue() || mia !== carga) return;
            prestamos = datos.sort((a, b) => String(a.fechaPrestamo).localeCompare(String(b.fechaPrestamo)));
            pintar();
            AvisoError.ocultarError($('avisoError'), tabla);
        } catch (e) {
            if (!sigue() || mia !== carga) return;
            $('estadoTabla').classList.add('d-none');
            AvisoError.mostrarError($('avisoError'), e.message || 'No se pudieron cargar los préstamos.', cargar);
        }
    }

    function elegir(nuevo) {
        if (enviando) return;
        estado = nuevo;
        for (const tab of pestanas) {
            const si = tab.dataset.estado === estado;
            tab.setAttribute('aria-selected', String(si));
            tab.toggleAttribute('focusgroupstart', si);
            if (si) $('panelPrestamos').setAttribute('aria-labelledby', tab.id);
        }
        limpiarAnuncio();
        prestamos = [];
        cuerpo.replaceChildren();
        $('estadoTabla').classList.remove('d-none');
        $('estadoTabla').textContent = 'Cargando...';
        cargar();
    }
    pestanas.forEach(tab => tab.addEventListener('click', () => { if (tab.getAttribute('aria-selected') !== 'true') elegir(tab.dataset.estado); }));

    // ---- Acciones ----
    let pedido = null;       // { accion, prestamo, disparador }
    async function ejecutar() {
        const { accion, prestamo } = pedido ?? {};
        if (!accion || enviando) return;
        const datos = { texto: $('pTexto').value, condicionId: $('pCondicion').value ? Number($('pCondicion').value) : null };
        if (accion.accionApi) {
            const falla = E.validarPrestamo(accion.accionApi, { texto: datos.texto, condicionId: datos.condicionId }, { condiciones, prestamo });
            if (falla) { mostrarFalla(falla); return; }
        }
        limpiarAnuncio();
        enviando = true;
        guardando = true;
        bloquear($('btnConfirmarPrestamo'), true);
        if (!accion.accionApi) bloquear(pedido.disparador, true);
        try {
            await accion.ejecutar(prestamo, datos);
            if (!sigue()) return;
            guardando = false;
            anunciar(fuente.conectado ? HECHO[accion.id](prestamo) : E.textoResultado(accion.id, prestamo.id, false));
            if (accion.accionApi) modal().hide();
            else if (!fuente.conectado) { bloquear(pedido.disparador, false); pedido.disparador?.focus(); }
            if (fuente.conectado) { tabla.focus(); cargar(); }
        } catch (e) {
            if (!sigue()) return;
            guardando = false; // si no, hide.bs.modal impide cerrar el modal y el error quedaría tapado por el fondo
            if (!accion.accionApi) bloquear(pedido.disparador, false);
            if (e.status === 400 && accion.accionApi) mostrarFalla(e.message);
            else { if (accion.accionApi) modal().hide(); AvisoError.mostrarError($('avisoError'), e.message || 'No se pudo completar la acción.'); }
        } finally {
            enviando = false;
            guardando = false;
            bloquear($('btnConfirmarPrestamo'), false);
            pausa.marcar();
        }
    }
    const unaVez = Resolucion.unaALaVez(ejecutar);

    cuerpo.addEventListener('click', e => {
        const b = e.target.closest('button[data-accion]');
        if (!b || enviando || pausa.activo() || bloqueado(b)) return;
        const prestamo = prestamos.find(p => p.id === Number(b.closest('tr').dataset.id));
        const accion = ACCIONES[estado].find(a => a.id === b.dataset.accion);
        pedido = { accion, prestamo, disparador: b };
        if (!accion.accionApi) { unaVez(); return; }
        abrirModal(accion, prestamo);
    });

    // Lo que pasó de verdad (conectado)
    const HECHO = {
        entregar: p => 'Se entregó ' + p.herramienta + ' a ' + p.tecnico + '.',
        rechazarPrestamo: p => 'Se rechazó la petición de ' + p.herramienta + '.',
        devolucion: p => 'Se recibió ' + p.herramienta + '.',
        perdida: p => 'Se reportó como perdida ' + p.herramienta + '.',
        cobro: p => 'Se registró el cobro de ' + p.herramienta + '.'
    };

    // ---- Modal ----
    const modalEl = $('modalPrestamo');
    const modal = () => bootstrap.Modal.getOrCreateInstance(modalEl);
    let listo = false;
    let guardando = false;
    function errorTexto(mensaje) {
        $('errPTexto').textContent = mensaje;
        if (mensaje) $('pTexto').setAttribute('aria-invalid', 'true'); else $('pTexto').removeAttribute('aria-invalid');
        if (mensaje) $('pTexto').focus();
    }
    const esDelTexto = mensaje => mensaje.startsWith('Escribe ') || mensaje.includes('no puede pasar de ' + E.MAXIMO_OBSERVACIONES + ' caracteres');
    function mostrarFalla(mensaje) {
        if (esDelTexto(mensaje)) { errorTexto(mensaje); return; }
        const caja = document.createElement('div');
        caja.className = 'alert alert-danger small mb-0';
        caja.textContent = mensaje;
        $('errPrestamo').replaceChildren(caja);
        $('errPrestamo').focus();
    }
    const pintarContador = () => { $('pContador').textContent = $('pTexto').value.trim().length + ' de ' + E.MAXIMO_OBSERVACIONES + ' caracteres'; };
    $('pTexto').addEventListener('input', () => { pintarContador(); $('errPTexto').textContent = ''; $('pTexto').removeAttribute('aria-invalid'); });

    function opcion(valorOpcion, texto) {
        const o = document.createElement('option');
        o.value = valorOpcion;
        o.textContent = texto;
        return o;
    }
    async function abrirModal(accion, prestamo) {
        const mio = pedido;
        let sinCondiciones = false;
        if (accion.condicion && condiciones.length === 0) {
            try { condiciones = await fuente.condiciones(); } catch { condiciones = []; sinCondiciones = true; }
            if (!sigue() || pedido !== mio) return;
        }
        $('formPrestamo').reset();
        $('errPrestamo').replaceChildren();
        if (sinCondiciones) {
            const nota = document.createElement('div');
            nota.className = 'alert alert-warning small mb-0';
            nota.textContent = 'No se pudieron cargar las condiciones: se recibirá con la misma con la que salió.';
            $('errPrestamo').replaceChildren(nota);
        }
        errorTexto('');
        $('modalPrestamoTitulo').textContent = accion.titulo;
        $('pResumen').textContent = prestamo.herramienta + ' · ' + prestamo.cantidad + ' pieza(s) · ' + prestamo.tecnico + ' · orden ' + prestamo.numControl;
        $('pEtiqueta').textContent = accion.etiqueta;
        $('campoCondicion').hidden = !accion.condicion;
        $('pCondicion').replaceChildren(opcion('', 'La misma con la que salió'), ...condiciones.map(c => opcion(c.id, c.nombre)));
        // Cuánto se cobraría (valor de reposición × piezas), o por qué no se puede
        const monto = E.montoACobrar(prestamo);
        $('pMonto').hidden = !accion.monto;
        $('pMonto').textContent = monto == null
            ? 'La herramienta no tiene valor de reposición: pide al administrador que lo capture en Inventario antes de continuar.'
            : 'Se cobrarían ' + VB.textoMoneda(monto) + ' al responsable (' + prestamo.cantidad + ' × ' + VB.textoMoneda(monto / prestamo.cantidad) + ').';
        $('btnConfirmarPrestamo').textContent = accion.confirmar;
        $('btnConfirmarPrestamo').className = 'btn Sol-Boton ' + (accion.claseConfirmar ?? 'btn-primary');
        pintarContador();
        listo = false;
        modal().show();
    }
    modalEl.addEventListener('shown.bs.modal', () => { listo = true; $('pTexto').focus(); });
    modalEl.addEventListener('hide.bs.modal', e => { if (guardando) e.preventDefault(); else listo = false; });
    modalEl.addEventListener('hidden.bs.modal', () => {
        // El texto no se queda para el siguiente préstamo
        $('formPrestamo').reset();
        const disparador = pedido?.disparador;
        (disparador?.isConnected && disparador.checkVisibility() ? disparador : tabla).focus();
    });
    $('formPrestamo').addEventListener('submit', e => {
        e.preventDefault();
        if (listo && !bloqueado($('btnConfirmarPrestamo'))) unaVez();
    });

    cargar();
})();
