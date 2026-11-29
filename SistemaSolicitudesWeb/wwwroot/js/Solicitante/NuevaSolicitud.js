(function () {
    // "Nueva solicitud": la validación visible usa :user-invalid (el error sale después de que la persona interactúa);
    // este script mantiene aria-invalid y aria-describedby al día y envía por /Proxy/Solicitudes.
    const raiz = document.getElementById('vistaNuevaSolicitud');
    if (!raiz) return;

    const $ = id => document.getElementById(id);
    const formulario = $('formNueva');
    const edificio = $('edificio');
    const descripcion = $('descripcion');
    const boton = $('btnEnviar');
    const errorEnvio = $('errorEnvio');
    const textoBoton = boton.textContent;

    // aria-invalid y la lista de describedby siguen al estado visual (:user-invalid); el texto del error solo se lee mientras se muestra
    function sincronizar(campo) {
        const idError = campo.dataset.error;
        if (!idError) return;
        const invalido = campo.matches(':user-invalid');
        campo.setAttribute('aria-invalid', String(invalido));
        const ids = (campo.getAttribute('aria-describedby') || '').split(/\s+/).filter(id => id && id !== idError);
        if (invalido) ids.push(idError);
        if (ids.length) campo.setAttribute('aria-describedby', ids.join(' '));
        else campo.removeAttribute('aria-describedby');
    }

    // required acepta solo espacios: se exige texto de verdad (los mensajes son los mismos de la API)
    FormularioSolicitud.exigirTexto($('lugarFalla'), 'Escribe el lugar de la falla (aula, laboratorio, pasillo...).');
    FormularioSolicitud.exigirTexto(descripcion, 'Describe la falla que quieres reportar.');

    const campos = [edificio, $('lugarFalla'), descripcion];
    campos.forEach(c => c.setAttribute('aria-invalid', 'false'));
    campos.forEach(c => ['blur', 'input', 'change', 'invalid'].forEach(e => c.addEventListener(e, () => sincronizar(c))));

    // Edificios: se piden una sola vez al abrir la pantalla
    async function cargarEdificios() {
        try {
            const lista = await apiClient.get('/Proxy/Catalogos/Edificios');
            edificio.replaceChildren(new Option(lista.length ? 'Selecciona el edificio' : 'No hay edificios registrados', ''));
            lista.forEach(e => edificio.add(new Option(e.nombre, e.id)));
        } catch (e) {
            edificio.replaceChildren(new Option('No se pudieron cargar los edificios', ''));
            mostrarError(e.message);
        }
    }

    function mostrarError(mensaje) {
        errorEnvio.textContent = mensaje || 'No se pudo enviar la solicitud.';
        errorEnvio.classList.remove('d-none');
    }

    descripcion.addEventListener('input', () => {
        $('contador').textContent = descripcion.value.length + ' de ' + descripcion.maxLength + ' caracteres';
    });

    formulario.addEventListener('submit', async evento => {
        evento.preventDefault();
        errorEnvio.classList.add('d-none');
        boton.disabled = true;
        boton.textContent = 'Enviando...';

        let creada;
        try {
            creada = await apiClient.post('/Proxy/Solicitudes', {
                edificioId: Number(edificio.value),
                lugarFalla: $('lugarFalla').value.trim(),
                descripcion: descripcion.value.trim(),
                ejecucion: formulario.elements.ejecucion.value
            });
        } catch (e) {
            // Un error de la API (por ejemplo el límite de solicitudes abiertas) se muestra y el formulario queda editable
            mostrarError(e.message);
            boton.disabled = false;
            boton.textContent = textoBoton;
            errorEnvio.scrollIntoView({ block: 'nearest' });
            return;
        }
        // La solicitud ya existe: ir a la lista aunque la respuesta no traiga folio (el botón sigue deshabilitado: no se reenvía)
        window.location.href = FormularioSolicitud.urlTrasCrear(raiz.dataset.urlMisSolicitudes, creada);
    });

    cargarEdificios();
})();
