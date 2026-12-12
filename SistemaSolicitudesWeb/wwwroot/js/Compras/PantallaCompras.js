(function () {
    // "Compras recibidas": lista con filtros y páginas, detalle en un modal y registro con partidas (total en vivo, existencia que
    // quedará y aviso anticipado de factura repetida). Sin conectar todavía: los datos vienen de FuenteCompras (fuenteCompras.js).
    // Todo texto se escribe con textContent.
    const raiz = document.getElementById('vistaCompras');
    if (!raiz) return;

    window.__comprasCancelar?.();
    let vigente = true;
    window.__comprasCancelar = () => { vigente = false; };
    const sigue = () => vigente && raiz.isConnected;

    const $ = id => raiz.querySelector('#' + id);
    const C = window.Compras;
    const FC = window.FuenteCompras;
    const fuente = FC.crear();
    const TAMANO = 10;

    let pagina = 1;
    const filtros = { desde: '', hasta: '', texto: '' };
    let articulos = { materiales: [], herramientas: [] };
    let ordenes = [];
    let recientes = []; // las 50 compras más recientes, para el aviso anticipado de factura repetida

    const cuerpo = $('cuerpoCompras');
    const tabla = raiz.querySelector('.Sol-Tabla');
    const avisoResultado = $('avisoResultado');
    const fecha = valor => new Date(valor.slice(0, 10) + 'T12:00:00').toLocaleDateString('es-MX', { day: 'numeric', month: 'short', year: 'numeric' });
    const numero = n => n.toLocaleString('es-MX');

    function disponible(boton, si) {
        boton.setAttribute('aria-disabled', String(!si));
        boton.classList.toggle('disabled', !si);
    }
    const estaDisponible = boton => boton.getAttribute('aria-disabled') !== 'true';
    function anunciar(mensaje) { avisoResultado.className = 'alert alert-success'; avisoResultado.textContent = mensaje; }
    function limpiarAviso() { avisoResultado.className = ''; avisoResultado.textContent = ''; }
    function mostrarError(region, mensaje) {
        const caja = document.createElement('div');
        caja.className = 'alert alert-danger small mb-2';
        caja.textContent = mensaje;
        region.replaceChildren(caja);
    }
    const limpiarError = region => region.replaceChildren();
    function opcion(valor, etiqueta) {
        const o = document.createElement('option');
        o.value = valor;
        o.textContent = etiqueta;
        return o;
    }
    function celda(etiqueta, contenido) {
        const td = document.createElement('td');
        td.setAttribute('role', 'cell');
        td.dataset.etiqueta = etiqueta;
        if (contenido instanceof Node) td.append(contenido); else td.textContent = contenido;
        return td;
    }

    // ---- Lista ----
    function fila(c) {
        const tr = document.createElement('tr');
        tr.setAttribute('role', 'row');
        tr.dataset.id = String(c.id);
        const th = document.createElement('th');
        th.scope = 'row';
        th.setAttribute('role', 'rowheader');
        th.textContent = fecha(c.fechaRecepcion);
        const ver = document.createElement('button');
        ver.type = 'button';
        ver.className = 'btn btn-sm btn-outline-primary Sol-Boton';
        ver.textContent = 'Ver';
        ver.setAttribute('aria-label', 'Ver la compra de ' + c.proveedor + ', factura ' + c.numeroFactura);
        ver.dataset.accion = 'ver';
        tr.append(th,
            celda('Proveedor', c.proveedor),
            celda('Factura', c.numeroFactura),
            celda('Orden de compra', c.numeroOrdenCompra ?? '—'),
            celda('Orden de trabajo', c.numControl != null ? '#' + c.numControl : '—'),
            celda('Partidas', String(c.partidas)),
            celda('Total', c.total != null ? C.dinero(c.total) : 'Sin costos'),
            celda('Detalle', ver));
        return tr;
    }

    let peticion = 0;
    async function cargar() {
        const mia = ++peticion;
        limpiarError($('errTabla'));
        try {
            // CONECTAR: GET api/Compras?desde=&hasta=&texto=&pagina=&tamanoPagina=
            const respuesta = await fuente.listar({ ...filtros, pagina, tamanoPagina: TAMANO });
            if (!sigue() || mia !== peticion) return false;
            pagina = respuesta.pagina;
            cuerpo.replaceChildren(...respuesta.datos.map(fila));
            const hayFiltro = filtros.desde || filtros.hasta || filtros.texto.trim();
            $('estadoTabla').textContent = respuesta.total === 0 ? (hayFiltro ? 'No hay compras con estos filtros.' : 'Todavía no hay compras registradas.') : '';
            $('estadoTabla').classList.toggle('d-none', respuesta.total > 0);
            $('resumenCompras').textContent = respuesta.total === 1 ? '1 compra' : respuesta.total + ' compras';
            const totalPaginas = Math.max(1, Math.ceil(respuesta.total / respuesta.tamanoPagina));
            $('paginacionTexto').textContent = 'Página ' + pagina + ' de ' + totalPaginas;
            disponible($('btnAnterior'), pagina > 1);
            disponible($('btnSiguiente'), pagina < totalPaginas);
            $('paginacion').classList.toggle('d-none', totalPaginas <= 1);
            AvisoError.ocultarError($('avisoError'), $('buscarCompra'));
            return true;
        } catch (e) {
            if (!sigue() || mia !== peticion) return false;
            if (e.status === 400) {
                // Un filtro inválido (desde después de hasta): se dice junto a los filtros, sin "Reintentar"
                cuerpo.replaceChildren();
                $('estadoTabla').classList.add('d-none');
                $('paginacion').classList.add('d-none');
                $('resumenCompras').textContent = '';
                AvisoError.ocultarError($('avisoError'));
                mostrarError($('errTabla'), e.message);
                return false;
            }
            $('estadoTabla').classList.add('d-none');
            AvisoError.mostrarError($('avisoError'), e.message || 'No se pudieron cargar las compras.', cargar);
            return false;
        }
    }

    $('filtroDesde').addEventListener('change', e => { filtros.desde = e.target.value; pagina = 1; cargar(); });
    $('filtroHasta').addEventListener('change', e => { filtros.hasta = e.target.value; pagina = 1; cargar(); });
    $('buscarCompra').addEventListener('input', e => { filtros.texto = e.target.value; pagina = 1; cargar(); });
    $('btnAnterior').addEventListener('click', () => { if (estaDisponible($('btnAnterior'))) { pagina--; cargar(); } });
    $('btnSiguiente').addEventListener('click', () => { if (estaDisponible($('btnSiguiente'))) { pagina++; cargar(); } });

    // ---- Detalle ----
    const modalDetalleEl = $('modalDetalle');
    const modalDetalle = () => bootstrap.Modal.getOrCreateInstance(modalDetalleEl);
    let disparadorDetalle = null;
    let pedidoDetalle = 0;
    let detalleVisible = false;
    modalDetalleEl.addEventListener('shown.bs.modal', () => {
        detalleVisible = true;
        if ($('errDetalle').childElementCount) $('errDetalle').focus();
    });
    modalDetalleEl.addEventListener('hidden.bs.modal', () => {
        detalleVisible = false;
        C.primeroVisible(disparadorDetalle, tabla)?.focus();
        disparadorDetalle = null;
    });

    async function abrirDetalle(id, origen) {
        const mio = ++pedidoDetalle;
        disparadorDetalle = origen;
        limpiarError($('errDetalle'));
        $('detCargando').textContent = 'Cargando...';
        $('modalDetalleTitulo').textContent = 'Compra';
        $('detDatos').hidden = true;
        raiz.querySelector('.Com-TablaDetalle').hidden = true;
        $('detPartidas').replaceChildren();
        $('detTotal').textContent = '';
        modalDetalle().show();
        try {
            // CONECTAR: GET api/Compras/{id}
            const d = await fuente.obtener(id);
            if (!sigue() || mio !== pedidoDetalle) return;
            $('modalDetalleTitulo').textContent = 'Compra de ' + d.proveedor + ' · factura ' + d.numeroFactura;
            $('detFecha').textContent = fecha(d.fechaRecepcion);
            $('detProveedor').textContent = d.proveedor;
            $('detFactura').textContent = d.numeroFactura;
            $('detOrdenCompra').textContent = d.numeroOrdenCompra ?? '—';
            $('detOrden').textContent = d.numControl != null ? '#' + d.numControl : '—';
            $('detObservaciones').textContent = d.observaciones ?? '—';
            $('detRegistro').textContent = d.registradaPor + ', ' + new Date(d.fechaRegistro).toLocaleString('es-MX', { dateStyle: 'medium', timeStyle: 'short' });
            $('detPartidas').replaceChildren(...d.partidas.map(p => {
                const tr = document.createElement('tr');
                const nombre = document.createElement('td');
                nombre.textContent = p.nombre + (p.unidadOMarca ? ' (' + p.unidadOMarca + ')' : '');
                const tipo = document.createElement('td');
                tipo.textContent = p.tipo === 'Material' ? 'Material ' + p.codigo : 'Herramienta';
                const cantidad = document.createElement('td');
                cantidad.className = 'text-end';
                cantidad.textContent = numero(p.cantidad);
                const costo = document.createElement('td');
                costo.className = 'text-end';
                costo.textContent = p.costoUnitario != null ? C.dinero(p.costoUnitario) : '—';
                const imp = document.createElement('td');
                imp.className = 'text-end';
                imp.textContent = p.importe != null ? C.dinero(p.importe) : '—';
                tr.append(nombre, tipo, cantidad, costo, imp);
                return tr;
            }));
            $('detTotal').textContent = d.total != null ? C.dinero(d.total) : 'Sin costos';
            $('detDatos').hidden = false;
            raiz.querySelector('.Com-TablaDetalle').hidden = false;
            $('detCargando').textContent = '';
        } catch (e) {
            if (!sigue() || mio !== pedidoDetalle) return;
            $('detCargando').textContent = '';
            mostrarError($('errDetalle'), e.message || 'No se pudo cargar la compra.');
            if (detalleVisible) $('errDetalle').focus(); // si no, lo enfoca shown.bs.modal
        }
    }

    cuerpo.addEventListener('click', e => {
        const b = e.target.closest('button[data-accion="ver"]');
        if (!b || !C.esClicSimple(e)) return;
        limpiarAviso();
        abrirDetalle(Number(b.closest('tr').dataset.id), b);
    });

    // ---- Registro ----
    const modalRegistroEl = $('modalRegistro');
    const modalRegistro = () => bootstrap.Modal.getOrCreateInstance(modalRegistroEl);
    const form = $('formCompra');
    const lista = $('listaPartidas');
    const campos = {
        fechaRecepcion: ['cFecha', 'errCFecha'], proveedor: ['cProveedor', 'errCProveedor'], numeroFactura: ['cFactura', 'errCFactura'],
        numeroOrdenCompra: ['cOrdenCompra', 'errCOrdenCompra'], numControl: ['cOrden', 'errCOrden'], observaciones: ['cObservaciones', 'errCObservaciones']
    };
    let listo = false;
    let guardando = false;
    let disparadorRegistro = null;
    let contadorPartidas = 0;

    function limpiarCampos() {
        limpiarError($('errCompra'));
        limpiarError($('errPartidas'));
        for (const [control, mensaje] of Object.values(campos)) {
            $(control).removeAttribute('aria-invalid');
            $(control).classList.remove('is-invalid');
            $(mensaje).textContent = '';
        }
        lista.querySelectorAll('[aria-invalid]').forEach(el => { el.removeAttribute('aria-invalid'); el.classList.remove('is-invalid'); });
    }
    function marcar(campo, mensaje) {
        const par = campos[campo];
        if (!par) { mostrarError($('errCompra'), mensaje); $('errCompra').focus(); return; }
        $(par[0]).setAttribute('aria-invalid', 'true');
        $(par[0]).classList.add('is-invalid');
        $(par[1]).textContent = mensaje;
        $(par[0]).focus();
    }
    for (const [control, mensaje] of Object.values(campos)) {
        const limpiar = () => { $(control).removeAttribute('aria-invalid'); $(control).classList.remove('is-invalid'); $(mensaje).textContent = ''; };
        $(control).addEventListener('input', limpiar);
        $(control).addEventListener('change', limpiar);
    }

    // Aviso anticipado: la misma factura del mismo proveedor ya está registrada (entre las compras recientes; el 409 de la API ve todas).
    // Se registra después del "limpiar" de cada campo, así sigue visible al salir del campo; solo cambia el mensaje si cambia el aviso
    let avisoFactura = '';
    function revisarFactura() {
        const repetida = C.facturaRepetida(recientes, $('cProveedor').value, $('cFactura').value);
        const aviso = repetida != null ? 'Esta factura de este proveedor ya está registrada (compra ' + repetida + ').' : '';
        if (aviso === avisoFactura && !aviso) return;
        if (aviso || $('errCFactura').textContent === avisoFactura) {
            $('errCFactura').textContent = aviso;
            if (aviso) $('cFactura').setAttribute('aria-invalid', 'true'); else $('cFactura').removeAttribute('aria-invalid');
            $('cFactura').classList.toggle('is-invalid', !!aviso);
        }
        avisoFactura = aviso;
    }
    for (const id of ['cProveedor', 'cFactura']) {
        $(id).addEventListener('input', revisarFactura);
        $(id).addEventListener('change', revisarFactura);
    }

    // Una partida: artículo (materiales y herramientas en grupos), cantidad, costo opcional, importe y existencia que quedará
    function leerPartida(li) {
        const valor = li.querySelector('[data-campo="articulo"]').value;
        const [tipo, id] = valor ? valor.split(':') : [null, null];
        const cantidadCampo = li.querySelector('[data-campo="cantidad"]');
        const costoCampo = li.querySelector('[data-campo="costoUnitario"]');
        const cantidadTexto = cantidadCampo.value.trim();
        const costoTexto = costoCampo.value.trim();
        // En type=number lo que el navegador no puede leer ("1e", "12-5") llega como '' con badInput: se marca como inválido
        return {
            materialId: tipo === 'm' ? Number(id) : null,
            codHerramientas: tipo === 'h' ? Number(id) : null,
            cantidad: cantidadCampo.validity.badInput || cantidadTexto === '' ? NaN : Number(cantidadTexto),
            costoUnitario: costoCampo.validity.badInput ? NaN : costoTexto === '' ? null : Number(costoTexto)
        };
    }
    const partidas = () => [...lista.children].map(leerPartida);

    function actualizarPartida(li) {
        const p = leerPartida(li);
        const imp = C.importe(p);
        li.querySelector('.Com-Importe').textContent = imp != null ? 'Importe: ' + C.dinero(imp)
            : p.costoUnitario == null ? 'Sin costo' : Number.isNaN(p.costoUnitario) ? 'Costo no válido' : 'Importe: —';
        const queda = (p.materialId != null || p.codHerramientas != null) && Number.isInteger(p.cantidad) && p.cantidad > 0
            ? C.existenciaQueQuedara(p, articulos) : null;
        li.querySelector('.Com-Queda').textContent = queda ? 'Existencia tras la compra: ' + numero(queda.cantidad) + ' ' + queda.unidad + '.' : '';
    }

    function actualizarTotal() {
        const lista_ = partidas();
        const t = C.total(lista_);
        $('totalCompra').textContent = 'Total: ' + (t != null ? C.dinero(t) : 'sin costos') + ' · ' + lista_.length + (lista_.length === 1 ? ' partida' : ' partidas');
        disponible($('btnAgregarPartida'), lista_.length < C.MAX_PARTIDAS);
    }

    function nuevaPartida() {
        const n = ++contadorPartidas;
        const li = document.createElement('li');
        li.className = 'Com-Partida';
        const validos = C.articulosValidos(articulos);

        const art = document.createElement('select');
        art.className = 'form-select';
        art.id = 'pArticulo' + n;
        art.dataset.campo = 'articulo';
        const vacia = opcion('', 'Elige el artículo');
        const gm = document.createElement('optgroup');
        gm.label = 'Materiales';
        gm.append(...validos.materiales.map(m => opcion('m:' + m.id, m.codigo + ' · ' + m.nombre + ' (' + m.unidadMedida + ')')));
        const gh = document.createElement('optgroup');
        gh.label = 'Herramientas';
        gh.append(...validos.herramientas.map(h => opcion('h:' + h.id, h.nombre + (h.marca ? ' · ' + h.marca : ''))));
        art.append(vacia, gm, gh);

        const campo = (etiqueta, control) => {
            const caja = document.createElement('div');
            caja.className = 'Sol-Campo';
            const label = document.createElement('label');
            label.htmlFor = control.id;
            label.textContent = etiqueta;
            caja.append(label, control);
            return caja;
        };
        const cantidad = document.createElement('input');
        cantidad.type = 'number';
        cantidad.min = '1';
        cantidad.step = '1';
        cantidad.inputMode = 'numeric';
        cantidad.className = 'form-control';
        cantidad.id = 'pCantidad' + n;
        cantidad.dataset.campo = 'cantidad';
        const costo = document.createElement('input');
        costo.type = 'number';
        costo.min = '0.01';
        costo.step = '0.01';
        costo.inputMode = 'decimal';
        costo.className = 'form-control';
        costo.id = 'pCosto' + n;
        costo.dataset.campo = 'costoUnitario';

        const quitar = document.createElement('button');
        quitar.type = 'button';
        quitar.className = 'btn btn-sm btn-outline-danger Sol-Boton';
        quitar.textContent = 'Quitar';
        quitar.dataset.accion = 'quitar';

        const datos = document.createElement('p');
        datos.className = 'Com-Calculos small m-0';
        const importe = document.createElement('span');
        importe.className = 'Com-Importe';
        const queda = document.createElement('span');
        queda.className = 'Com-Queda';
        datos.append(importe, ' ', queda);

        li.append(campo('Artículo', art), campo('Cantidad', cantidad), campo('Costo unitario (opcional)', costo), quitar, datos);
        lista.append(li);
        renumerar();
        actualizarPartida(li);
        actualizarTotal();
        return li;
    }

    // Cada "Quitar" dice qué partida quita (varios botones iguales en la lista)
    function renumerar() {
        [...lista.children].forEach((li, i) => li.querySelector('[data-accion="quitar"]').setAttribute('aria-label', 'Quitar la partida ' + (i + 1)));
    }

    lista.addEventListener('input', e => {
        const li = e.target.closest('li');
        if (!li) return;
        e.target.removeAttribute('aria-invalid');
        e.target.classList.remove('is-invalid');
        actualizarPartida(li);
        actualizarTotal();
    });
    lista.addEventListener('change', e => {
        const li = e.target.closest('li');
        if (li) { actualizarPartida(li); actualizarTotal(); }
    });
    lista.addEventListener('click', e => {
        const b = e.target.closest('button[data-accion="quitar"]');
        if (!b) return;
        const li = b.closest('li');
        const anterior = li.previousElementSibling ?? li.nextElementSibling;
        li.remove();
        limpiarError($('errPartidas'));
        renumerar();
        actualizarTotal();
        // El foco no cae a <body>: va a la partida vecina o al botón de agregar
        (anterior?.querySelector('select') ?? $('btnAgregarPartida')).focus();
    });
    $('btnAgregarPartida').addEventListener('click', e => {
        if (!estaDisponible(e.currentTarget)) return;
        nuevaPartida().querySelector('select').focus();
    });

    function abrirRegistro(origen) {
        limpiarAviso();
        disparadorRegistro = origen;
        form.reset();
        limpiarCampos();
        const hoy = FC.hoyLocal();
        $('cFecha').max = hoy;
        $('cFecha').min = C.fechaMenosDias(hoy, 365);
        $('cFecha').value = hoy;
        // Las órdenes canceladas no se ofrecen (la API las rechaza)
        $('cOrden').replaceChildren(opcion('', 'Ninguna'), ...ordenes.filter(o => o.estado !== 'Cancelada')
            .map(o => opcion(o.numControl, '#' + o.numControl + ' · ' + o.trabajo)));
        lista.replaceChildren();
        contadorPartidas = 0;
        nuevaPartida();
        listo = false;
        modalRegistro().show();
    }

    modalRegistroEl.addEventListener('shown.bs.modal', () => { listo = true; $('cProveedor').focus(); });
    modalRegistroEl.addEventListener('hide.bs.modal', e => { if (guardando) e.preventDefault(); else listo = false; });
    modalRegistroEl.addEventListener('hidden.bs.modal', () => {
        C.primeroVisible(disparadorRegistro, tabla, $('btnRegistrar'))?.focus();
        disparadorRegistro = null;
    });

    disponible($('btnRegistrar'), false); // hasta que carguen los artículos
    $('btnRegistrar').addEventListener('click', e => { if (estaDisponible(e.currentTarget)) abrirRegistro(e.currentTarget); });

    async function registrar() {
        limpiarCampos();
        const encabezado = {
            fechaRecepcion: $('cFecha').value, proveedor: $('cProveedor').value, numeroFactura: $('cFactura').value,
            numeroOrdenCompra: $('cOrdenCompra').value, numControl: $('cOrden').value ? Number($('cOrden').value) : null, observaciones: $('cObservaciones').value
        };
        const errEnc = C.validarEncabezado(encabezado, { hoy: FC.hoyLocal(), ordenes });
        if (errEnc) { marcar(errEnc.campo, errEnc.mensaje); return; }
        const lista_ = partidas();
        const errPar = C.validarPartidas(lista_, articulos);
        if (errPar) {
            mostrarError($('errPartidas'), (errPar.indice != null ? 'Partida ' + (errPar.indice + 1) + ': ' : '') + errPar.mensaje);
            const control = errPar.indice != null ? lista.children[errPar.indice]?.querySelector('[data-campo="' + errPar.campo + '"]') : null;
            if (control) { control.setAttribute('aria-invalid', 'true'); control.classList.add('is-invalid'); control.focus(); }
            else $('errPartidas').focus();
            return;
        }
        const repetida = C.facturaRepetida(recientes, encabezado.proveedor, encabezado.numeroFactura);
        if (repetida != null) { marcar('numeroFactura', `Esa factura de ese proveedor ya está registrada (compra ${repetida}).`); return; }

        guardando = true;
        disponible($('btnGuardarCompra'), false);
        try {
            // CONECTAR: en la fuente real, POST api/Compras
            const compra = await fuente.registrar({ ...encabezado, partidas: lista_ });
            if (!sigue()) return;
            pagina = 1;
            // Ya quedó registrada: si recargar falla, se avisa aparte y el modal se cierra igual (reintentar duplicaría o daría 409)
            const [, auxiliares] = await Promise.allSettled([cargar(), cargarAuxiliares()]);
            if (!sigue()) return;
            if (auxiliares.status === 'rejected')
                AvisoError.mostrarError($('avisoError'), 'La compra se registró, pero no se pudo actualizar la lista de artículos.', iniciarAuxiliares);
            guardando = false;
            listo = false;
            anunciar('Se registró la compra de ' + compra.proveedor + ' (factura ' + compra.numeroFactura + '): ' + compra.partidas.length
                + (compra.partidas.length === 1 ? ' partida sumada' : ' partidas sumadas') + ' al inventario.');
            disparadorRegistro = cuerpo.querySelector('tr[data-id="' + compra.id + '"] button') ?? tabla;
            modalRegistro().hide();
        } catch (e) {
            if (!sigue()) return;
            marcar(e.campo, e.message || 'No se pudo registrar la compra.');
            // Otra persona cambió el inventario (409) o algo ya no existe (404): las existencias de la pantalla quedan viejas
            if (Resolucion.debeRecargar(e.status)) cargarAuxiliares().catch(() => {});
        } finally {
            guardando = false;
            disponible($('btnGuardarCompra'), true);
        }
    }
    const registrarUnaVez = Resolucion.unaALaVez(registrar);
    form.addEventListener('submit', e => {
        e.preventDefault();
        if (listo && estaDisponible($('btnGuardarCompra'))) registrarUnaVez();
    });

    // ---- Inicio ----
    async function cargarAuxiliares() {
        // CONECTAR: artículos, órdenes y proveedores (ver fuenteCompras.js); "recientes" sirve para avisar de una factura repetida
        const [arts, ords, provs, todasPagina] = await Promise.all([fuente.articulos(), fuente.ordenes(), fuente.proveedores(), fuente.listar({ pagina: 1, tamanoPagina: 50 })]);
        if (!sigue()) return;
        articulos = arts;
        ordenes = ords;
        recientes = todasPagina.datos;
        $('proveedoresUsados').replaceChildren(...provs.map(p => opcion(p, p)));
        disponible($('btnRegistrar'), true);
    }

    function iniciarAuxiliares() {
        cargarAuxiliares().then(() => {
            if (sigue()) AvisoError.ocultarError($('avisoError'));
        }).catch(e => {
            if (sigue()) AvisoError.mostrarError($('avisoError'), e?.message || 'No se pudieron cargar los artículos para registrar compras.', iniciarAuxiliares);
        });
    }
    cargar();
    iniciarAuxiliares();
})();
