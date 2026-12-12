(function () {
    // Modal "Nueva solicitud" (Views/Admin/_ModalNuevaSolicitud.cshtml), compartido por Inicio y Solicitudes.
    // Cada vista lo abre con NuevaSolicitud.abrir(alRegistrar) para recargar sus datos al guardar.
    // Las URLs vienen de los data-attributes del modal; las peticiones pasan por apiClient.
    const modalEl = document.getElementById('modalNuevaSolicitud');
    if (!modalEl) return;

    const $ = id => document.getElementById(id);
    const urls = modalEl.dataset;
    const formulario = $('formNuevaSolicitud');
    const area = $('nuevaArea');
    const edificio = $('nuevaEdificio');
    const lugar = $('nuevaLugar');
    const campoLugarOtro = $('nuevaCampoLugarOtro');
    const lugarOtro = $('nuevaLugarOtro');
    const descripcion = $('nuevaDescripcion');
    const tipoServicio = $('nuevaTipoServicio');
    const botonRegistrar = $('btnRegistrarSolicitud');
    const textoBoton = botonRegistrar.innerHTML;

    let alRegistrar = null;
    let areasCargadas = false;
    let edificiosCargados = false;

    function llenarSelect(select, lista, textoVacio) {
        select.innerHTML = '';
        select.add(new Option(textoVacio, ''));
        lista.forEach(o => select.add(new Option(o.nombre, o.id)));
    }

    const ejecucionElegida = () => formulario.querySelector('input[name="nuevaEjecucion"]:checked')?.value || '';

    function mostrarError(e) {
        $('nuevaError').textContent = e.message || 'No se pudo completar la acción.';
        $('nuevaError').classList.remove('d-none');
        delete $('nuevaError').dataset.origen;
        console.error(e);
    }

    // El aviso de que fallaron los lugares lleva "Reintentar"; al cargar bien (o al quitar el edificio) se oculta solo ese aviso,
    // no un error del registro que la persona todavía no ha leído
    function ocultarAvisoDeLugares() {
        const caja = $('nuevaError');
        if (caja.dataset.origen !== 'lugares') return;
        delete caja.dataset.origen;
        AvisoError.ocultarError(caja, lugar);
    }

    // Las áreas se piden una sola vez. El solicitante es quien inició sesión (lo pone la API)
    async function cargarAreas() {
        if (areasCargadas) return;
        area.disabled = true;
        llenarSelect(area, [], 'Cargando...');
        try {
            const lista = await apiClient.get(urls.urlAreas);
            llenarSelect(area, lista, lista.length ? 'Selecciona el área' : 'No hay áreas registradas');
            areasCargadas = true;
        } catch (e) {
            llenarSelect(area, [], 'No se pudieron cargar las áreas');
            mostrarError(e);
        } finally {
            area.disabled = false;
        }
    }

    // Los edificios también se piden una sola vez
    async function cargarEdificios() {
        if (edificiosCargados) return;
        edificio.disabled = true;
        llenarSelect(edificio, [], 'Cargando...');
        try {
            const lista = await apiClient.get(urls.urlEdificios);
            llenarSelect(edificio, lista, lista.length ? 'Selecciona el edificio' : 'No hay edificios registrados');
            edificiosCargados = true;
        } catch (e) {
            llenarSelect(edificio, [], 'No se pudieron cargar los edificios');
            mostrarError(e);
        } finally {
            edificio.disabled = false;
        }
    }

    // "Escribe el lugar" solo existe con "Otro": oculto queda deshabilitado (no se valida ni se envía)
    function mostrarOtro(visible) {
        campoLugarOtro.hidden = !visible;
        lugarOtro.disabled = !visible;
        if (!visible) lugarOtro.classList.remove('is-invalid');
    }

    const eligioOtro = () => lugar.value === FormularioSolicitud.VALOR_OTRO;

    // Lugares del edificio elegido: se piden cada vez que cambia el edificio
    let peticionLugares = null;

    async function cargarLugares() {
        // Cambiar de edificio cancela la carga anterior: una respuesta tardía del edificio anterior no pisa la lista nueva
        peticionLugares?.abort();
        peticionLugares = null;
        lugarOtro.value = '';   // lo escrito en "Otro" era de otro edificio
        mostrarOtro(false);
        lugar.classList.remove('is-invalid');

        if (!edificio.value) {
            ocultarAvisoDeLugares();
            lugar.replaceChildren(new Option('Primero selecciona el edificio', ''));
            lugar.disabled = true;
            return;
        }

        // Habilitada mientras carga, con una sola opción vacía: validar() no deja registrar sin lugar
        lugar.disabled = false;
        lugar.replaceChildren(new Option('Cargando lugares...', ''));
        peticionLugares = new AbortController();
        try {
            const lista = await apiClient.get(urls.urlLugares, { edificioId: edificio.value }, { signal: peticionLugares.signal });
            if (!Array.isArray(lista)) throw new Error('El servidor respondió algo inesperado. Intenta de nuevo.');
            lugar.replaceChildren(...FormularioSolicitud.opcionesDeLugar(lista).map(o => new Option(o.texto, o.valor)));
            // Sin lugares registrados la única opción es "Otro", ya elegida: el campo para escribirlo aparece de una vez
            mostrarOtro(eligioOtro());
            ocultarAvisoDeLugares();
        } catch (e) {
            if (e.name === 'AbortError') return;
            lugar.replaceChildren(new Option('No se pudieron cargar los lugares', ''));
            const caja = $('nuevaError');
            AvisoError.mostrarError(caja, e.message || 'No se pudieron cargar los lugares.', cargarLugares);
            caja.dataset.origen = 'lugares';
        }
    }

    function validar() {
        const campos = [
            [area, !!area.value],
            [edificio, !!edificio.value],
            [lugar, !!lugar.value],
            ...(eligioOtro() ? [[lugarOtro, lugarOtro.value.trim().length > 0]] : []),
            [descripcion, descripcion.value.trim().length > 0],
            [tipoServicio, !!ejecucionElegida()]
        ];
        campos.forEach(([el, valido]) => el.classList.toggle('is-invalid', !valido));

        const primero = campos.find(([, valido]) => !valido);
        if (primero) {
            (primero[0] === tipoServicio ? $('nuevaInterna') : primero[0]).focus();
            return false;
        }
        return true;
    }

    function actualizarContador() {
        $('nuevaContador').textContent = descripcion.value.length + ' / ' + descripcion.maxLength;
    }

    // Deja el formulario vacío (las áreas ya cargadas se conservan)
    function reiniciar() {
        formulario.reset();
        formulario.querySelectorAll('.is-invalid').forEach(el => el.classList.remove('is-invalid'));
        tipoServicio.classList.remove('is-invalid');
        $('nuevaError').classList.add('d-none');
        $('nuevaFecha').value = apiClient.fechaLarga();
        cargarLugares();   // el edificio quedó sin elegir: la lista de lugares vuelve a "Primero selecciona el edificio"
        actualizarContador();
        botonRegistrar.disabled = false;
        botonRegistrar.innerHTML = textoBoton;
        formulario.classList.remove('d-none');
        $('nuevaExito').classList.add('d-none');
    }

    area.addEventListener('change', () => area.classList.remove('is-invalid'));
    edificio.addEventListener('change', () => {
        edificio.classList.remove('is-invalid');
        cargarLugares();
    });
    lugar.addEventListener('change', () => {
        lugar.classList.remove('is-invalid');
        mostrarOtro(eligioOtro());
    });
    lugarOtro.addEventListener('input', () => lugarOtro.classList.remove('is-invalid'));
    descripcion.addEventListener('input', () => {
        descripcion.classList.remove('is-invalid');
        actualizarContador();
    });
    formulario.querySelectorAll('input[name="nuevaEjecucion"]').forEach(radio =>
        radio.addEventListener('change', () => tipoServicio.classList.remove('is-invalid')));

    formulario.addEventListener('submit', async evento => {
        evento.preventDefault();
        $('nuevaError').classList.add('d-none');
        if (!validar()) return;

        botonRegistrar.disabled = true;
        botonRegistrar.textContent = 'Registrando...';
        try {
            const creada = await apiClient.post(urls.urlCrear, {
                areaId: Number(area.value),
                edificioId: Number(edificio.value),
                ...FormularioSolicitud.datosDelLugar(lugar.value, lugarOtro.value),
                descripcion: descripcion.value.trim(),
                ejecucion: ejecucionElegida()
            });

            $('nuevaFolio').textContent = creada.folio;
            formulario.classList.add('d-none');
            $('nuevaExito').classList.remove('d-none');
            if (alRegistrar) alRegistrar(creada.folio);
        } catch (e) {
            mostrarError(e);
            // El lugar elegido ya no está (se desactivó o se movió): la lista se recarga sin él y el error sigue a la vista
            if (FormularioSolicitud.esErrorDeLugar(e.message)) cargarLugares();
            botonRegistrar.disabled = false;
            botonRegistrar.innerHTML = textoBoton;
        }
    });

    $('btnRegistrarOtra').addEventListener('click', () => {
        reiniciar();
        area.focus();
    });

    // Foco en el primer campo cuando termina la animación del modal
    modalEl.addEventListener('shown.bs.modal', () => area.focus());

    window.NuevaSolicitud = {
        abrir(callbackAlRegistrar) {
            alRegistrar = callbackAlRegistrar || null;
            reiniciar();
            bootstrap.Modal.getOrCreateInstance(modalEl).show();
            cargarAreas();
            cargarEdificios();
        }
    };
})();
