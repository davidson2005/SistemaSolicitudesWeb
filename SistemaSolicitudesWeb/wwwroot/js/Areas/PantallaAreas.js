(function () {
    // "Áreas y jefes" del SUPER_ADMIN: tabla con el árbol de áreas, agregar (área o subárea) y editar en un modal, y elegir jefe en
    // otro. Sin conectar todavía: los datos vienen de FuenteAreas (fuenteAreas.js), con la forma del cliente de la API.
    // Todo texto se escribe con textContent.
    const raiz = document.getElementById('vistaAreas');
    if (!raiz) return;

    // Una visita anterior a esta pantalla (Navegacion.js reemplaza el contenido sin recargar) no debe escribir en la nueva
    window.__areasCancelar?.();
    let vigente = true;
    window.__areasCancelar = () => { vigente = false; };
    const sigue = () => vigente && raiz.isConnected;

    const $ = id => raiz.querySelector('#' + id);
    const A = window.Areas;
    const fuente = window.FuenteAreas.crear();

    let areas = [];
    let edificios = [];
    let usuarios = [];
    let texto = '';
    let soloSinJefe = false;

    const cuerpo = $('cuerpoAreas');
    const avisoResultado = $('avisoResultado');
    const errTabla = $('errTabla');
    const tabla = raiz.querySelector('.Sol-Tabla');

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

    const areaDe = id => areas.find(a => a.id === id) ?? null;
    const contexto = () => ({ areas, edificios, usuarios });

    // ---- Tabla ----
    function celda(etiqueta, contenido) {
        const td = document.createElement('td');
        td.setAttribute('role', 'cell');
        td.dataset.etiqueta = etiqueta;
        td.textContent = contenido;
        return td;
    }

    function boton(etiquetaVisible, clase, etiqueta, accion) {
        const b = document.createElement('button');
        b.type = 'button';
        b.className = 'btn btn-sm Sol-Boton ' + clase;
        b.textContent = etiquetaVisible;
        b.setAttribute('aria-label', etiqueta); // varios "Editar" en la tabla: el nombre del área los distingue
        b.dataset.accion = accion;
        return b;
    }

    function fila({ area, nivel, ruta }) {
        const tr = document.createElement('tr');
        tr.setAttribute('role', 'row');
        tr.dataset.id = String(area.id);

        // Sin filtrar: árbol con sangría (y "Nivel N" para quien no la ve). Filtrando: la ruta completa, porque falta el contexto
        const th = document.createElement('th');
        th.scope = 'row';
        th.setAttribute('role', 'rowheader');
        if (texto.trim() || soloSinJefe) {
            th.textContent = [...ruta, area.nombre].join(' › ');
        } else {
            th.style.setProperty('--ar-nivel', String(nivel - 1));
            th.dataset.nivel = String(nivel);
            th.classList.add('Ar-Nombre');
            const nombre = document.createElement('span');
            nombre.textContent = area.nombre;
            const nivelOculto = document.createElement('span');
            nivelOculto.className = 'visually-hidden';
            nivelOculto.textContent = ', nivel ' + nivel;
            th.append(nombre, nivelOculto);
        }

        const acciones = document.createElement('div');
        acciones.className = 'Ar-Acciones';
        acciones.append(
            boton('Editar', 'btn-outline-primary', 'Editar ' + area.nombre, 'editar'),
            boton('Jefe', 'btn-outline-secondary', 'Elegir jefe de ' + area.nombre, 'jefe'),
            boton('Agregar subárea', 'btn-outline-secondary', 'Agregar subárea a ' + area.nombre, 'subarea'));
        const tdAcciones = document.createElement('td');
        tdAcciones.setAttribute('role', 'cell');
        tdAcciones.dataset.etiqueta = 'Acciones';
        tdAcciones.append(acciones);

        tr.append(
            th,
            celda('Área superior', ruta.length ? ruta[ruta.length - 1] : 'Ninguna (principal)'),
            celda('Jefe', textoJefe(area)),
            celda('Edificio', area.edificio ?? 'Sin edificio'),
            celda('Personas', String(area.personas)),
            tdAcciones);
        return tr;
    }

    // Sin jefe propio, aprueba el jefe del área superior más cercana que lo tenga (como en la API)
    function textoJefe(area) {
        if (area.jefe) return area.jefe;
        const quien = A.quienAprueba(areas, area.id);
        return quien ? 'Sin jefe propio (aprueba ' + quien.jefe + ', de ' + quien.area.nombre + ')' : 'Sin jefe: nadie aprueba sus solicitudes';
    }

    function pintar() {
        const filas = A.ordenarArbol(areas);
        const visibles = A.filtrar(filas, texto, { soloSinQuienApruebe: soloSinJefe, areas });
        cuerpo.replaceChildren(...visibles.map(fila));
        const sinQuien = areas.filter(a => A.quienAprueba(areas, a.id) === null).length;
        $('btnSinJefe').textContent = 'Sin quien apruebe (' + sinQuien + ')';
        $('estadoTabla').textContent = filas.length === 0 ? 'Todavía no hay áreas.'
            : soloSinJefe && !texto.trim() ? 'Todas las áreas tienen quien apruebe sus solicitudes.' : 'No hay áreas con esa búsqueda.';
        $('estadoTabla').classList.toggle('d-none', visibles.length > 0);
        $('resumenAreas').textContent = A.textoResumen(visibles.length, filas.length);
    }

    const botonDe = (id, accion) => cuerpo.querySelector('tr[data-id="' + id + '"] [data-accion="' + accion + '"]');

    let peticion = 0; // una carga que llega tarde (un "Reintentar" y la recarga tras guardar) no pinta sobre la más nueva
    async function cargar() {
        const mia = ++peticion;
        try {
            // CONECTAR: GET api/Areas, GET api/CatalogosAdmin/edificios y GET api/Usuarios (candidatos a jefe)
            const [listaAreas, listaEdificios, listaUsuarios] = await Promise.all([fuente.listar(), fuente.edificios(), fuente.usuarios()]);
            if (!sigue() || mia !== peticion) return false;
            areas = listaAreas;
            edificios = listaEdificios;
            usuarios = listaUsuarios;
            pintar();
            disponible($('btnAgregarArea'), true);
            AvisoError.ocultarError($('avisoError'), $('buscarArea'));
            return true;
        } catch (e) {
            if (!sigue() || mia !== peticion) return false;
            $('estadoTabla').classList.add('d-none');
            AvisoError.mostrarError($('avisoError'), e.message || 'No se pudieron cargar las áreas.', cargar);
            return false;
        }
    }

    $('buscarArea').addEventListener('input', e => { texto = e.target.value; pintar(); });
    $('btnSinJefe').addEventListener('click', () => {
        soloSinJefe = !soloSinJefe;
        $('btnSinJefe').setAttribute('aria-pressed', String(soloSinJefe));
        pintar();
    });

    // Un solo escuchador para las acciones de todas las filas
    cuerpo.addEventListener('click', e => {
        const b = e.target.closest('button[data-accion]');
        if (!b || !estaDisponible(b) || !A.esClicSimple(e)) return;
        const area = areaDe(Number(b.closest('tr').dataset.id));
        if (!area) return;
        if (b.dataset.accion === 'editar') abrirModalArea({ editar: area, boton: b });
        else if (b.dataset.accion === 'subarea') abrirModalArea({ padreId: area.id, boton: b });
        else if (b.dataset.accion === 'jefe') abrirModalJefe(area, b);
    });

    // ---- Modal de agregar y editar ----
    const modalAreaEl = $('modalArea');
    const modalArea = () => bootstrap.Modal.getOrCreateInstance(modalAreaEl); // bootstrap se carga al final del layout
    const formArea = $('formArea');
    const campos = { nombre: ['aNombre', 'errNombreArea'], edificioId: ['aEdificio', 'errEdificioArea'], areaPadreId: ['aPadre', 'errPadre'] };
    let editando = null;
    let disparadorArea = null;
    let guardandoArea = false;
    let areaLista = false; // hasta shown.bs.modal Bootstrap ignora hide(); durante el cierre no se acepta otro envío

    function limpiarErroresArea() {
        limpiarError($('errArea'));
        for (const [control, mensaje] of Object.values(campos)) {
            $(control).removeAttribute('aria-invalid');
            $(control).classList.remove('is-invalid');
            $(mensaje).textContent = '';
        }
    }

    function marcar(campo, mensaje, region) {
        const par = campos[campo];
        if (!par) { mostrarError(region, mensaje); region.focus(); return; }
        $(par[0]).setAttribute('aria-invalid', 'true');
        $(par[0]).classList.add('is-invalid');
        $(par[1]).textContent = mensaje;
        $(par[0]).focus();
    }

    for (const [control, mensaje] of Object.values(campos)) {
        const limpiar = () => {
            $(control).removeAttribute('aria-invalid');
            $(control).classList.remove('is-invalid');
            $(mensaje).textContent = '';
        };
        $(control).addEventListener('input', limpiar);
        $(control).addEventListener('change', limpiar);
    }

    function abrirModalArea({ editar = null, padreId = null, boton: origen }) {
        limpiarAviso();
        limpiarError(errTabla);
        editando = editar;
        disparadorArea = origen;
        formArea.reset();
        limpiarErroresArea();

        const padre = editar ? null : areaDe(padreId);
        $('modalAreaTitulo').textContent = editar ? 'Editar ' + editar.nombre : padre ? 'Agregar subárea a ' + padre.nombre : 'Agregar área';
        $('btnGuardarArea').textContent = editar ? 'Guardar cambios' : 'Agregar';

        // Área superior: todas menos esta y sus subáreas (no puede quedar dentro de sí misma), con sangría por nivel
        $('aPadre').replaceChildren(opcion('', 'Ninguna (área principal)'),
            ...A.opcionesDePadre(areas, editar?.id ?? null).map(f => opcion(f.area.id, '  '.repeat(f.nivel - 1) + f.area.nombre)));
        // Con datos rotos (un ciclo) el área superior actual puede no estar entre las opciones: se ofrece igual, para que editar
        // solo el nombre no la mueva sin querer (la API no revisa el árbol si el área superior no cambia)
        if (editar?.areaPadreId != null && ![...$('aPadre').options].some(o => o.value === String(editar.areaPadreId))) {
            const actual = areaDe(editar.areaPadreId);
            $('aPadre').append(opcion(editar.areaPadreId, (actual?.nombre ?? 'Área ' + editar.areaPadreId) + ' (actual)'));
        }
        $('ayudaPadre').textContent = editar
            ? 'Sin área superior, es un área principal. No aparecen esta área ni sus subáreas: no puede quedar dentro de sí misma.'
            : 'Sin área superior, es un área principal.';
        $('aEdificio').replaceChildren(opcion('', 'Sin edificio'), ...edificios.map(e => opcion(e.id, e.nombre)));

        $('aNombre').value = editar?.nombre ?? '';
        $('aPadre').value = String(editar ? editar.areaPadreId ?? '' : padreId ?? '');
        // Una subárea nueva nace en el edificio de su área superior (se puede cambiar)
        const edificio = editar ? editar.edificioId : padre?.edificioId;
        $('aEdificio').value = edificio != null ? String(edificio) : '';

        areaLista = false;
        modalArea().show();
    }

    modalAreaEl.addEventListener('shown.bs.modal', () => { areaLista = true; $('aNombre').focus(); });
    modalAreaEl.addEventListener('hide.bs.modal', e => {
        if (guardandoArea) e.preventDefault();
        else areaLista = false;
    });
    modalAreaEl.addEventListener('hidden.bs.modal', () => {
        A.primeroVisible(disparadorArea, tabla, $('btnAgregarArea'))?.focus();
        disparadorArea = null;
        editando = null;
    });

    // Hasta que cargue (o si falló la carga) no hay áreas ni edificios para elegir
    disponible($('btnAgregarArea'), false);
    $('btnAgregarArea').addEventListener('click', e => { if (estaDisponible(e.currentTarget)) abrirModalArea({ boton: e.currentTarget }); });

    async function guardarArea() {
        limpiarErroresArea();
        const datos = {
            nombre: $('aNombre').value,
            edificioId: $('aEdificio').value ? Number($('aEdificio').value) : null,
            areaPadreId: $('aPadre').value ? Number($('aPadre').value) : null
        };
        const idActual = editando?.id ?? null;
        const error = A.validar(datos, { ...contexto(), idActual });
        if (error) { marcar(error.campo, error.mensaje, $('errArea')); return; }

        guardandoArea = true;
        disponible($('btnGuardarArea'), false);
        try {
            // CONECTAR: en la fuente real, POST api/Areas o PUT api/Areas/{id}
            const guardada = idActual == null ? await fuente.crear(datos) : await fuente.actualizar(idActual, datos);
            if (!sigue()) return;
            await cargar();
            if (!sigue()) return;
            guardandoArea = false;
            areaLista = false;
            anunciar(idActual == null ? 'Se agregó el área "' + guardada.nombre + '".' : 'Se guardaron los cambios de "' + guardada.nombre + '".');
            // Si la búsqueda la esconde, el foco va a la tabla
            disparadorArea = botonDe(guardada.id, 'editar') ?? tabla;
            modalArea().hide();
        } catch (e) {
            if (!sigue()) return;
            marcar(e.campo, e.message || 'No se pudo guardar.', $('errArea'));
            // Otro administrador cambió el árbol o el área ya no existe: se recarga para validar con lo que hay ahora
            if (Resolucion.debeRecargar(e.status)) cargar();
        } finally {
            guardandoArea = false;
            disponible($('btnGuardarArea'), true);
        }
    }

    const guardarAreaUnaVez = Resolucion.unaALaVez(guardarArea);
    formArea.addEventListener('submit', e => {
        e.preventDefault();
        if (areaLista && estaDisponible($('btnGuardarArea'))) guardarAreaUnaVez();
    });

    // ---- Modal del jefe ----
    const modalJefeEl = $('modalJefe');
    const modalJefe = () => bootstrap.Modal.getOrCreateInstance(modalJefeEl);
    const formJefe = $('formJefe');
    let areaDelJefe = null;
    let disparadorJefe = null;
    let guardandoJefe = false;
    let jefeListo = false;

    const elegido = () => {
        const marcado = formJefe.querySelector('input[name="jefe"]:checked');
        return marcado && marcado.value ? Number(marcado.value) : null;
    };

    function radio(valor, etiquetaPrincipal, detalle, marcado) {
        const etiqueta = document.createElement('label');
        etiqueta.className = 'Ar-Candidato';
        const entrada = document.createElement('input');
        entrada.type = 'radio';
        entrada.name = 'jefe';
        entrada.className = 'form-check-input';
        entrada.value = valor;
        entrada.checked = marcado;
        const textoPrincipal = document.createElement('span');
        textoPrincipal.className = 'fw-semibold';
        textoPrincipal.textContent = etiquetaPrincipal;
        const textoDetalle = document.createElement('span');
        textoDetalle.className = 'text-muted small';
        textoDetalle.textContent = detalle;
        const textos = document.createElement('span');
        textos.className = 'Ar-Candidato-Texto';
        textos.append(textoPrincipal, textoDetalle);
        etiqueta.append(entrada, textos);
        return etiqueta;
    }

    // Aviso, no error: la API no exige el rol, pero sin "Jefe de área" la persona no tiene la pantalla "Por aprobar"
    // La región role=status siempre está en la página: el recuadro se pone y se quita dentro para que se anuncie
    function revisarRol() {
        const persona = usuarios.find(u => u.id === elegido());
        if (persona && persona.rolId !== A.ROL_JEFE_AREA) {
            const caja = document.createElement('p');
            caja.className = 'alert alert-info small m-0';
            caja.textContent = A.nombreCompleto(persona) + ' tiene el rol "' + A.textoRol(persona.rolId) +
                '". Para aprobar solicitudes en "Por aprobar" necesita el rol "Jefe de área" (se cambia en Usuarios).';
            $('avisoRol').replaceChildren(caja);
        } else {
            $('avisoRol').replaceChildren();
        }
    }

    function abrirModalJefe(area, origen) {
        limpiarAviso();
        limpiarError(errTabla);
        limpiarError($('errJefe'));
        areaDelJefe = area;
        disparadorJefe = origen;
        $('modalJefeTitulo').textContent = 'Jefe de ' + area.nombre;
        $('leyendaJefe').textContent = '¿Quién es el jefe de ' + area.nombre + '?';

        const lista = A.candidatos(area.id, contexto());
        // Sin jefe propio aprueba el del área superior más cercana que lo tenga
        const superior = area.areaPadreId != null ? A.quienAprueba(areas, area.areaPadreId) : null;
        const sinJefe = superior
            ? 'Aprobará ' + superior.jefe + ', jefe de ' + superior.area.nombre + '.'
            : 'Nadie aprobará las solicitudes de esta área hasta que se elija uno.';
        $('listaCandidatos').replaceChildren(
            radio('', 'Sin jefe propio', sinJefe, area.jefeId == null),
            ...lista.map(u => radio(String(u.id), A.nombreCompleto(u), A.textoRol(u.rolId) + ' · ' + (areaDe(u.areaId)?.nombre ?? 'Sin área'), u.id === area.jefeId)));
        $('sinCandidatos').hidden = lista.length > 0;
        // Datos viejos: el jefe actual ya no es candidato (inactivo o de otra área). Se dice y nada queda marcado: hay que elegir
        const actualFuera = area.jefeId != null && !lista.some(u => u.id === area.jefeId);
        $('jefeActual').hidden = !actualFuera;
        $('jefeActual').textContent = actualFuera
            ? 'Jefe actual: ' + (area.jefe ?? 'desconocido') + '. Ya no puede serlo (está inactivo o pertenece a otra área): elige otra opción.'
            : '';
        revisarRol();

        jefeListo = false;
        modalJefe().show();
    }

    formJefe.addEventListener('change', e => { if (e.target.name === 'jefe') { limpiarError($('errJefe')); revisarRol(); } });

    modalJefeEl.addEventListener('shown.bs.modal', () => {
        jefeListo = true;
        (formJefe.querySelector('input[name="jefe"]:checked') ?? formJefe.querySelector('input[name="jefe"]'))?.focus();
    });
    modalJefeEl.addEventListener('hide.bs.modal', e => {
        if (guardandoJefe) e.preventDefault();
        else jefeListo = false;
    });
    modalJefeEl.addEventListener('hidden.bs.modal', () => {
        A.primeroVisible(disparadorJefe, tabla, $('btnAgregarArea'))?.focus();
        disparadorJefe = null;
        areaDelJefe = null;
    });

    async function guardarJefe() {
        const area = areaDelJefe;
        if (!area) return;
        limpiarError($('errJefe'));
        // Sin nada marcado (el jefe actual ya no es candidato) no se envía: guardar quitaría al jefe sin que nadie lo eligiera
        if (!formJefe.querySelector('input[name="jefe"]:checked')) {
            mostrarError($('errJefe'), 'Elige una opción: una persona o "Sin jefe propio".');
            $('errJefe').focus();
            return;
        }
        const jefeId = elegido();
        const error = A.validarJefe(area.id, jefeId, contexto());
        if (error) { mostrarError($('errJefe'), error.mensaje); $('errJefe').focus(); return; }

        guardandoJefe = true;
        disponible($('btnGuardarJefe'), false);
        try {
            // CONECTAR: en la fuente real, PUT api/Areas/{id}/Jefe { jefeId }
            const guardada = await fuente.asignarJefe(area.id, jefeId);
            if (!sigue()) return;
            await cargar();
            if (!sigue()) return;
            guardandoJefe = false;
            jefeListo = false;
            // Sin género: "quedó a cargo de" sirve para cualquier persona
            anunciar(guardada.jefe ? guardada.jefe + ' quedó a cargo de "' + guardada.nombre + '".' : '"' + guardada.nombre + '" queda sin jefe.');
            disparadorJefe = botonDe(guardada.id, 'jefe') ?? tabla;
            modalJefe().hide();
        } catch (e) {
            if (!sigue()) return;
            mostrarError($('errJefe'), e.message || 'No se pudo guardar el jefe.');
            $('errJefe').focus();
            if (Resolucion.debeRecargar(e.status)) cargar();
        } finally {
            guardandoJefe = false;
            disponible($('btnGuardarJefe'), true);
        }
    }

    const guardarJefeUnaVez = Resolucion.unaALaVez(guardarJefe);
    formJefe.addEventListener('submit', e => {
        e.preventDefault();
        if (jefeListo && estaDisponible($('btnGuardarJefe'))) guardarJefeUnaVez();
    });

    // ---- Inicio ----
    cargar();
})();
