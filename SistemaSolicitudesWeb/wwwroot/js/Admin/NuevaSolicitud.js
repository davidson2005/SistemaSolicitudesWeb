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
        console.error(e);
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

    function validar() {
        const campos = [
            [area, !!area.value],
            [edificio, !!edificio.value],
            [lugar, lugar.value.trim().length > 0],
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
        actualizarContador();
        botonRegistrar.disabled = false;
        botonRegistrar.innerHTML = textoBoton;
        formulario.classList.remove('d-none');
        $('nuevaExito').classList.add('d-none');
    }

    area.addEventListener('change', () => area.classList.remove('is-invalid'));
    edificio.addEventListener('change', () => edificio.classList.remove('is-invalid'));
    lugar.addEventListener('input', () => lugar.classList.remove('is-invalid'));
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
                lugarFalla: lugar.value.trim(),
                descripcion: descripcion.value.trim(),
                ejecucion: ejecucionElegida()
            });

            $('nuevaFolio').textContent = creada.folio;
            formulario.classList.add('d-none');
            $('nuevaExito').classList.remove('d-none');
            if (alRegistrar) alRegistrar(creada.folio);
        } catch (e) {
            mostrarError(e);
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
