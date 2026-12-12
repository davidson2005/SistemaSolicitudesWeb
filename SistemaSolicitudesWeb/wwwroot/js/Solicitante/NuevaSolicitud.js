(function () {
    // "Nueva solicitud": la validación visible usa :user-invalid (el error sale después de que la persona interactúa;
    // Chrome y Edge 120 o más nuevos, el mínimo que se soporta); este script mantiene aria-invalid y aria-describedby al día
    // y envía por /Proxy/Solicitudes.
    const raiz = document.getElementById('vistaNuevaSolicitud');
    if (!raiz) return;

    const $ = id => document.getElementById(id);
    const formulario = $('formNueva');
    const edificio = $('edificio');
    // let: cada cambio de edificio los reemplaza por copias nuevas (ver renovar)
    let lugar = $('lugar');
    const campoLugarOtro = $('campoLugarOtro');
    let lugarOtro = $('lugarOtro');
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

    function vigilar(campo) {
        campo.setAttribute('aria-invalid', 'false');
        ['blur', 'input', 'change', 'invalid'].forEach(e => campo.addEventListener(e, () => sincronizar(campo)));
    }

    // required acepta solo espacios: se exige texto de verdad (los mensajes son los de SolicitudService.cs)
    const TEXTO_FALTA_LUGAR = 'Escribe el lugar de la falla (aula, laboratorio, pasillo...).';
    FormularioSolicitud.exigirTexto(descripcion, 'Describe el servicio solicitado o la falla a reparar.');

    // Los dos radios son un solo campo: cuando uno cambia, el estado del otro también, por eso se sincronizan juntos
    const radios = [...formulario.elements.ejecucion];
    radios.forEach(r => r.setAttribute('aria-invalid', 'false'));
    [edificio, descripcion].forEach(vigilar);
    radios.forEach(r => ['blur', 'change', 'invalid'].forEach(e => r.addEventListener(e, () => radios.forEach(sincronizar))));

    // El lugar y "Escribe el lugar" se preparan aquí y otra vez cada vez que se renuevan
    function prepararLugar() {
        vigilar(lugar);
        lugar.addEventListener('change', () => mostrarOtro(lugar.value === FormularioSolicitud.VALOR_OTRO));
    }

    function prepararOtro() {
        vigilar(lugarOtro);
        FormularioSolicitud.exigirTexto(lugarOtro, TEXTO_FALTA_LUGAR);
    }

    // El navegador recuerda que la persona ya tocó un campo (eso activa :user-invalid) y solo lo olvida al reiniciar todo el
    // formulario: sin esto, al cambiar de edificio la lista nueva saldría en rojo antes de que la persona la toque.
    // Un elemento nuevo con los mismos atributos (id incluido), sin hijos ni eventos, empieza sin tocar. cloneNode no sirve:
    // al clonar, el navegador copia también la marca de "ya tocado"
    function renovar(campo) {
        const nuevo = document.createElement(campo.localName);
        for (const { name, value } of campo.attributes) nuevo.setAttribute(name, value);
        campo.replaceWith(nuevo);
        return nuevo;
    }

    prepararLugar();
    prepararOtro();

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
            // La lista nueva no tiene edificio elegido: los lugares vuelven a "Primero selecciona el edificio"
            cargarLugares();
        } catch (e) {
            if (e.name === 'AbortError') return;
            edificio.replaceChildren(new Option('No se pudieron cargar los edificios', ''));
            // Sin lista, "Selecciona el edificio" sería engañoso: el error del campo dice qué pasó
            errEdificioTexto.textContent = 'No se pudieron cargar los edificios. Pulsa Reintentar.';
            AvisoError.mostrarError(errorEnvio, e.message || 'No se pudieron cargar los edificios.', cargarEdificios);
            delete errorEnvio.dataset.origen;
        }
    }

    // "Escribe el lugar" solo existe con "Otro": oculto queda deshabilitado, y disabled lo saca de la validación y del envío
    function mostrarOtro(visible) {
        campoLugarOtro.hidden = !visible;
        lugarOtro.disabled = !visible;
    }

    // Lugares del edificio elegido: se piden cada vez que cambia el edificio y otra vez si la persona pulsa "Reintentar"
    const errLugarTexto = $('errLugarTexto');
    const TEXTO_ERR_LUGAR = errLugarTexto.textContent;

    let peticionLugares = null;

    // La misma caja muestra los errores del envío: al cargar bien los lugares (o al quitar el edificio) se oculta solo el aviso
    // de que fallaron los lugares, no un error del envío que la persona todavía no ha leído
    function ocultarAvisoDeLugares(destino) {
        if (errorEnvio.dataset.origen !== 'lugares') return;
        delete errorEnvio.dataset.origen;
        AvisoError.ocultarError(errorEnvio, destino);
    }

    async function cargarLugares() {
        // Cambiar de edificio cancela la carga anterior: una respuesta tardía del edificio anterior no pisa la lista nueva
        peticionLugares?.abort();
        peticionLugares = null;
        // Lista y "Otro" nuevos, sin tocar: lo elegido o escrito era de otro edificio
        lugar = renovar(lugar);
        prepararLugar();
        lugarOtro = renovar(lugarOtro);
        prepararOtro();
        mostrarOtro(false);
        errLugarTexto.textContent = TEXTO_ERR_LUGAR;

        if (!edificio.value) {
            // Sin edificio no hay lugares que reintentar: un "Reintentar" que quedara a la vista no haría nada
            ocultarAvisoDeLugares(edificio);
            lugar.replaceChildren(new Option('Primero selecciona el edificio', ''));
            lugar.disabled = true;
            return;
        }

        // Habilitada mientras carga, con una sola opción vacía: required impide enviar sin lugar en lugar de saltarse la lista
        lugar.disabled = false;
        lugar.replaceChildren(new Option('Cargando lugares...', ''));
        peticionLugares = new AbortController();
        try {
            const lista = await apiClient.get('/Proxy/Catalogos/Edificios/' + encodeURIComponent(edificio.value) + '/Lugares', null,
                { signal: peticionLugares.signal });
            if (!Array.isArray(lista)) throw new Error('El servidor respondió algo inesperado. Intenta de nuevo.');
            lugar.replaceChildren(...FormularioSolicitud.opcionesDeLugar(lista).map(o => new Option(o.texto, o.valor)));
            // Sin lugares registrados la única opción es "Otro", ya elegida: el campo para escribirlo aparece de una vez
            mostrarOtro(lugar.value === FormularioSolicitud.VALOR_OTRO);
            ocultarAvisoDeLugares(lugar);
        } catch (e) {
            if (e.name === 'AbortError') return;
            lugar.replaceChildren(new Option('No se pudieron cargar los lugares', ''));
            errLugarTexto.textContent = 'No se pudieron cargar los lugares. Pulsa Reintentar.';
            AvisoError.mostrarError(errorEnvio, e.message || 'No se pudieron cargar los lugares.', cargarLugares);
            errorEnvio.dataset.origen = 'lugares';
        }
    }

    edificio.addEventListener('change', cargarLugares);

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
                ...FormularioSolicitud.datosDelLugar(lugar.value, lugarOtro.value),
                descripcion: descripcion.value.trim(),
                ejecucion: formulario.elements.ejecucion.value
            });
        } catch (e) {
            // Un error de la API (por ejemplo el límite de solicitudes abiertas) se muestra y el formulario queda editable
            AvisoError.mostrarError(errorEnvio, e.message || 'No se pudo enviar la solicitud.');
            delete errorEnvio.dataset.origen;
            // El lugar elegido ya no está (se desactivó o se movió mientras se llenaba el formulario): la lista se recarga sin él.
            // El error del envío se queda a la vista: la recarga solo oculta el aviso de que fallaron los lugares
            if (FormularioSolicitud.esErrorDeLugar(e.message)) cargarLugares();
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
