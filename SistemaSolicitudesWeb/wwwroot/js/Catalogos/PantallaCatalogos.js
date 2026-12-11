(function () {
    // "Catálogos" del SUPER_ADMIN: 6 pestañas con tabla, agregar y editar en un modal, activar/desactivar y eliminar.
    // Sin conectar todavía: los datos vienen de FuenteCatalogos (fuenteCatalogos.js), con la forma del cliente de la API.
    // Todo texto se escribe con textContent.
    const raiz = document.getElementById('vistaCatalogos');
    if (!raiz) return;

    // Una visita anterior a esta pantalla (Navegacion.js reemplaza el contenido sin recargar) no debe escribir en la nueva
    window.__catalogosCancelar?.();
    let vigente = true;
    window.__catalogosCancelar = () => { vigente = false; };
    const sigue = () => vigente && raiz.isConnected;

    const $ = id => raiz.querySelector('#' + id);
    const C = window.Catalogos;
    const fuente = window.FuenteCatalogos.crear();

    let clave = 'edificios';
    let items = [];
    let edificios = [];
    const filtros = { texto: '', edificioId: null };
    let peticion = 0; // la carga de una pestaña anterior que llega tarde no pinta sobre la actual

    const pestanas = [...raiz.querySelectorAll('[role="tab"]')];
    const panel = $('panelCatalogo');
    const cuerpo = $('cuerpoCatalogo');
    const avisoResultado = $('avisoResultado');
    const errTabla = $('errTabla');
    const def = () => C.definicion(clave);

    function disponible(boton, si) {
        boton.setAttribute('aria-disabled', String(!si));
        boton.classList.toggle('disabled', !si);
    }
    const estaDisponible = boton => boton.getAttribute('aria-disabled') !== 'true';

    function anunciar(texto) {
        avisoResultado.className = 'alert alert-success';
        avisoResultado.textContent = texto;
    }
    function limpiarAviso() {
        avisoResultado.className = '';
        avisoResultado.textContent = '';
    }

    // Regiones role=alert presentes desde el inicio: el recuadro rojo se pone y se quita dentro
    function mostrarError(region, texto) {
        const caja = document.createElement('div');
        caja.className = 'alert alert-danger small mb-2';
        caja.textContent = texto;
        region.replaceChildren(caja);
    }
    const limpiarError = region => region.replaceChildren();

    function opcion(valor, texto) {
        const o = document.createElement('option');
        o.value = valor;
        o.textContent = texto;
        return o;
    }

    // ---- Tabla ----
    function columnas() {
        const d = def();
        return [
            'Nombre',
            ...(d.tieneUbicacion ? ['Ubicación', 'Descripción'] : []),
            ...(d.tieneEdificio ? ['Edificio'] : []),
            'En uso',
            ...(d.tieneActivo ? ['Estado'] : []),
            'Acciones'
        ];
    }

    function pintarEncabezado() {
        $('encabezadoCatalogo').replaceChildren(...columnas().map(texto => {
            const th = document.createElement('th');
            th.scope = 'col';
            th.setAttribute('role', 'columnheader');
            th.textContent = texto;
            return th;
        }));
    }

    function celda(etiqueta, contenido) {
        const td = document.createElement('td');
        td.setAttribute('role', 'cell');
        td.dataset.etiqueta = etiqueta;
        if (contenido instanceof Node) td.append(contenido);
        else td.textContent = contenido ?? '—';
        return td;
    }

    function boton(texto, clase, etiqueta, accion) {
        const b = document.createElement('button');
        b.type = 'button';
        b.className = 'btn btn-sm Sol-Boton ' + clase;
        b.textContent = texto;
        b.setAttribute('aria-label', etiqueta); // "Editar Aula 5": varios "Editar" en la tabla deben distinguirse
        b.dataset.accion = accion;
        return b;
    }

    function fila(item) {
        const d = def();
        const tr = document.createElement('tr');
        tr.setAttribute('role', 'row');
        tr.dataset.id = String(item.id);

        const th = document.createElement('th');
        th.scope = 'row';
        th.setAttribute('role', 'rowheader');
        th.textContent = item.nombre;
        tr.append(th);

        if (d.tieneUbicacion) tr.append(celda('Ubicación', item.ubicacion), celda('Descripción', item.descripcion));
        if (d.tieneEdificio) tr.append(celda('Edificio', item.edificio));
        tr.append(celda('En uso', String(item.enUso)));
        if (d.tieneActivo) tr.append(celda('Estado', item.activo ? 'Activo' : 'Inactivo'));

        const a = C.acciones(clave, item);
        const caja = document.createElement('div');
        caja.className = 'Cat-Acciones';
        caja.append(boton('Editar', 'btn-outline-primary', 'Editar ' + item.nombre, 'editar'));
        if (a.alternar) caja.append(boton(a.alternar, 'btn-outline-secondary', a.alternar + ' ' + item.nombre, 'alternar'));
        if (a.eliminar) caja.append(boton('Eliminar', 'btn-outline-danger', 'Eliminar ' + item.nombre, 'eliminar'));
        else {
            const nota = document.createElement('span');
            nota.className = 'Cat-Nota';
            // Va donde estaría "Eliminar": dice por qué no está (el número ya sale en la columna "En uso")
            nota.textContent = a.protegido ? 'No se puede eliminar: los préstamos dependen de él' : 'No se puede eliminar: está en uso';
            caja.append(nota);
        }
        tr.append(celda('Acciones', caja));
        return tr;
    }

    function pintar() {
        const visibles = C.filtrar(items, filtros);
        cuerpo.replaceChildren(...visibles.map(fila));
        const titulo = def().titulo.toLowerCase();
        $('estadoTabla').textContent = items.length === 0 ? 'Todavía no hay ' + titulo + '.' : 'No hay ' + titulo + ' con estos filtros.';
        $('estadoTabla').classList.toggle('d-none', visibles.length > 0);
        $('resumenCatalogo').textContent = C.textoResumen(visibles.length, items.length, def().titulo);
    }

    const filaDe = id => cuerpo.querySelector('tr[data-id="' + id + '"]');
    const botonDe = (id, accion) => filaDe(id)?.querySelector('[data-accion="' + accion + '"]') ?? null;
    const itemDe = id => items.find(i => i.id === id) ?? null;
    const destinoTrasAccion = (id, accion) => C.primeroVisible(botonDe(id, accion), botonDe(id, 'editar'),
        raiz.querySelector('.Sol-Tabla'), pestanas.find(t => t.getAttribute('aria-selected') === 'true'));

    async function cargar() {
        const mia = ++peticion;
        const actual = clave;
        try {
            // CONECTAR: GET api/CatalogosAdmin/{catalogo}; los edificios solo en Lugares (filtro y formulario). En Edificios la
            // propia lista sirve, y en las demás pestañas no se usan
            const necesitaEdificios = C.definicion(actual).tieneEdificio;
            const [lista, listaEdificios] = await Promise.all([fuente.listar(actual), necesitaEdificios ? fuente.listar('edificios') : null]);
            if (!sigue() || mia !== peticion) return false;
            items = lista;
            edificios = listaEdificios ?? (actual === 'edificios' ? lista : edificios);
            $('filtroEdificio').replaceChildren(opcion('', 'Todos los edificios'), ...edificios.map(e => opcion(e.id, e.nombre)));
            $('filtroEdificio').value = filtros.edificioId == null ? '' : String(filtros.edificioId);
            pintar();
            AvisoError.ocultarError($('avisoError'), $('buscarCatalogo'));
            return true;
        } catch (e) {
            if (!sigue() || mia !== peticion) return false;
            $('estadoTabla').classList.add('d-none'); // "Cargando..." no se queda junto al error
            AvisoError.mostrarError($('avisoError'), e.message || 'No se pudo cargar el catálogo.', cargar);
            return false;
        }
    }

    // ---- Pestañas (se eligen al activar: clic, Enter o Espacio; las flechas solo mueven el foco) ----
    function elegir(nueva) {
        if (!C.definicion(nueva)) return;
        clave = nueva;
        limpiarAviso();
        limpiarError(errTabla);
        for (const tab of pestanas) {
            const elegida = tab.dataset.catalogo === clave;
            tab.setAttribute('aria-selected', String(elegida));
            tab.toggleAttribute('focusgroupstart', elegida);
            if (elegida) {
                panel.setAttribute('aria-labelledby', tab.id);
                tab.scrollIntoView({ block: 'nearest', inline: 'nearest', container: 'nearest' });
            }
        }
        const d = def();
        filtros.texto = '';
        filtros.edificioId = null;
        $('buscarCatalogo').value = '';
        $('campoFiltroEdificio').hidden = !d.tieneEdificio;
        $('textoAgregar').textContent = 'Agregar ' + d.singular;
        $('tituloTabla').textContent = d.titulo;
        pintarEncabezado();
        cuerpo.replaceChildren();
        $('estadoTabla').textContent = 'Cargando...';
        $('estadoTabla').classList.remove('d-none');
        cargar();
    }

    pestanas.forEach(tab => tab.addEventListener('click', () => {
        if (tab.getAttribute('aria-selected') !== 'true') elegir(tab.dataset.catalogo);
    }));

    $('buscarCatalogo').addEventListener('input', e => { filtros.texto = e.target.value; pintar(); });
    $('filtroEdificio').addEventListener('change', e => { filtros.edificioId = e.target.value ? Number(e.target.value) : null; pintar(); });

    // ---- Acciones de fila (un solo escuchador en el cuerpo de la tabla) ----
    cuerpo.addEventListener('click', e => {
        const b = e.target.closest('button[data-accion]');
        if (!b || !estaDisponible(b)) return;
        const id = Number(b.closest('tr').dataset.id);
        const item = itemDe(id);
        if (!item) return;
        if (b.dataset.accion === 'editar') abrirModal(item, b);
        else if (b.dataset.accion === 'alternar' && C.esClicSimple(e)) { porAlternar = item; alternarUnaVez(); }
        else if (b.dataset.accion === 'eliminar' && C.esClicSimple(e)) abrirEliminar(item, b);
    });

    // Desactivar y activar se pueden deshacer: sin confirmación
    async function alternar(item) {
        limpiarAviso();
        limpiarError(errTabla);
        const activo = !item.activo;
        // Si mientras responde se cambia de pestaña, el aviso, el error y el foco ya no corresponden (los id se repiten entre
        // catálogos: el foco caería en otra fila). Tampoco se enfoca nada si un modal se abrió mientras tanto
        const pestana = clave;
        const enSuPestana = () => sigue() && clave === pestana;
        const sinModal = () => !raiz.querySelector('.modal.show');
        try {
            // CONECTAR: en la fuente real, PUT api/CatalogosAdmin/{catalogo}/{id} con el mismo nombre y "activo" contrario
            await fuente.actualizar(pestana, item.id, { nombre: item.nombre, activo });
            if (!enSuPestana()) return;
            await cargar();
            if (!enSuPestana()) return;
            anunciar((activo ? 'Se activó ' : 'Se desactivó ') + item.nombre + '.');
            if (sinModal()) destinoTrasAccion(item.id, 'alternar')?.focus();
        } catch (e) {
            if (!enSuPestana()) return;
            mostrarError(errTabla, e.message || 'No se pudo cambiar.');
            // Alguien más ya lo cambió o lo eliminó: la tabla muestra lo que hay ahora
            if (Resolucion.debeRecargar(e.status)) cargar();
            if (sinModal()) errTabla.focus();
        }
    }
    // unaALaVez no pasa argumentos a la función: la fila sale de porAlternar (la que corre ya leyó la suya)
    let porAlternar = null;
    const alternarUnaVez = Resolucion.unaALaVez(() => alternar(porAlternar));

    // ---- Eliminar ----
    const modalEliminarEl = $('modalEliminar');
    const modalEliminar = () => bootstrap.Modal.getOrCreateInstance(modalEliminarEl); // bootstrap se carga al final del layout
    let porEliminar = null;
    let disparadorEliminar = null;
    let eliminando = false;
    let eliminarListo = false; // hasta shown.bs.modal Bootstrap ignora hide(); durante el cierre no se acepta otro "Sí"

    function abrirEliminar(item, boton) {
        limpiarAviso();
        limpiarError(errTabla);
        porEliminar = item;
        disparadorEliminar = boton;
        $('modalEliminarTitulo').textContent = 'Eliminar ' + def().singular;
        $('textoEliminar').textContent = '¿Eliminar ' + item.nombre + '? No se puede deshacer.';
        eliminarListo = false;
        modalEliminar().show();
    }

    modalEliminarEl.addEventListener('shown.bs.modal', () => { eliminarListo = true; $('btnNoEliminar').focus(); });
    modalEliminarEl.addEventListener('hide.bs.modal', e => {
        if (eliminando) e.preventDefault();
        else eliminarListo = false;
    });
    modalEliminarEl.addEventListener('hidden.bs.modal', () => {
        // Eliminado: su fila ya no está; se busca un destino visible
        C.primeroVisible(disparadorEliminar, raiz.querySelector('.Sol-Tabla'), pestanas.find(t => t.getAttribute('aria-selected') === 'true'))?.focus();
        disparadorEliminar = null;
        porEliminar = null;
    });

    async function eliminar() {
        const item = porEliminar;
        if (!item) return;
        eliminando = true;
        disponible($('btnSiEliminar'), false);
        try {
            // CONECTAR: en la fuente real, DELETE api/CatalogosAdmin/{catalogo}/{id}
            await fuente.eliminar(clave, item.id);
            if (!sigue()) return;
            await cargar();
            if (!sigue()) return;
            eliminando = false;
            eliminarListo = false;
            porEliminar = null;
            anunciar('Se eliminó ' + item.nombre + '.');
            modalEliminar().hide();
        } catch (e) {
            if (!sigue()) return;
            eliminando = false;
            eliminarListo = false;
            modalEliminar().hide();
            mostrarError(errTabla, e.message || 'No se pudo eliminar.');
            if (Resolucion.debeRecargar(e.status)) cargar();
            disparadorEliminar = errTabla; // tras cerrar, el foco va al motivo
        } finally {
            eliminando = false;
            disponible($('btnSiEliminar'), true);
        }
    }
    const eliminarUnaVez = Resolucion.unaALaVez(eliminar);
    $('btnSiEliminar').addEventListener('click', e => {
        if (eliminarListo && estaDisponible($('btnSiEliminar')) && C.esClicSimple(e)) eliminarUnaVez();
    });

    // ---- Modal de agregar y editar ----
    const modalEl = $('modalElemento');
    const modal = () => bootstrap.Modal.getOrCreateInstance(modalEl);
    const form = $('formElemento');
    const campos = { nombre: 'eNombre', ubicacion: 'eUbicacion', descripcion: 'eDescripcion', edificioId: 'eEdificio' };
    const errores = { nombre: 'errNombre', ubicacion: 'errUbicacion', descripcion: 'errDescripcion', edificioId: 'errEdificio' };
    let editando = null;
    let disparadorModal = null;
    let guardando = false;
    let modalListo = false; // hasta shown.bs.modal Bootstrap ignora hide(); durante el cierre no se acepta otro envío
    let soloLectura = false;

    function limpiarErroresFormulario() {
        limpiarError($('errElemento'));
        for (const campo of Object.keys(campos)) {
            $(campos[campo]).removeAttribute('aria-invalid');
            $(campos[campo]).classList.remove('is-invalid');
            $(errores[campo]).textContent = '';
        }
    }

    function marcarCampo(campo, mensaje) {
        const control = campos[campo] ? $(campos[campo]) : null;
        if (!control) { mostrarError($('errElemento'), mensaje); $('errElemento').focus(); return; }
        control.setAttribute('aria-invalid', 'true');
        control.classList.add('is-invalid');
        $(errores[campo]).textContent = mensaje;
        control.focus();
    }

    for (const campo of Object.keys(campos)) {
        const limpiar = () => {
            $(campos[campo]).removeAttribute('aria-invalid');
            $(campos[campo]).classList.remove('is-invalid');
            $(errores[campo]).textContent = '';
        };
        $(campos[campo]).addEventListener('input', limpiar);
        $(campos[campo]).addEventListener('change', limpiar);
    }

    function abrirModal(item, boton) {
        limpiarAviso();
        limpiarError(errTabla);
        const d = def();
        editando = item;
        disparadorModal = boton;
        form.reset();
        limpiarErroresFormulario();

        // El estado Activa: nada que editar (no se renombra); el modal solo lo explica
        soloLectura = !!item && clave === 'estados' && C.esActiva(item.nombre);
        $('modalElementoTitulo').textContent = item ? (soloLectura ? item.nombre : 'Editar ' + item.nombre) : 'Agregar ' + d.singular;
        $('btnGuardarElemento').textContent = item ? 'Guardar cambios' : 'Agregar';
        $('btnGuardarElemento').hidden = soloLectura;
        $('btnCancelarElemento').textContent = soloLectura ? 'Cerrar' : 'Cancelar';
        $('eNombre').readOnly = soloLectura;
        $('notaActiva').hidden = !soloLectura;
        // La nota solo describe el Nombre del estado Activa (un nodo hidden referenciado también se leería)
        $('eNombre').setAttribute('aria-describedby', 'ayudaNombre errNombre' + (soloLectura ? ' notaActiva' : ''));
        $('ayudaNombre').textContent = 'Hasta ' + d.maximoNombre + ' caracteres.';
        $('eNombre').value = item?.nombre ?? '';

        $('bloqueUbicacion').hidden = !d.tieneUbicacion;
        $('eUbicacion').value = item?.ubicacion ?? '';
        $('eDescripcion').value = item?.descripcion ?? '';

        $('bloqueEdificio').hidden = !d.tieneEdificio;
        // "Elige un edificio" solo al agregar: al editar, elegirla guardaría sin cambiar nada y confundiría
        $('eEdificio').replaceChildren(...(item ? [] : [opcion('', 'Elige un edificio')]), ...edificios.map(e => opcion(e.id, e.nombre)));
        $('eEdificio').value = item?.edificioId != null ? String(item.edificioId) : '';
        // Un lugar en uso se queda en su edificio (la API lo rechazaría): se ve, deshabilitado, con el porqué
        const edificioFijo = d.tieneEdificio && !!item && item.enUso > 0;
        $('eEdificio').disabled = edificioFijo;
        $('notaEdificio').textContent = edificioFijo
            ? 'Lo usan ' + item.enUso + ' solicitud(es): no puede cambiar de edificio. Si hace falta, desactívalo y crea uno nuevo en el otro edificio.'
            : '';

        modalListo = false;
        modal().show();
    }

    modalEl.addEventListener('shown.bs.modal', () => {
        modalListo = true;
        (soloLectura ? $('btnCancelarElemento') : $('eNombre')).focus();
    });
    modalEl.addEventListener('hide.bs.modal', e => {
        if (guardando) e.preventDefault();
        else modalListo = false;
    });
    modalEl.addEventListener('hidden.bs.modal', () => {
        C.primeroVisible(disparadorModal, raiz.querySelector('.Sol-Tabla'), $('btnAgregar'))?.focus();
        disparadorModal = null;
        editando = null;
    });

    $('btnAgregar').addEventListener('click', e => abrirModal(null, e.currentTarget));

    function leerFormulario() {
        const d = def();
        const datos = { nombre: $('eNombre').value };
        if (d.tieneUbicacion) {
            datos.ubicacion = $('eUbicacion').value;
            datos.descripcion = $('eDescripcion').value;
        }
        // Deshabilitado (lugar en uso): no se manda, y la API conserva el edificio actual
        if (d.tieneEdificio && !$('eEdificio').disabled) datos.edificioId = $('eEdificio').value ? Number($('eEdificio').value) : null;
        // "activo" no se manda al editar: la API conserva el actual (mandar el de la lista cargada podría revertir un cambio reciente)
        return datos;
    }

    async function guardar() {
        if (soloLectura) return;
        limpiarErroresFormulario();
        const datos = leerFormulario();
        const idActual = editando?.id ?? null;
        const error = C.validar(clave, datos, { items, edificios, idActual });
        if (error) { marcarCampo(error.campo, error.mensaje); return; }

        guardando = true;
        disponible($('btnGuardarElemento'), false);
        try {
            // CONECTAR: en la fuente real, POST api/CatalogosAdmin/{catalogo} o PUT api/CatalogosAdmin/{catalogo}/{id}
            const guardado = idActual == null ? await fuente.crear(clave, datos) : await fuente.actualizar(clave, idActual, datos);
            if (!sigue()) return;
            await cargar();
            if (!sigue()) return;
            guardando = false;
            modalListo = false;
            anunciar(idActual == null
                ? 'Se agregó "' + guardado.nombre + '" a ' + def().titulo + '.'
                : 'Se guardaron los cambios de "' + guardado.nombre + '".');
            // El nuevo pudo quedar fuera de los filtros: si su fila no está, el foco va a la tabla
            disparadorModal = botonDe(guardado.id, 'editar') ?? raiz.querySelector('.Sol-Tabla');
            modal().hide();
        } catch (e) {
            if (!sigue()) return;
            if (e.campo) marcarCampo(e.campo, e.message);
            else { mostrarError($('errElemento'), e.message || 'No se pudo guardar.'); $('errElemento').focus(); }
        } finally {
            guardando = false;
            disponible($('btnGuardarElemento'), true);
        }
    }

    const guardarUnaVez = Resolucion.unaALaVez(guardar);
    form.addEventListener('submit', e => {
        e.preventDefault();
        if (modalListo && estaDisponible($('btnGuardarElemento'))) guardarUnaVez();
    });

    // ---- Inicio: Edificios, como dice el HTML ----
    pintarEncabezado();
    cargar();
})();
