(function () {
    // "Inventario" del SUPER_ADMIN: tarjetas de resumen, pestañas Herramientas y Materiales, alta y edición, altas y bajas de piezas,
    // entradas de material y exportación a CSV. Sin conectar todavía: los datos vienen de FuenteInventario (fuenteInventario.js).
    // Todo texto se escribe con textContent.
    const raiz = document.getElementById('vistaInventario');
    if (!raiz) return;

    // Una visita anterior a esta pantalla (Navegacion.js reemplaza el contenido sin recargar) no debe escribir en la nueva
    window.__inventarioCancelar?.();
    let vigente = true;
    window.__inventarioCancelar = () => { vigente = false; };
    const sigue = () => vigente && raiz.isConnected;

    const $ = id => raiz.querySelector('#' + id);
    const I = window.Inventario;
    const FI = window.FuenteInventario;
    const fuente = FI.crear();

    let pestana = 'herramientas';
    let cargado = false; // sin la primera carga, la lista vacía no significa "no hay"
    let herramientas = [];
    let materiales = [];
    let catalogos = { areas: [], categorias: [], condiciones: [], estados: [] };
    const filtrosH = { texto: '', areaId: null, estadoId: null, soloPrestadas: false };
    const filtrosM = { texto: '', estado: null };

    const pestanas = [...raiz.querySelectorAll('[role="tab"]')];
    const cuerpo = $('cuerpoInventario');
    const tabla = raiz.querySelector('.Sol-Tabla');
    const avisoResultado = $('avisoResultado');
    const errTabla = $('errTabla');
    const numero = n => n.toLocaleString('es-MX');

    // ---- Ayudas comunes ----
    function disponible(boton, si) {
        boton.setAttribute('aria-disabled', String(!si));
        boton.classList.toggle('disabled', !si);
    }
    const estaDisponible = boton => boton.getAttribute('aria-disabled') !== 'true';

    function anunciar(mensaje) {
        avisoResultado.className = 'alert alert-success';
        avisoResultado.textContent = mensaje;
    }
    function limpiarAviso() {
        avisoResultado.className = '';
        avisoResultado.textContent = '';
    }
    // Regiones role=alert presentes desde el inicio: el recuadro rojo se pone y se quita dentro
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

    // Número de un campo: vacío o no numérico da NaN (Number('') sería 0 y pasaría la validación)
    const numeroDe = id => $(id).value.trim() === '' ? NaN : Number($(id).value);
    const idDe = id => $(id).value === '' ? null : Number($(id).value);

    // Campos de un formulario: campo de la API → [control, mensaje]
    function limpiarCampos(mapa, regionGeneral) {
        limpiarError(regionGeneral);
        for (const [control, mensaje] of Object.values(mapa)) {
            $(control).removeAttribute('aria-invalid');
            $(control).classList.remove('is-invalid');
            $(mensaje).textContent = '';
        }
    }
    function marcar(mapa, campo, mensaje, regionGeneral) {
        const par = mapa[campo];
        if (!par) { mostrarError(regionGeneral, mensaje); regionGeneral.focus(); return; }
        $(par[0]).setAttribute('aria-invalid', 'true');
        $(par[0]).classList.add('is-invalid');
        $(par[1]).textContent = mensaje;
        $(par[0]).focus();
    }
    function limpiarAlEscribir(mapa) {
        for (const [control, mensaje] of Object.values(mapa)) {
            const limpiar = () => {
                $(control).removeAttribute('aria-invalid');
                $(control).classList.remove('is-invalid');
                $(mensaje).textContent = '';
            };
            $(control).addEventListener('input', limpiar);
            $(control).addEventListener('change', limpiar);
        }
    }

    // Un modal con envío: no envía antes de shown.bs.modal (Bootstrap ignora hide() a media animación) ni durante el cierre, no se
    // cierra mientras guarda, y al cerrarse devuelve el foco a un destino visible
    function crearModal(id, enfocarAlAbrir) {
        const el = $(id);
        const instancia = () => bootstrap.Modal.getOrCreateInstance(el); // bootstrap se carga al final del layout
        const estado = { listo: false, guardando: false, disparador: null };
        el.addEventListener('shown.bs.modal', () => { estado.listo = true; enfocarAlAbrir()?.focus(); });
        el.addEventListener('hide.bs.modal', e => {
            if (estado.guardando) e.preventDefault();
            else estado.listo = false;
        });
        el.addEventListener('hidden.bs.modal', () => {
            I.primeroVisible(estado.disparador, tabla, $('btnAgregar'))?.focus();
            estado.disparador = null;
        });
        return {
            estado,
            abrir(disparador) { estado.disparador = disparador; estado.listo = false; instancia().show(); },
            cerrar() { estado.listo = false; instancia().hide(); }
        };
    }

    // Envío común: guarda una vez, recarga y anuncia; el foco vuelve al botón de la fila (o a la tabla si el filtro la esconde)
    // refrescar: tras un 404 o 409 la lista se recarga y el modal toma los datos nuevos (o se cierra si el registro ya no existe)
    async function enviar({ modal, boton, regionGeneral, mapa, accion, exito, refrescar }) {
        modal.estado.guardando = true;
        disponible(boton, false);
        try {
            const resultado = await accion();
            if (!sigue()) return;
            await cargar();
            if (!sigue()) return;
            modal.estado.guardando = false;
            anunciar(exito(resultado));
            const accionOrigen = modal.estado.disparador?.dataset?.accion;
            const fila = cuerpo.querySelector('tr[data-id="' + resultado.id + '"]');
            modal.estado.disparador = (accionOrigen && fila?.querySelector('[data-accion="' + accionOrigen + '"]')) || fila?.querySelector('[data-accion]') || tabla;
            modal.cerrar();
        } catch (e) {
            if (!sigue()) return;
            marcar(mapa, e.campo, e.message || 'No se pudo guardar.', regionGeneral);
            if (Resolucion.debeRecargar(e.status) && await cargar() && sigue()) {
                modal.estado.guardando = false; // si no, hide.bs.modal impediría cerrar cuando el registro ya no existe
                refrescar?.();
            }
        } finally {
            modal.estado.guardando = false;
            disponible(boton, true);
        }
    }

    // ---- Tarjetas ----
    function pintarTarjetas() {
        const r = I.resumen(herramientas, materiales);
        $('numPorAgotarse').textContent = numero(r.porAgotarse);
        $('numAgotados').textContent = numero(r.agotados);
        $('numPrestadas').textContent = numero(r.piezasPrestadas);
        $('numValor').textContent = I.dinero(r.valorReposicion);
    }

    // ---- Tabla ----
    const COLUMNAS = {
        // Marca, serie y categoría van bajo el nombre: con 9 columnas la tabla no cabía en una laptop y "Acciones" quedaba cortada
        herramientas: ['Herramienta', 'Piezas', 'Condición', 'Estado', 'Área', 'Valor de reposición', 'Acciones'],
        materiales: ['Material', 'Código', 'Existencia', 'Mínimo', 'Estado', 'Categoría', 'Acciones']
    };

    function pintarEncabezado() {
        $('encabezadoInventario').replaceChildren(...COLUMNAS[pestana].map(texto => {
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
        else td.textContent = contenido;
        return td;
    }

    function boton(texto, clase, etiqueta, accion) {
        const b = document.createElement('button');
        b.type = 'button';
        b.className = 'btn btn-sm Sol-Boton ' + clase;
        b.textContent = texto;
        b.setAttribute('aria-label', etiqueta);
        b.dataset.accion = accion;
        return b;
    }

    // Los renglones de apoyo (marca, serie, categoría) van en letra chica bajo el nombre
    function cabecera(texto, ...apoyo) {
        const th = document.createElement('th');
        th.scope = 'row';
        th.setAttribute('role', 'rowheader');
        th.textContent = texto;
        for (const linea of apoyo) {
            const span = document.createElement('span');
            span.className = 'Inv-Apoyo';
            span.textContent = linea;
            th.append(span);
        }
        return th;
    }

    function acciones(...botones) {
        const caja = document.createElement('div');
        caja.className = 'Inv-Acciones';
        caja.append(...botones);
        return caja;
    }

    function filaHerramienta(h) {
        const tr = document.createElement('tr');
        tr.setAttribute('role', 'row');
        tr.dataset.id = String(h.id);
        const quien = h.nombre + (h.numeroSerie ? ' (serie ' + h.numeroSerie + ')' : h.marca ? ' (' + h.marca + ')' : '');
        tr.append(
            cabecera(h.nombre,
                [h.marca || 'Sin marca', h.numeroSerie ? 'serie ' + h.numeroSerie : null].filter(Boolean).join(' · '),
                // Con su etiqueta: ya no tiene columna (ni "Categoría:" en modo tarjeta) y "Eléctrico" suelto no dice qué es
                h.categoria ? 'Categoría: ' + h.categoria : 'Sin categoría'),
            celda('Piezas', I.textoPiezas(h)),
            celda('Condición', h.condicion),
            celda('Estado', h.estado),
            celda('Área', h.area ?? 'Almacén general'),
            celda('Valor de reposición', I.dinero(h.valorReposicion)),
            celda('Acciones', acciones(
                boton('Editar', 'btn-outline-primary', 'Editar ' + quien, 'editarH'),
                boton('Altas y bajas', 'btn-outline-secondary', 'Altas y bajas de ' + quien, 'ajustar'))));
        return tr;
    }

    function estadoConTexto(m) {
        const span = document.createElement('span');
        span.className = 'Inv-Estado Inv-Estado-' + m.estado;
        span.textContent = I.TEXTO_ESTADO_MATERIAL[m.estado] ?? m.estado;
        return span;
    }

    function filaMaterial(m) {
        const tr = document.createElement('tr');
        tr.setAttribute('role', 'row');
        tr.dataset.id = String(m.id);
        tr.append(
            cabecera(m.nombre),
            celda('Código', m.codigo),
            celda('Existencia', numero(m.cantidadDisponible) + ' ' + m.unidadMedida),
            celda('Mínimo', numero(m.cantidadMinima)),
            celda('Estado', estadoConTexto(m)),
            celda('Categoría', m.categoria ?? 'Sin categoría'),
            celda('Acciones', acciones(
                boton('Editar', 'btn-outline-primary', 'Editar ' + m.nombre + ' (' + m.codigo + ')', 'editarM'),
                boton('Registrar entrada', 'btn-outline-secondary', 'Registrar entrada de ' + m.nombre + ' (' + m.codigo + ')', 'entrada'))));
        return tr;
    }

    const visiblesH = () => I.filtrarHerramientas(herramientas, filtrosH);
    const visiblesM = () => I.filtrarMateriales(materiales, filtrosM);

    function pintarFiltroActivo() {
        const textos = [];
        if (pestana === 'herramientas' && filtrosH.soloPrestadas) textos.push('Solo herramientas con piezas prestadas.');
        $('filtroActivo').hidden = textos.length === 0;
        $('textoFiltroActivo').textContent = textos.join(' ');
    }

    function pintar() {
        const esH = pestana === 'herramientas';
        const visibles = esH ? visiblesH() : visiblesM();
        const total = esH ? herramientas.length : materiales.length;
        cuerpo.replaceChildren(...visibles.map(esH ? filaHerramienta : filaMaterial));
        const nombre = esH ? 'herramientas' : 'materiales';
        $('resumenInventario').textContent = visibles.length + ' de ' + total + ' ' + nombre;
        $('estadoTabla').textContent = !cargado ? 'Cargando...' : total === 0 ? 'Todavía no hay ' + nombre + '.' : 'No hay ' + nombre + ' con estos filtros.';
        $('estadoTabla').classList.toggle('d-none', visibles.length > 0);
        disponible($('btnExportar'), cargado);
        pintarFiltroActivo();
    }

    let peticion = 0; // una carga que llega tarde no pinta sobre la más nueva
    async function cargar() {
        const mia = ++peticion;
        try {
            // CONECTAR: GET api/Herramientas, GET api/Materiales y los catálogos (ver fuenteInventario.js)
            const [listaH, listaM, cats] = await Promise.all([fuente.herramientas(), fuente.materiales(), fuente.catalogos()]);
            if (!sigue() || mia !== peticion) return false;
            herramientas = listaH;
            materiales = listaM;
            catalogos = cats;
            cargado = true;
            llenarFiltros();
            pintarTarjetas();
            pintar();
            disponible($('btnAgregar'), true);
            AvisoError.ocultarError($('avisoError'), $('buscarInventario'));
            return true;
        } catch (e) {
            if (!sigue() || mia !== peticion) return false;
            $('estadoTabla').classList.add('d-none');
            AvisoError.mostrarError($('avisoError'), e.message || 'No se pudo cargar el inventario.', cargar);
            return false;
        }
    }

    function llenarFiltros() {
        $('filtroArea').replaceChildren(opcion('', 'Todas las áreas'), opcion('0', 'Almacén general'), ...catalogos.areas.map(a => opcion(a.id, a.nombre)));
        $('filtroArea').value = filtrosH.areaId == null ? '' : String(filtrosH.areaId);
        $('filtroEstado').replaceChildren(opcion('', 'Todos los estados'), ...catalogos.estados.map(e => opcion(e.id, e.nombre)));
        $('filtroEstado').value = filtrosH.estadoId == null ? '' : String(filtrosH.estadoId);
    }

    // ---- Pestañas (se eligen al activar: clic, Enter o Espacio; las flechas solo mueven el foco) ----
    function elegir(nueva) {
        pestana = nueva;
        limpiarAviso();
        limpiarError(errTabla);
        for (const tab of pestanas) {
            const elegida = tab.dataset.pestana === pestana;
            tab.setAttribute('aria-selected', String(elegida));
            tab.toggleAttribute('focusgroupstart', elegida);
            if (elegida) $('panelInventario').setAttribute('aria-labelledby', tab.id);
        }
        const esH = pestana === 'herramientas';
        $('campoArea').hidden = !esH;
        $('campoEstado').hidden = !esH;
        $('chipsMaterial').hidden = esH;
        const ayuda = esH ? 'Buscar por nombre, marca o serie' : 'Buscar por código o nombre';
        $('etiquetaBuscar').textContent = ayuda;
        $('buscarInventario').placeholder = ayuda;
        $('buscarInventario').value = esH ? filtrosH.texto : filtrosM.texto;
        $('textoAgregar').textContent = esH ? 'Agregar herramienta' : 'Agregar material';
        $('textoExportar').textContent = esH ? 'Exportar herramientas (CSV)' : 'Exportar materiales (CSV)';
        $('tituloTablaInventario').textContent = esH ? 'Herramientas' : 'Materiales';
        pintarEncabezado();
        pintar();
    }

    pestanas.forEach(tab => tab.addEventListener('click', () => {
        if (tab.getAttribute('aria-selected') !== 'true') elegir(tab.dataset.pestana);
    }));

    // ---- Filtros ----
    $('buscarInventario').addEventListener('input', e => {
        if (pestana === 'herramientas') filtrosH.texto = e.target.value; else filtrosM.texto = e.target.value;
        pintar();
    });
    $('filtroArea').addEventListener('change', e => { filtrosH.areaId = e.target.value === '' ? null : Number(e.target.value); pintar(); });
    $('filtroEstado').addEventListener('change', e => { filtrosH.estadoId = e.target.value === '' ? null : Number(e.target.value); pintar(); });
    const chips = [...raiz.querySelectorAll('#chipsMaterial .Sol-Filtro')];
    function elegirChip(estado) {
        filtrosM.estado = estado || null;
        chips.forEach(c => c.setAttribute('aria-pressed', String(c.dataset.estado === (estado || ''))));
        pintar();
    }
    chips.forEach(c => c.addEventListener('click', () => elegirChip(c.dataset.estado)));
    $('btnQuitarFiltro').addEventListener('click', () => {
        filtrosH.soloPrestadas = false;
        pintar();
        tabla.focus();
    });

    // Tarjetas: llevan a la lista filtrada y dejan el foco en la tabla
    function irA(tarjeta) {
        const nuevos = I.filtrosDeTarjeta(tarjeta);
        if (nuevos.filtrosH) Object.assign(filtrosH, nuevos.filtrosH);
        if (nuevos.filtrosM) Object.assign(filtrosM, nuevos.filtrosM);
        if (pestana !== nuevos.pestana) elegir(nuevos.pestana);
        $('buscarInventario').value = '';
        $('filtroArea').value = '';
        $('filtroEstado').value = '';
        chips.forEach(c => c.setAttribute('aria-pressed', String(c.dataset.estado === (filtrosM.estado ?? ''))));
        pintar();
        tabla.focus();
    }
    $('tarjetaPorAgotarse').addEventListener('click', () => irA('porAgotarse'));
    $('tarjetaAgotados').addEventListener('click', () => irA('agotados'));
    $('tarjetaPrestadas').addEventListener('click', () => irA('prestadas'));

    // ---- Exportar CSV de lo que se ve ----
    function hoyTexto() { return FI.hoyLocal(); }
    $('btnExportar').addEventListener('click', e => {
        if (!estaDisponible(e.currentTarget)) return;
        const esH = pestana === 'herramientas';
        const columnas = esH
            ? ['Nombre', 'Marca', 'Número de serie', 'Piezas', 'Prestadas', 'Disponibles', 'Pedidas sin entregar', 'Condición', 'Estado', 'Área', 'Categoría', 'Valor de reposición', 'Fecha de adquisición']
            : ['Código', 'Nombre', 'Unidad', 'Existencia', 'Mínimo', 'Estado', 'Categoría'];
        const filas = esH
            ? visiblesH().map(h => [h.nombre, h.marca, h.numeroSerie ?? '', h.cantidad, h.prestadas, h.disponibles, h.pedidas ?? 0, h.condicion, h.estado, h.area ?? 'Almacén general', h.categoria ?? '', h.valorReposicion.toFixed(2), (h.fechaAdquisicion ?? '').slice(0, 10)])
            : visiblesM().map(m => [m.codigo, m.nombre, m.unidadMedida, m.cantidadDisponible, m.cantidadMinima, I.TEXTO_ESTADO_MATERIAL[m.estado] ?? m.estado, m.categoria ?? '']);
        const blob = new Blob([I.aCsv(columnas, filas)], { type: 'text/csv;charset=utf-8' });
        const enlace = document.createElement('a');
        enlace.href = URL.createObjectURL(blob);
        enlace.download = (esH ? 'herramientas-' : 'materiales-') + hoyTexto() + '.csv';
        enlace.click();
        setTimeout(() => URL.revokeObjectURL(enlace.href), 1000);
        anunciar('Se generó ' + enlace.download + ' con ' + filas.length + (filas.length === 1 ? ' fila.' : ' filas.'));
    });

    // ---- Acciones de fila ----
    cuerpo.addEventListener('click', e => {
        const b = e.target.closest('button[data-accion]');
        if (!b || !estaDisponible(b) || !I.esClicSimple(e)) return;
        const id = Number(b.closest('tr').dataset.id);
        limpiarAviso();
        limpiarError(errTabla);
        if (b.dataset.accion === 'editarH') abrirHerramienta(herramientas.find(h => h.id === id), b);
        else if (b.dataset.accion === 'ajustar') abrirAjuste(herramientas.find(h => h.id === id), b);
        else if (b.dataset.accion === 'editarM') abrirMaterial(materiales.find(m => m.id === id), b);
        else if (b.dataset.accion === 'entrada') abrirEntrada(materiales.find(m => m.id === id), b);
    });

    disponible($('btnAgregar'), false); // hasta que carguen los catálogos
    $('btnAgregar').addEventListener('click', e => {
        if (!estaDisponible(e.currentTarget)) return;
        limpiarAviso();
        if (pestana === 'herramientas') abrirHerramienta(null, e.currentTarget);
        else abrirMaterial(null, e.currentTarget);
    });

    // ---- Herramienta: alta y edición ----
    const mapaH = {
        nombre: ['hNombre', 'errHNombre'], marca: ['hMarca', 'errHMarca'], numeroSerie: ['hSerie', 'errHSerie'], cantidad: ['hCantidad', 'errHCantidad'],
        valorReposicion: ['hValor', 'errHValor'], fechaAdquisicion: ['hFecha', 'errHFecha'], condicionId: ['hCondicion', 'errHCondicion'],
        estadoId: ['hEstado', 'errHEstado'], areaId: ['hArea', 'errHArea'], categoriaId: ['hCategoria', 'errHCategoria']
    };
    limpiarAlEscribir(mapaH);
    const modalH = crearModal('modalHerramienta', () => $('hNombre'));
    let editandoH = null;

    function abrirHerramienta(h, origen) {
        editandoH = h;
        $('formHerramienta').reset();
        limpiarCampos(mapaH, $('errHerramienta'));
        $('modalHerramientaTitulo').textContent = h ? 'Editar ' + h.nombre : 'Agregar herramienta';
        $('btnGuardarHerramienta').textContent = h ? 'Guardar cambios' : 'Agregar';
        // Piezas y fecha solo al crear: después, las piezas cambian con "Altas y bajas" y la fecha no se edita
        $('campoCantidad').hidden = !!h;
        $('campoFecha').hidden = !!h;
        $('hCondicion').replaceChildren(...catalogos.condiciones.map(c => opcion(c.id, c.nombre)));
        $('hEstado').replaceChildren(...catalogos.estados.map(e => opcion(e.id, e.nombre)));
        $('hArea').replaceChildren(opcion('', 'Almacén general'), ...catalogos.areas.map(a => opcion(a.id, a.nombre)));
        $('hCategoria').replaceChildren(opcion('', 'Sin categoría'), ...catalogos.categorias.map(c => opcion(c.id, c.nombre)));
        const hoy = hoyTexto();
        $('hFecha').max = hoy;
        $('hNombre').value = h?.nombre ?? '';
        $('hMarca').value = h?.marca ?? '';
        $('hSerie').value = h?.numeroSerie ?? '';
        $('hCantidad').value = h ? String(h.cantidad) : '1';
        $('hValor').value = h ? String(h.valorReposicion) : '';
        $('hFecha').value = hoy;
        $('hCondicion').value = String(h?.condicionId ?? catalogos.condiciones[0]?.id ?? '');
        $('hEstado').value = String(h?.estadoId ?? catalogos.estados[0]?.id ?? '');
        $('hArea').value = h?.areaId != null ? String(h.areaId) : '';
        $('hCategoria').value = h?.categoriaId != null ? String(h.categoriaId) : '';
        modalH.abrir(origen);
    }

    async function guardarHerramienta() {
        limpiarCampos(mapaH, $('errHerramienta'));
        const datos = {
            nombre: $('hNombre').value, marca: $('hMarca').value, numeroSerie: $('hSerie').value,
            valorReposicion: numeroDe('hValor'), condicionId: idDe('hCondicion'), estadoId: idDe('hEstado'),
            areaId: idDe('hArea'), categoriaId: idDe('hCategoria')
        };
        if (!editandoH) {
            datos.cantidad = numeroDe('hCantidad');
            datos.fechaAdquisicion = $('hFecha').value;
        }
        const error = I.validarHerramienta(datos, { catalogos, creando: !editandoH, cantidadActual: editandoH?.cantidad ?? 0, hoy: hoyTexto() });
        if (error) { marcar(mapaH, error.campo, error.mensaje, $('errHerramienta')); return; }
        const id = editandoH?.id;
        await enviar({
            modal: modalH, boton: $('btnGuardarHerramienta'), regionGeneral: $('errHerramienta'), mapa: mapaH,
            // CONECTAR: en la fuente real, POST api/Herramientas o PUT api/Herramientas/{id}
            accion: () => id == null ? fuente.crearHerramienta(datos) : fuente.actualizarHerramienta(id, datos),
            refrescar: () => {
                if (id == null) return;
                editandoH = herramientas.find(x => x.id === id) ?? null;
                if (!editandoH) { modalH.cerrar(); mostrarError(errTabla, 'Esa herramienta ya no existe.'); }
            },
            exito: h => id == null ? 'Se agregó "' + h.nombre + '" con ' + h.cantidad + ' pieza(s).' : 'Se guardaron los cambios de "' + h.nombre + '".'
        });
    }
    const guardarHUnaVez = Resolucion.unaALaVez(guardarHerramienta);
    $('formHerramienta').addEventListener('submit', e => {
        e.preventDefault();
        if (modalH.estado.listo && estaDisponible($('btnGuardarHerramienta'))) guardarHUnaVez();
    });

    // ---- Herramienta: altas y bajas ----
    const mapaAj = { tipo: ['ajCantidad', 'errAjCantidad'], cantidad: ['ajCantidad', 'errAjCantidad'], motivo: ['ajMotivo', 'errAjMotivo'] };
    limpiarAlEscribir({ cantidad: mapaAj.cantidad, motivo: mapaAj.motivo });
    const modalAj = crearModal('modalAjuste', () => $('ajCantidad'));
    let ajustando = null;
    const tipoAjuste = () => $('formAjuste').querySelector('input[name="tipoAjuste"]:checked')?.value ?? '';

    function previaAjuste() {
        $('previaAjuste').textContent = ajustando ? I.textoPreviaAjuste(ajustando, tipoAjuste(), numeroDe('ajCantidad')) : '';
    }
    $('ajCantidad').addEventListener('input', previaAjuste);
    $('formAjuste').addEventListener('change', e => {
        if (e.target.name !== 'tipoAjuste') return;
        limpiarCampos({ tipo: mapaAj.tipo }, $('errAjuste'));
        previaAjuste();
    });
    // Tras un 404 o 409: los números de hoy salen de la lista recargada
    function refrescarAjuste() {
        ajustando = herramientas.find(x => x.id === ajustando?.id) ?? null;
        if (!ajustando) { modalAj.cerrar(); mostrarError(errTabla, 'Esa herramienta ya no existe.'); return; }
        $('piezasActuales').textContent = I.textoPiezasActuales(ajustando);
        previaAjuste();
    }

    function abrirAjuste(h, origen) {
        ajustando = h;
        $('formAjuste').reset();
        limpiarCampos({ cantidad: mapaAj.cantidad, motivo: mapaAj.motivo }, $('errAjuste'));
        $('modalAjusteTitulo').textContent = 'Altas y bajas de ' + h.nombre;
        $('piezasActuales').textContent = I.textoPiezasActuales(h);
        // Con número de serie es una sola pieza: no admite altas (la API lo rechaza)
        const conSerie = !!h.numeroSerie;
        $('opcionAlta').hidden = conSerie;
        $('notaSerie').hidden = !conSerie;
        const tipoInicial = conSerie ? 'Salida' : 'Entrada';
        $('formAjuste').querySelector('input[name="tipoAjuste"][value="' + tipoInicial + '"]').checked = true;
        $('ajCantidad').max = conSerie ? '1' : '100000';
        previaAjuste();
        modalAj.abrir(origen);
    }

    async function guardarAjuste() {
        const h = ajustando;
        if (!h) return;
        limpiarCampos({ cantidad: mapaAj.cantidad, motivo: mapaAj.motivo }, $('errAjuste'));
        const datos = { tipo: tipoAjuste(), cantidad: numeroDe('ajCantidad'), motivo: $('ajMotivo').value };
        const error = I.validarAjuste(h, datos);
        if (error) { marcar(mapaAj, error.campo, error.mensaje, $('errAjuste')); return; }
        await enviar({
            modal: modalAj, boton: $('btnGuardarAjuste'), regionGeneral: $('errAjuste'), mapa: mapaAj,
            // CONECTAR: en la fuente real, PUT api/Herramientas/{id}/Piezas
            accion: () => fuente.ajustarPiezas(h.id, datos),
            refrescar: refrescarAjuste,
            exito: r => (datos.tipo === 'Entrada' ? 'Alta de ' : 'Baja de ') + datos.cantidad + ' pieza(s) de "' + r.nombre + '". Ahora hay ' + r.cantidad + '.'
        });
    }
    const guardarAjUnaVez = Resolucion.unaALaVez(guardarAjuste);
    $('formAjuste').addEventListener('submit', e => {
        e.preventDefault();
        if (modalAj.estado.listo && estaDisponible($('btnGuardarAjuste'))) guardarAjUnaVez();
    });

    // ---- Material: alta y edición ----
    const mapaM = {
        codigo: ['mCodigo', 'errMCodigo'], nombre: ['mNombre', 'errMNombre'], unidadMedida: ['mUnidad', 'errMUnidad'],
        cantidadMinima: ['mMinima', 'errMMinima'], cantidadInicial: ['mInicial', 'errMInicial'], categoriaId: ['mCategoria', 'errMCategoria']
    };
    limpiarAlEscribir(mapaM);
    let editandoM = null;
    const modalM = crearModal('modalMaterial', () => editandoM ? $('mNombre') : $('mCodigo'));

    function abrirMaterial(m, origen) {
        editandoM = m;
        $('formMaterial').reset();
        limpiarCampos(mapaM, $('errMaterial'));
        $('modalMaterialTitulo').textContent = m ? 'Editar ' + m.nombre : 'Agregar material';
        $('btnGuardarMaterial').textContent = m ? 'Guardar cambios' : 'Agregar';
        // El código y la existencia no se editan: la existencia cambia con una entrada o con el consumo de una orden
        $('campoCodigo').hidden = !!m;
        $('campoInicial').hidden = !!m;
        $('mCategoria').replaceChildren(opcion('', 'Sin categoría'), ...catalogos.categorias.map(c => opcion(c.id, c.nombre)));
        $('mCodigo').value = '';
        $('mNombre').value = m?.nombre ?? '';
        $('mUnidad').value = m?.unidadMedida ?? '';
        $('mMinima').value = m ? String(m.cantidadMinima) : '0';
        $('mInicial').value = '0';
        $('mCategoria').value = m?.categoriaId != null ? String(m.categoriaId) : '';
        modalM.abrir(origen);
    }

    async function guardarMaterial() {
        limpiarCampos(mapaM, $('errMaterial'));
        const datos = { nombre: $('mNombre').value, unidadMedida: $('mUnidad').value, cantidadMinima: numeroDe('mMinima'), categoriaId: idDe('mCategoria') };
        if (!editandoM) {
            datos.codigo = $('mCodigo').value;
            datos.cantidadInicial = numeroDe('mInicial');
        }
        const error = I.validarMaterial(datos, { materiales, catalogos, creando: !editandoM, idActual: editandoM?.id ?? null });
        if (error) { marcar(mapaM, error.campo, error.mensaje, $('errMaterial')); return; }
        const id = editandoM?.id;
        await enviar({
            modal: modalM, boton: $('btnGuardarMaterial'), regionGeneral: $('errMaterial'), mapa: mapaM,
            // CONECTAR: en la fuente real, POST api/Materiales o PUT api/Materiales/{id}
            accion: () => id == null ? fuente.crearMaterial(datos) : fuente.actualizarMaterial(id, datos),
            refrescar: () => {
                if (id == null) return;
                editandoM = materiales.find(x => x.id === id) ?? null;
                if (!editandoM) { modalM.cerrar(); mostrarError(errTabla, 'Ese material ya no existe.'); }
            },
            exito: m => id == null ? 'Se agregó "' + m.nombre + '" (' + m.codigo + ').' : 'Se guardaron los cambios de "' + m.nombre + '".'
        });
    }
    const guardarMUnaVez = Resolucion.unaALaVez(guardarMaterial);
    $('formMaterial').addEventListener('submit', e => {
        e.preventDefault();
        if (modalM.estado.listo && estaDisponible($('btnGuardarMaterial'))) guardarMUnaVez();
    });

    // ---- Material: entrada ----
    const mapaEn = { cantidad: ['enCantidad', 'errEnCantidad'], observaciones: ['enObservaciones', 'errEnObservaciones'] };
    limpiarAlEscribir(mapaEn);
    const modalEn = crearModal('modalEntrada', () => $('enCantidad'));
    let entrando = null;

    function previaEntrada() {
        $('previaEntrada').textContent = entrando ? I.textoPreviaEntrada(entrando, numeroDe('enCantidad')) : '';
    }
    $('enCantidad').addEventListener('input', previaEntrada);
    function refrescarEntrada() {
        entrando = materiales.find(x => x.id === entrando?.id) ?? null;
        if (!entrando) { modalEn.cerrar(); mostrarError(errTabla, 'Ese material ya no existe.'); return; }
        $('existenciaActual').textContent = I.textoExistenciaActual(entrando);
        previaEntrada();
    }

    function abrirEntrada(m, origen) {
        entrando = m;
        $('formEntrada').reset();
        limpiarCampos(mapaEn, $('errEntrada'));
        $('modalEntradaTitulo').textContent = 'Registrar entrada de ' + m.nombre;
        $('existenciaActual').textContent = I.textoExistenciaActual(m);
        previaEntrada();
        modalEn.abrir(origen);
    }

    async function guardarEntrada() {
        const m = entrando;
        if (!m) return;
        limpiarCampos(mapaEn, $('errEntrada'));
        const datos = { cantidad: numeroDe('enCantidad'), observaciones: $('enObservaciones').value };
        const error = I.validarEntrada(m, datos);
        if (error) { marcar(mapaEn, error.campo, error.mensaje, $('errEntrada')); return; }
        await enviar({
            modal: modalEn, boton: $('btnGuardarEntrada'), regionGeneral: $('errEntrada'), mapa: mapaEn,
            // CONECTAR: en la fuente real, POST api/Materiales/{id}/Entradas
            accion: () => fuente.registrarEntrada(m.id, datos),
            refrescar: refrescarEntrada,
            exito: r => 'Entraron ' + numero(datos.cantidad) + ' ' + r.unidadMedida + ' de "' + r.nombre + '". Ahora hay ' + numero(r.cantidadDisponible) + '.'
        });
    }
    const guardarEnUnaVez = Resolucion.unaALaVez(guardarEntrada);
    $('formEntrada').addEventListener('submit', e => {
        e.preventDefault();
        if (modalEn.estado.listo && estaDisponible($('btnGuardarEntrada'))) guardarEnUnaVez();
    });

    // ---- Inicio: Herramientas, como dice el HTML ----
    pintarEncabezado();
    cargar();
})();
