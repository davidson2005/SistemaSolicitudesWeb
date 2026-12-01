(function () {
    // Modal "Pedir herramienta" de Mis herramientas: orden (de las abiertas del técnico), herramienta con piezas disponibles y cantidad.
    // Las opciones llegan de la API por /Proxy/Ordenes y /Proxy/Herramientas; el pedido sale por /Proxy/Prestamos y el Encargado lo entrega
    // en persona. Todo texto de la API se escribe con textContent. La lista de la pantalla se recarga por window.MisHerramientasLista.
    const raiz = document.getElementById('vistaMisHerramientas');
    if (!raiz) return;

    // Una visita anterior a esta pantalla (Navegacion.js reemplaza el contenido sin recargar) no debe escribir en la nueva
    window.__pedirHerramientaCancelar?.();

    const $ = id => raiz.querySelector('#' + id);
    const ESTADOS_CON_HERRAMIENTAS = 'Asignada,EnDiagnostico,EnProceso,EnPausa';

    const modalEl = $('modalPedir');
    const formulario = $('formPedir');
    const selOrden = $('pedOrden');
    const selHerramienta = $('pedHerramienta');
    const cantidad = $('pedCantidad');
    const disponibles = $('pedDisponibles');
    const cargando = $('pedCargando');
    const errorCaja = $('errPedido');
    const botonEnviar = $('btnEnviarPedido');
    const botonPedir = $('btnPedir');

    // bootstrap.bundle se carga al final del layout: se toma al abrir, no al correr el script
    const modal = () => bootstrap.Modal.getOrCreateInstance(modalEl);

    let carga = null;
    let herramientas = [];
    let listo = false; // hay orden y herramienta que elegir
    window.__pedirHerramientaCancelar = () => carga?.abort();

    // Qué muestra el aviso: 'carga' (con Reintentar), 'info' (no hay órdenes o herramientas) o 'envio' (validación o respuesta de la API).
    // Los de carga e info se quitan cuando una carga sale bien; el de envío, cuando la persona corrige el formulario
    let tipoError = '';
    let motivoEnvio = ''; // lo que dijo la API al fallar el envío: no se pierde si la recarga trae otro aviso
    const mostrarError = (mensaje, tipo, reintentar) => {
        tipoError = tipo;
        AvisoError.mostrarError(errorCaja, mensaje, reintentar);
    };
    const ocultarError = () => {
        tipoError = '';
        motivoEnvio = '';
        AvisoError.ocultarError(errorCaja, botonEnviar);
    };

    // Sin `disabled`: un botón que se deshabilita con el foco lo pierde. El envío se ignora en el listener
    function marcarListo(hay) {
        listo = hay;
        botonEnviar.setAttribute('aria-disabled', String(!hay));
        botonEnviar.classList.toggle('disabled', !hay);
    }

    // Vuelve a llenar el select con <option> creadas con textContent y conserva lo elegido si sigue existiendo
    function llenar(select, placeholder, opciones) {
        const previa = select.value;
        const primera = document.createElement('option');
        primera.value = '';
        primera.textContent = placeholder;
        select.replaceChildren(primera, ...opciones.map(({ valor, texto }) => {
            const o = document.createElement('option');
            o.value = String(valor);
            o.textContent = texto;
            return o;
        }));
        if (opciones.some(o => String(o.valor) === previa)) select.value = previa;
    }

    function actualizarDisponibles() {
        const h = herramientas.find(x => String(x.id) === selHerramienta.value);
        disponibles.textContent = h ? h.disponibles + (h.disponibles === 1 ? ' pieza disponible' : ' piezas disponibles') : '';
        if (h) cantidad.max = String(h.disponibles); else cantidad.removeAttribute('max');
    }

    async function cargarOpciones() {
        carga?.abort();
        // Cada carga tiene su propio controlador: una respuesta de una carga anterior no escribe en la actual
        const mia = new AbortController();
        carga = mia;
        cargando.textContent = 'Cargando órdenes y herramientas...';
        marcarListo(false);

        try {
            // shortcut: primeras 50 órdenes abiertas (tope de la API); subir si un técnico llega a tener más
            const [ordenes, lista] = await Promise.all([
                apiClient.get('/Proxy/Ordenes', { estado: ESTADOS_CON_HERRAMIENTAS, tamanoPagina: 50, orden: 'antiguas' }, { signal: mia.signal }),
                apiClient.get('/Proxy/Herramientas', null, { signal: mia.signal })
            ]);
            if (carga !== mia) return;
            if (!Array.isArray(ordenes?.datos) || !Array.isArray(lista)) throw new Error('El servidor respondió algo inesperado. Intenta de nuevo.');

            const opcionesOrden = Herramientas.opcionesOrdenes(ordenes.datos);
            const opcionesHerr = Herramientas.opcionesHerramientas(lista);
            herramientas = opcionesHerr;
            llenar(selOrden, opcionesOrden.length ? 'Elige la orden' : 'No tienes órdenes abiertas', opcionesOrden.map(o => ({ valor: o.numControl, texto: o.texto })));
            llenar(selHerramienta, opcionesHerr.length ? 'Elige la herramienta' : 'No hay herramientas disponibles', opcionesHerr.map(h => ({ valor: h.id, texto: h.texto })));
            actualizarDisponibles();

            cargando.textContent = '';
            const motivo = motivoEnvio;
            if (tipoError === 'carga' || tipoError === 'info') ocultarError();
            if (!opcionesOrden.length) mostrarError(Herramientas.mensajeConMotivo(motivo, 'No tienes órdenes abiertas para pedir herramientas.'), 'info');
            else if (!opcionesHerr.length) mostrarError(Herramientas.mensajeConMotivo(motivo, 'No hay herramientas disponibles por ahora.'), 'info');
            marcarListo(opcionesOrden.length > 0 && opcionesHerr.length > 0);
        } catch (e) {
            if (e.name === 'AbortError' || carga !== mia) return;
            cargando.textContent = '';
            mostrarError(Herramientas.mensajeConMotivo(motivoEnvio, e.message || 'No se pudieron cargar las órdenes y las herramientas.'), 'carga', cargarOpciones);
        }
    }

    // Mientras la petición anterior no termina (bien o mal), un doble clic o un Enter repetido no mandan otra
    const enviar = Resolucion.unaALaVez(async () => {
        const h = herramientas.find(x => String(x.id) === selHerramienta.value);
        const datos = { numControl: selOrden.value, codHerramientas: selHerramienta.value, cantidad: cantidad.value };
        const invalido = Herramientas.validarPedido({ ...datos, disponibles: h?.disponibles ?? 0 });
        if (invalido) {
            mostrarError(invalido, 'envio');
            return;
        }

        try {
            await apiClient.post('/Proxy/Prestamos', Herramientas.cuerpoPedido(datos));
        } catch (e) {
            // El formulario conserva lo elegido. Un 404/409 es que algo cambió (la orden, las piezas o ya hay una petición igual):
            // se muestra el mensaje de la API y se ponen al día las opciones y la lista, sin esperarlas
            motivoEnvio = e.message || 'No se pudo enviar el pedido.';
            mostrarError(motivoEnvio, 'envio');
            if (Resolucion.debeRecargar(e.status)) {
                cargarOpciones();
                window.MisHerramientasLista?.recargar();
            }
            return;
        }

        formulario.reset();
        actualizarDisponibles();
        ocultarError();
        modal().hide();
        window.MisHerramientasLista?.mostrarResultado('Petición enviada. El Encargado la entregará.');
        window.MisHerramientasLista?.recargar();
    });

    botonPedir.addEventListener('click', () => {
        window.MisHerramientasLista?.limpiarResultado();
        ocultarError();
        modal().show();
        cargarOpciones();
    });

    selHerramienta.addEventListener('change', actualizarDisponibles);

    // Un error de validación o de la API deja de valer en cuanto la persona corrige algo
    const corregido = () => { if (tipoError === 'envio') ocultarError(); };
    formulario.addEventListener('input', corregido);
    formulario.addEventListener('change', corregido);

    formulario.addEventListener('submit', evento => {
        evento.preventDefault();
        if (listo) enviar();
        // Sin esto, pulsar Enviar mientras cargan las opciones no dice nada (si ya hay un aviso, ese basta)
        else if (cargando.textContent && !tipoError) mostrarError('Espera a que terminen de cargar las órdenes y las herramientas.', 'envio');
    });

    // Bootstrap solo devuelve el foco al botón que abrió el modal cuando se abre con data-bs-toggle, no con show() desde código
    modalEl.addEventListener('shown.bs.modal', () => selOrden.focus());
    modalEl.addEventListener('hidden.bs.modal', () => {
        carga?.abort();
        if (botonPedir.isConnected) botonPedir.focus({ preventScroll: true });
    });
})();
