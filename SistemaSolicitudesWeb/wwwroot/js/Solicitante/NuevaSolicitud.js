(function () {
    // "Nueva solicitud": la validación visible usa :user-invalid (el error sale después de que la persona interactúa;
    // Chrome y Edge 120 o más nuevos, el mínimo que se soporta); este script mantiene aria-invalid y aria-describedby al día
    // y envía por /Proxy/Solicitudes.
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

    // required acepta solo espacios: se exige texto de verdad (los mensajes son los de SolicitudDtos.cs)
    FormularioSolicitud.exigirTexto($('lugarFalla'), 'Escribe el lugar de la falla (aula, laboratorio, pasillo...).');
    FormularioSolicitud.exigirTexto(descripcion, 'Describe el servicio solicitado o la falla a reparar.');

    // Los dos radios son un solo campo: cuando uno cambia, el estado del otro también, por eso se sincronizan juntos
    const radios = [...formulario.elements.ejecucion];
    const campos = [edificio, $('lugarFalla'), descripcion];
    [...campos, ...radios].forEach(c => c.setAttribute('aria-invalid', 'false'));
    campos.forEach(c => ['blur', 'input', 'change', 'invalid'].forEach(e => c.addEventListener(e, () => sincronizar(c))));
    radios.forEach(r => ['blur', 'change', 'invalid'].forEach(e => r.addEventListener(e, () => radios.forEach(sincronizar))));

    // Edificios: se piden al abrir la pantalla y otra vez si la persona pulsa "Reintentar"
    const errEdificioTexto = $('errEdificioTexto');
    const TEXTO_ERR_EDIFICIO = errEdificioTexto.textContent;

    let peticionEdificios = null;

    async function cargarEdificios() {
        // Un reintento cancela la petición anterior: si ésta fallara tarde, no pisaría una lista que ya cargó
        peticionEdificios?.abort();
        peticionEdificios = new AbortController();
        edificio.replaceChildren(new Option('Cargando edificios...', ''));
        try {
            const lista = await apiClient.get('/Proxy/Catalogos/Edificios', null, { signal: peticionEdificios.signal });
            if (!Array.isArray(lista)) throw new Error('El servidor respondió algo inesperado. Intenta de nuevo.');
            edificio.replaceChildren(new Option(lista.length ? 'Selecciona el edificio' : 'No hay edificios registrados', ''));
            lista.forEach(e => edificio.add(new Option(e.nombre, e.id)));
            errEdificioTexto.textContent = TEXTO_ERR_EDIFICIO;
            // Si lo que se reintentó era esta carga, el foco que estaba en "Reintentar" pasa a la lista
            AvisoError.ocultarError(errorEnvio, edificio);
        } catch (e) {
            if (e.name === 'AbortError') return;
            edificio.replaceChildren(new Option('No se pudieron cargar los edificios', ''));
            // Sin lista, "Selecciona el edificio" sería engañoso: el error del campo dice qué pasó
            errEdificioTexto.textContent = 'No se pudieron cargar los edificios. Pulsa Reintentar.';
            AvisoError.mostrarError(errorEnvio, e.message || 'No se pudieron cargar los edificios.', cargarEdificios);
        }
    }

    descripcion.addEventListener('input', () => {
        $('contador').textContent = descripcion.value.length + ' de ' + descripcion.maxLength + ' caracteres';
    });

    formulario.addEventListener('submit', async evento => {
        evento.preventDefault();
        AvisoError.ocultarError(errorEnvio);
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
            AvisoError.mostrarError(errorEnvio, e.message || 'No se pudo enviar la solicitud.');
            boton.disabled = false;
            boton.textContent = textoBoton;
            // Deshabilitar el botón con el foco lo perdió (cayó a <body>): se devuelve para poder corregir y reenviar con teclado,
            // pero se mira AHORA, cuando llega el error: quien ya se movió a otro campo mientras se enviaba no debe perder su lugar
            // (y una barra espaciadora escribiendo en ese campo no debe disparar el envío)
            if (document.activeElement === document.body || document.activeElement === boton) boton.focus();
            errorEnvio.scrollIntoView({ block: 'nearest' });
            return;
        }
        // La solicitud ya existe: ir a la lista aunque la respuesta no traiga folio (el botón sigue deshabilitado: no se reenvía)
        window.location.href = FormularioSolicitud.urlTrasCrear(raiz.dataset.urlMisSolicitudes, creada);
    });

    cargarEdificios();
})();
