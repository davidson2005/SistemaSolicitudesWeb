(function () {
    // "Bitácora": registros paginados con filtros, atajos de periodo, historial de un registro (por clave o por usuario), CSV de la
    // página y purga de lo de más de 2 años. Sin conectar todavía: los datos vienen de FuenteBitacora. Todo texto con textContent.
    const raiz = document.getElementById('vistaBitacora');
    if (!raiz) return;

    window.__bitacoraCancelar?.();
    let vigente = true;
    window.__bitacoraCancelar = () => { vigente = false; };
    const sigue = () => vigente && raiz.isConnected;

    const $ = id => raiz.querySelector('#' + id);
    const B = window.Bitacora;
    const fuente = window.FuenteBitacora.crear();
    const TAMANO = 50;

    let pagina = 1;
    let pagActual = { datos: [] };
    const cuerpo = $('cuerpoBitacora');
    const tabla = raiz.querySelector('.Sol-Tabla');
    const avisoResultado = $('avisoResultado');

    function disponible(boton, si) {
        boton.setAttribute('aria-disabled', String(!si));
        boton.classList.toggle('disabled', !si);
    }
    const estaDisponible = boton => boton.getAttribute('aria-disabled') !== 'true';
    function anunciar(mensaje) { avisoResultado.className = 'alert alert-success'; avisoResultado.textContent = mensaje; }
    function limpiarAviso() { avisoResultado.className = ''; avisoResultado.textContent = ''; }
    function mostrarError(region, mensaje) {
        const caja = document.createElement('div');
        caja.className = 'alert alert-danger small mb-0';
        caja.textContent = mensaje;
        region.replaceChildren(caja);
    }
    function opcion(valor, etiqueta) {
        const o = document.createElement('option');
        o.value = valor;
        o.textContent = etiqueta;
        return o;
    }
    function hoyLocal() {
        const d = new Date();
        return d.getFullYear() + '-' + String(d.getMonth() + 1).padStart(2, '0') + '-' + String(d.getDate()).padStart(2, '0');
    }
    const fechaHora = valor => new Date(valor).toLocaleString('es-MX', { dateStyle: 'medium', timeStyle: 'short' });
    const etiquetaClave = r => B.textoEntidad(r.entidad) + ' ' + r.clave;

    // ---- Filtros ----
    function llenarAcciones() {
        const elegida = $('fAccion').value;
        const acciones = B.accionesDe($('fEntidad').value);
        $('fAccion').replaceChildren(opcion('', 'Todas'), ...acciones.map(a => opcion(a, a)));
        // Una acción de otra entidad no se queda elegida
        $('fAccion').value = acciones.includes(elegida) ? elegida : '';
    }
    $('fEntidad').replaceChildren(opcion('', 'Todo'), ...B.ENTIDADES.map(e => opcion(e.valor, e.texto)));
    llenarAcciones();

    function leerFiltro() {
        return {
            desde: $('fDesde').value, hasta: $('fHasta').value, entidad: $('fEntidad').value, accion: $('fAccion').value,
            usuarioId: $('fUsuario').value === '' ? null : Number($('fUsuario').value), clave: $('fClave').value.trim()
        };
    }

    function pintarHistorial() {
        const f = leerFiltro();
        const partes = [];
        if (f.entidad && f.clave) partes.push('Historial de ' + B.textoEntidad(f.entidad) + ' ' + f.clave);
        else if (f.clave) partes.push('Folio o número ' + f.clave);
        else if (f.entidad) partes.push(B.textoEntidad(f.entidad));
        if (f.usuarioId != null) partes.push('lo que hizo ' + $('fUsuario').selectedOptions[0].textContent);
        const texto = partes.join(' · ');
        $('chipHistorial').hidden = partes.length === 0;
        $('textoHistorial').textContent = texto.charAt(0).toUpperCase() + texto.slice(1);
    }

    function aplicar() { pagina = 1; cargar(); }
    $('fEntidad').addEventListener('change', () => { llenarAcciones(); aplicar(); });
    for (const id of ['fDesde', 'fHasta', 'fAccion', 'fUsuario']) $(id).addEventListener('change', aplicar);
    // La clave es exacta: se aplica con Enter o al salir del campo, no a cada letra
    let claveAplicada = '';
    function aplicarClave() {
        if ($('fClave').value.trim() === claveAplicada) return;
        claveAplicada = $('fClave').value.trim();
        aplicar();
    }
    $('fClave').addEventListener('change', aplicarClave);
    $('fClave').addEventListener('keydown', e => { if (e.key === 'Enter') { e.preventDefault(); aplicarClave(); } });

    raiz.querySelectorAll('[data-atajo]').forEach(b => b.addEventListener('click', () => {
        const rango = B.atajo(b.dataset.atajo, hoyLocal());
        $('fDesde').value = rango.desde;
        $('fHasta').value = rango.hasta;
        aplicar();
    }));
    $('btnLimpiar').addEventListener('click', () => {
        for (const id of ['fDesde', 'fHasta', 'fClave']) $(id).value = '';
        for (const id of ['fEntidad', 'fUsuario']) $(id).value = '';
        claveAplicada = '';
        llenarAcciones();
        $('fAccion').value = '';
        aplicar();
    });
    // "Quitar" deja las fechas: solo quita la entidad, la clave y el usuario
    $('btnQuitarHistorial').addEventListener('click', () => {
        $('fEntidad').value = '';
        $('fClave').value = '';
        $('fUsuario').value = '';
        claveAplicada = '';
        llenarAcciones();
        aplicar();
        tabla.focus();
    });

    // ---- Lista ----
    function celda(etiqueta, contenido) {
        const td = document.createElement('td');
        td.setAttribute('role', 'cell');
        td.dataset.etiqueta = etiqueta;
        if (contenido instanceof Node) td.append(contenido); else td.textContent = contenido;
        return td;
    }
    function botonFiltro(texto, etiqueta, datos) {
        const b = document.createElement('button');
        b.type = 'button';
        b.className = 'Bit-Filtrar';
        b.textContent = texto;
        b.setAttribute('aria-label', etiqueta);
        Object.assign(b.dataset, datos);
        return b;
    }
    function detalle(texto) {
        if (!texto) return '—';
        if (texto.length <= 80) return texto;
        const caja = document.createElement('div');
        caja.className = 'Bit-Detalle';
        const corto = document.createElement('span');
        corto.className = 'Bit-Corto';
        corto.textContent = texto.slice(0, 70).trimEnd() + '…';
        const d = document.createElement('details');
        const s = document.createElement('summary');
        s.textContent = 'Ver el detalle completo';
        const completo = document.createElement('p');
        completo.className = 'm-0';
        completo.textContent = texto;
        d.append(s, completo);
        d.addEventListener('toggle', () => {
            corto.hidden = d.open;
            s.textContent = d.open ? 'Ver menos' : 'Ver el detalle completo';
        });
        caja.append(corto, d);
        return caja;
    }
    function fila(r) {
        const tr = document.createElement('tr');
        tr.setAttribute('role', 'row');
        const th = document.createElement('th');
        th.scope = 'row';
        th.setAttribute('role', 'rowheader');
        th.textContent = fechaHora(r.fecha);
        const que = botonFiltro(etiquetaClave(r), 'Ver el historial de ' + etiquetaClave(r), { entidad: r.entidad, clave: r.clave });
        tr.append(th,
            celda('Quién', botonFiltro(r.usuario, 'Ver lo que hizo ' + r.usuario, { usuarioId: String(r.usuarioId), nombre: r.usuario })),
            celda('Qué se tocó', que),
            celda('Acción', r.accion),
            celda('Detalle', detalle(r.detalle)));
        return tr;
    }

    // Un filtro inválido no deja a la vista el resultado del filtro anterior. No mueve el foco: el error puede saltar mientras
    // alguien escribe el año en el campo de fecha (role=alert ya lo anuncia)
    function sinResultado(mensaje) {
        cuerpo.replaceChildren();
        $('estadoTabla').classList.add('d-none');
        $('paginacion').classList.add('d-none');
        $('resumenBitacora').textContent = '';
        disponible($('btnCsv'), false);
        pagActual = { datos: [] };
        AvisoError.ocultarError($('avisoError'), $('fDesde'));
        mostrarError($('errFiltros'), mensaje);
    }

    let peticion = 0;
    async function cargar() {
        const mia = ++peticion;
        $('errFiltros').replaceChildren();
        pintarHistorial();
        const filtro = leerFiltro();
        const error = B.validarFechas(filtro.desde, filtro.hasta);
        if (error) { sinResultado(error); return; }
        try {
            // CONECTAR: GET api/Bitacora?entidad=&clave=&accion=&usuarioId=&desde=&hasta=&pagina=&tamanoPagina=
            const p = await fuente.consultar({ ...filtro, pagina, tamanoPagina: TAMANO });
            if (!sigue() || mia !== peticion) return;
            pagina = p.pagina;
            const totalPaginas = Math.max(1, Math.ceil(p.total / p.tamanoPagina));
            // Una página que ya no existe (por ejemplo, tras purgar o con menos resultados) vuelve a la última que sí
            if (pagina > totalPaginas) { pagina = totalPaginas; return cargar(); }
            pagActual = p;
            cuerpo.replaceChildren(...p.datos.map(fila));
            const hayFiltro = Object.values(filtro).some(v => v !== '' && v != null);
            $('estadoTabla').textContent = p.total === 0 ? (hayFiltro ? 'No hay registros con estos filtros.' : 'La bitácora está vacía.') : '';
            $('estadoTabla').classList.toggle('d-none', p.total > 0);
            $('resumenBitacora').textContent = p.total === 1 ? '1 registro' : p.total.toLocaleString('es-MX') + ' registros';
            $('paginacionTexto').textContent = 'Página ' + p.pagina + ' de ' + totalPaginas;
            disponible($('btnAnterior'), p.pagina > 1);
            disponible($('btnSiguiente'), p.pagina < totalPaginas);
            $('paginacion').classList.toggle('d-none', totalPaginas <= 1);
            disponible($('btnCsv'), p.datos.length > 0);
            AvisoError.ocultarError($('avisoError'), $('fDesde'));
        } catch (e) {
            if (!sigue() || mia !== peticion) return;
            if (e.status === 400) { sinResultado(e.message); return; }
            $('estadoTabla').classList.add('d-none');
            AvisoError.mostrarError($('avisoError'), e.message || 'No se pudo cargar la bitácora.', cargar);
        }
    }

    $('btnAnterior').addEventListener('click', e => { if (estaDisponible(e.currentTarget)) { pagina--; cargar(); } });
    $('btnSiguiente').addEventListener('click', e => { if (estaDisponible(e.currentTarget)) { pagina++; cargar(); } });

    // Historial: la clave filtra por esa entidad y clave; el usuario, por lo que hizo esa persona
    cuerpo.addEventListener('click', e => {
        const b = e.target.closest('button.Bit-Filtrar');
        if (!b || !B.esClicSimple(e)) return;
        limpiarAviso();
        if (b.dataset.usuarioId) {
            // Si la lista de usuarios no cargó (o no lo trae), se agrega: si no, el filtro se perdería sin aviso
            if (![...$('fUsuario').options].some(o => o.value === b.dataset.usuarioId))
                $('fUsuario').append(opcion(b.dataset.usuarioId, b.dataset.nombre));
            $('fUsuario').value = b.dataset.usuarioId;
        } else {
            $('fUsuario').value = '';
            $('fEntidad').value = b.dataset.entidad;
            llenarAcciones();
            $('fAccion').value = '';
            $('fClave').value = b.dataset.clave;
            claveAplicada = b.dataset.clave;
        }
        aplicar();
        tabla.focus();
    });

    // ---- CSV de la página que se ve ----
    disponible($('btnCsv'), false);
    $('btnCsv').addEventListener('click', e => {
        if (!estaDisponible(e.currentTarget)) return;
        const filas = pagActual.datos.map(r => [r.fecha.replace('T', ' ').slice(0, 16), r.usuario, B.textoEntidad(r.entidad), r.clave, r.accion, r.detalle ?? '']);
        const nombre = 'bitacora-' + hoyLocal() + '-pagina-' + pagActual.pagina + '.csv';
        const enlace = document.createElement('a');
        enlace.href = URL.createObjectURL(new Blob([B.aCsv(['Fecha', 'Quién', 'Qué se tocó', 'Clave', 'Acción', 'Detalle'], filas)], { type: 'text/csv;charset=utf-8' }));
        enlace.download = nombre;
        enlace.click();
        setTimeout(() => URL.revokeObjectURL(enlace.href), 1000);
        anunciar('Se generó ' + nombre + ' con ' + filas.length + (filas.length === 1 ? ' registro.' : ' registros.'));
    });

    // ---- Purga ----
    const modalEl = $('modalPurga');
    const modal = () => bootstrap.Modal.getOrCreateInstance(modalEl);
    let listo = false;
    let purgando = false;
    let disparador = null;
    function limpiarPurga() {
        $('errPurga').replaceChildren();
        for (const [control, mensaje] of [['pMotivo', 'errPMotivo'], ['pEntiendo', 'errPEntiendo']]) {
            $(control).removeAttribute('aria-invalid');
            $(control).classList.remove('is-invalid');
            $(mensaje).textContent = '';
        }
    }
    function marcarPurga(control, mensaje, texto) {
        $(control).setAttribute('aria-invalid', 'true');
        $(control).classList.add('is-invalid');
        $(mensaje).textContent = texto;
        $(control).focus();
    }
    $('pMotivo').addEventListener('input', () => { $('pMotivo').removeAttribute('aria-invalid'); $('pMotivo').classList.remove('is-invalid'); $('errPMotivo').textContent = ''; });
    $('pEntiendo').addEventListener('change', () => { $('pEntiendo').removeAttribute('aria-invalid'); $('pEntiendo').classList.remove('is-invalid'); $('errPEntiendo').textContent = ''; });

    $('btnPurgar').addEventListener('click', e => {
        limpiarAviso();
        disparador = e.currentTarget;
        $('formPurga').reset();
        limpiarPurga();
        listo = false;
        modal().show();
    });
    modalEl.addEventListener('shown.bs.modal', () => { listo = true; $('pMotivo').focus(); });
    modalEl.addEventListener('hide.bs.modal', e => { if (purgando) e.preventDefault(); else listo = false; });
    modalEl.addEventListener('hidden.bs.modal', () => { B.primeroVisible(disparador, tabla)?.focus(); disparador = null; });

    async function purgar() {
        limpiarPurga();
        const motivo = $('pMotivo').value;
        const error = B.validarMotivo(motivo);
        if (error) { marcarPurga('pMotivo', 'errPMotivo', error); return; }
        if (!$('pEntiendo').checked) { marcarPurga('pEntiendo', 'errPEntiendo', 'Marca la casilla para confirmar.'); return; }
        purgando = true;
        disponible($('btnConfirmarPurga'), false);
        $('btnConfirmarPurga').textContent = 'Purgando...';
        try {
            // CONECTAR: en la fuente real, POST api/Bitacora/Purga { motivo }
            const { filas } = await fuente.purgar(motivo);
            if (!sigue()) return;
            purgando = false;
            anunciar(filas === 0 ? 'No había registros de más de 2 años: no se borró nada.'
                : 'Se borraron ' + filas.toLocaleString('es-MX') + (filas === 1 ? ' registro' : ' registros') + ' de más de 2 años.');
            modal().hide();
            await cargar();
        } catch (e) {
            if (!sigue()) return;
            mostrarError($('errPurga'), e.message || 'No se pudo purgar la bitácora.');
            $('errPurga').focus();
        } finally {
            purgando = false;
            disponible($('btnConfirmarPurga'), true);
            $('btnConfirmarPurga').textContent = 'Purgar';
        }
    }
    const purgarUnaVez = Resolucion.unaALaVez(purgar);
    $('formPurga').addEventListener('submit', e => {
        e.preventDefault();
        if (listo && estaDisponible($('btnConfirmarPurga'))) purgarUnaVez();
    });

    // ---- Inicio ----
    (async () => {
        try {
            // CONECTAR: GET api/Usuarios (ver fuenteBitacora.js)
            const usuarios = await fuente.usuarios();
            if (!sigue()) return;
            $('fUsuario').replaceChildren(opcion('', 'Todos'), ...usuarios.map(u => opcion(u.id, u.nombre)));
        } catch {
            if (sigue()) $('fUsuario').replaceChildren(opcion('', 'Todos'));
        }
        cargar();
    })();
})();
