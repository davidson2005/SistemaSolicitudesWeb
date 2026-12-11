(function () {
    // Modal "Pedir herramienta" de Mis herramientas: una orden (de las abiertas del técnico) y una lista de líneas, cada una con una
    // herramienta con piezas disponibles y su cantidad. Las opciones llegan de la API por /Proxy/Ordenes y /Proxy/Herramientas; el pedido
    // sale por /Proxy/Prestamos, una petición por línea, y el Encargado lo entrega en persona. Todo texto de la API se escribe con textContent. La lista de la pantalla se recarga por window.MisHerramientasLista.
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
    const botonAgregar = $('btnAgregarHerramienta');
    const listaLineas = $('pedLineas');
    const anuncio = $('pedAnuncio');

    // bootstrap.bundle se carga al final del layout: se toma al abrir, no al correr el script
    const modal = () => bootstrap.Modal.getOrCreateInstance(modalEl);

    let carga = null;
    let herramientas = [];
    let listo = false; // hay orden y herramienta que elegir
    let lineas = []; // el pedido en armado: { codHerramientas, nombre, cantidad, disponibles }
    let enviando = false; // mientras salen las peticiones la lista no se toca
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
        disponibles.textContent = Herramientas.textoDisponibles(h, Herramientas.leerCantidad(cantidad.value));
        if (h) cantidad.max = String(h.disponibles); else cantidad.removeAttribute('max');
    }

    function pintarLineas() {
        listaLineas.replaceChildren(...lineas.map(linea => {
            const li = document.createElement('li');
            const texto = document.createElement('span');
            texto.textContent = linea.nombre + ' · ' + linea.cantidad;
            const quitar = document.createElement('button');
            quitar.type = 'button';
            quitar.className = 'btn btn-sm btn-outline-secondary';
            quitar.textContent = 'Quitar';
            quitar.setAttribute('aria-label', 'Quitar ' + linea.nombre);
            quitar.addEventListener('click', () => {
                if (enviando) return;
                lineas = lineas.filter(l => l.codHerramientas !== linea.codHerramientas);
                pintarLineas();
                anuncio.textContent = Herramientas.anuncioDeLinea('quitada', linea.nombre, lineas.length);
                selHerramienta.focus(); // el botón que tenía el foco desaparece: el foco pasa al select
            });
            li.append(texto, quitar);
            return li;
        }));
    }

    // Una línea nueva se revisa junto con las que ya hay: así salen los mismos mensajes que al enviar (repetida, cantidad, existencia)
    function agregarLinea() {
        if (enviando) return;
        ocultarError();
        const h = herramientas.find(x => String(x.id) === selHerramienta.value);
        if (!h) { mostrarError('Elige la herramienta.', 'envio'); selHerramienta.focus(); return; }
        const nueva = { codHerramientas: h.id, nombre: h.nombre, cantidad: Herramientas.leerCantidad(cantidad.value), disponibles: h.disponibles };
        const problema = Herramientas.validarLineas([...lineas, nueva]);
        if (problema) { mostrarError(problema, 'envio'); cantidad.focus(); return; }
        lineas.push(nueva);
        pintarLineas();
        anuncio.textContent = Herramientas.anuncioDeLinea('agregada', nueva.nombre, lineas.length);
        selHerramienta.value = '';
        cantidad.value = '';
        actualizarDisponibles();
        selHerramienta.focus();
    }

    // bloquear: el envío espera a las opciones. Tras un fallo parcial las opciones ya están cargadas: se refrescan sin bloquear el reenvío
    async function cargarOpciones({ bloquear = true } = {}) {
        carga?.abort();
        // Cada carga tiene su propio controlador: una respuesta de una carga anterior no escribe en la actual
        const mia = new AbortController();
        carga = mia;
        cargando.textContent = 'Cargando órdenes y herramientas...';
        if (bloquear) marcarListo(false);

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
            herramientas = opcionesHerr.map(o => ({ ...o, nombre: lista.find(h => h.id === o.id).nombre }));
            // Las líneas ya agregadas se validan contra las existencias más recientes (0 si la herramienta ya no se ofrece)
            for (const linea of lineas) linea.disponibles = herramientas.find(h => h.id === linea.codHerramientas)?.disponibles ?? 0;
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

    // Mientras la tanda anterior no termina (bien o mal), un doble clic o un Enter repetido no mandan otra
    const enviar = Resolucion.unaALaVez(async () => {
        // Una herramienta elegida o una cantidad escrita sin agregar se perderían en silencio
        if (selHerramienta.value || cantidad.value !== '') {
            mostrarError('Tienes una herramienta sin agregar: pulsa "Agregar herramienta" o bórrala.', 'envio');
            botonAgregar.focus();
            return;
        }
        const invalido = Herramientas.validarPedido(selOrden.value, lineas);
        if (invalido) {
            mostrarError(invalido, 'envio');
            return;
        }

        enviando = true;
        marcarListo(false);
        cargando.textContent = 'Enviando pedido...';
        const numControl = selOrden.value;
        const enviadas = [...lineas];
        const resultados = [];
        try {
            // Una petición por herramienta, en orden. Un fallo no detiene a las demás: cada una se entrega o se rechaza por separado
            for (const linea of enviadas) {
                try {
                    await apiClient.post('/Proxy/Prestamos', Herramientas.cuerpoPedido({ numControl, codHerramientas: linea.codHerramientas, cantidad: linea.cantidad }));
                    resultados.push({ nombre: linea.nombre, error: null });
                } catch (e) {
                    // apiClient ya está llevando a la persona al login: seguir mandando solo sumaría 401 y un aviso engañoso
                    if (e.message === 'Sesión expirada') return;
                    resultados.push({ nombre: linea.nombre, error: e.message || 'No se pudo enviar el pedido.' });
                }
            }
        } finally {
            enviando = false;
            cargando.textContent = '';
            marcarListo(true); // solo se envía con las opciones cargadas; así el botón no queda muerto si la tanda se corta
        }

        const resumen = Herramientas.resumenDelEnvio(resultados);
        if (resumen.todasOk) {
            lineas = [];
            pintarLineas();
            formulario.reset();
            actualizarDisponibles();
            ocultarError();
            modal().hide();
            window.MisHerramientasLista?.mostrarResultado(resumen.texto);
            window.MisHerramientasLista?.recargar();
            return;
        }

        // Quedan solo las que fallaron, para corregirlas y reenviarlas sin repetir las que ya salieron. Un 404/409 es que algo cambió
        // (la orden, las piezas o ya hay una petición igual): se ponen al día las opciones y la lista, sin esperarlas
        const fallidas = new Set(enviadas.filter((_, i) => resultados[i].error !== null).map(l => l.codHerramientas));
        lineas = lineas.filter(l => fallidas.has(l.codHerramientas));
        pintarLineas();
        motivoEnvio = resumen.texto;
        mostrarError(resumen.texto, 'envio');
        cargarOpciones({ bloquear: false });
        window.MisHerramientasLista?.recargar();
    });

    botonPedir.addEventListener('click', () => {
        window.MisHerramientasLista?.limpiarResultado();
        lineas = [];
        pintarLineas();
        ocultarError();
        modal().show();
        cargarOpciones();
    });

    selHerramienta.addEventListener('change', actualizarDisponibles);
    cantidad.addEventListener('input', actualizarDisponibles); // el aviso de "puede no alcanzar" depende de la cantidad
    botonAgregar.addEventListener('click', agregarLinea);

    // Enter en la cantidad agrega la línea; sin esto el envío implícito del formulario mandaría el pedido sin querer
    cantidad.addEventListener('keydown', evento => {
        if (evento.key !== 'Enter') return;
        evento.preventDefault();
        agregarLinea();
    });

    // Un error de validación o de la API deja de valer en cuanto la persona corrige algo
    const corregido = () => { if (tipoError === 'envio') ocultarError(); };
    formulario.addEventListener('input', corregido);
    formulario.addEventListener('change', corregido);

    formulario.addEventListener('submit', evento => {
        evento.preventDefault();
        if (listo) enviar();
        // Sin esto, pulsar Enviar mientras cargan las opciones no dice nada (si ya hay un aviso, ese basta)
        else if (cargando.textContent && !tipoError)
            mostrarError(enviando ? 'Espera a que termine el envío del pedido.' : 'Espera a que terminen de cargar las órdenes y las herramientas.', 'envio');
    });

    // Mientras salen las peticiones el modal no se cierra (Esc, fondo, X o Cancelar): el resultado de la tanda se escribe en él y
    // reabrirlo a la mitad mezclaría el pedido anterior con el nuevo
    modalEl.addEventListener('hide.bs.modal', evento => { if (enviando) evento.preventDefault(); });

    // Bootstrap solo devuelve el foco al botón que abrió el modal cuando se abre con data-bs-toggle, no con show() desde código
    modalEl.addEventListener('shown.bs.modal', () => selOrden.focus());
    modalEl.addEventListener('hidden.bs.modal', () => {
        carga?.abort();
        if (botonPedir.isConnected) botonPedir.focus({ preventScroll: true });
    });
})();
