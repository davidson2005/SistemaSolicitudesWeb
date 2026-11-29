(function () {
    // Carga las vistas del menú con fetch y las inyecta en la zona blanca (.Container2)
    // en lugar de recargar toda la página. El controlador devuelve PartialView cuando
    // la petición trae el encabezado X-Requested-With: fetch.
    const contenedor = document.querySelector('.Container2');
    const zonaScroll = contenedor; // .Container2 es la única zona con scroll
    const tituloBase = 'Sistema de Mantenimiento';
    let peticionActual = null;

    // Los <script> que llegan dentro de innerHTML no se ejecutan: se recrean uno por uno, en orden
    async function ejecutarScripts(raiz) {
        for (const viejo of Array.from(raiz.querySelectorAll('script'))) {
            const nuevo = document.createElement('script');
            for (const attr of viejo.attributes) nuevo.setAttribute(attr.name, attr.value);

            if (viejo.src) {
                await new Promise(resolve => {
                    nuevo.onload = resolve;
                    nuevo.onerror = () => { console.error('No se pudo cargar ' + viejo.src); resolve(); };
                    viejo.replaceWith(nuevo);
                });
            } else {
                nuevo.textContent = viejo.textContent;
                viejo.replaceWith(nuevo);
            }
        }
    }

    function mostrarError(mensaje) {
        limpiarModales();
        contenedor.innerHTML = '';
        const div = document.createElement('div');
        div.className = 'alert alert-danger m-3';
        div.textContent = mensaje;
        contenedor.appendChild(div);
    }

    // Si había un modal abierto, Bootstrap deja el fondo oscuro y bloquea el scroll del body aunque la vista se reemplace
    function limpiarModales() {
        // Suelta las instancias de Bootstrap (su bloqueo de foco) y luego borra lo que dejaron en el documento
        document.querySelectorAll('.modal').forEach(modal => window.bootstrap?.Modal.getInstance(modal)?.dispose());
        document.querySelectorAll('.modal-backdrop').forEach(fondo => fondo.remove());
        document.body.classList.remove('modal-open');
        document.body.style.removeProperty('overflow');
        document.body.style.removeProperty('padding-right');
    }

    // Carga la vista de la URL dentro de la zona de contenido
    // agregarHistorial = false cuando se llega con los botones atrás/adelante
    async function cargarVista(url, { agregarHistorial = true, titulo } = {}) {
        if (peticionActual) peticionActual.abort();
        const controlador = new AbortController();
        peticionActual = controlador;

        contenedor.setAttribute('aria-busy', 'true');
        contenedor.style.opacity = '0.5';

        try {
            const resp = await fetch(url, {
                headers: { 'X-Requested-With': 'fetch', 'Accept': 'text/html' },
                signal: controlador.signal
            });

            // Sesión expirada: la cookie redirige al login
            if (resp.status === 401 || resp.redirected) {
                window.location.href = apiClient.urlLogin();
                return;
            }

            // Contraseña temporal: solo puede cambiarla
            if (resp.status === 403) {
                const datos = await resp.clone().json().catch(() => null);
                if (datos && datos.cambiarContrasena === true) {
                    window.location.href = apiClient.urlCambiarContrasena();
                    return;
                }
            }

            if (!resp.ok) {
                mostrarError(resp.status === 404
                    ? 'Esta sección todavía no está disponible.'
                    : 'No se pudo cargar la vista (error ' + resp.status + ').');
            } else {
                // Se descarga primero: así el modal viejo no queda sin fondo mientras llega el HTML
                const html = await resp.text();
                limpiarModales();
                contenedor.innerHTML = html;
                await ejecutarScripts(contenedor);
            }

            if (agregarHistorial) history.pushState({ vistaAdmin: true }, '', url);
            if (titulo) document.title = titulo + ' - ' + tituloBase;
            if (window.menuAdmin) window.menuAdmin.marcarActivoPorUrl(url);
            zonaScroll.scrollTop = 0;
        } catch (e) {
            if (e.name === 'AbortError') return; // el usuario ya pidió otra vista
            mostrarError('Sin conexión con el servidor, intenta más tarde.');
            console.error(e);
        } finally {
            if (peticionActual === controlador) {
                peticionActual = null;
                contenedor.removeAttribute('aria-busy');
                contenedor.style.opacity = '';
            }
        }
    }

    // Clics del menú lateral (menos "Cerrar sesión", que sí navega normal)
    document.querySelectorAll('.Menu .nav-item:not(.mt-auto) .nav-link').forEach(enlace => {
        enlace.addEventListener('click', evento => {
            // Ctrl/Cmd/Shift o clic central: dejar que abra en otra pestaña
            if (evento.ctrlKey || evento.metaKey || evento.shiftKey || evento.button !== 0) return;
            evento.preventDefault();
            if (enlace.href === window.location.href && !peticionActual) return;
            cargarVista(enlace.href, { titulo: enlace.textContent.trim() });
        });
    });

    // Botones atrás/adelante del navegador
    window.addEventListener('popstate', () => {
        cargarVista(window.location.href, { agregarHistorial: false });
    });

    // Para que la primera entrada del historial también se maneje con popstate
    history.replaceState({ vistaAdmin: true }, '', window.location.href);

    // Disponible para botones dentro de las vistas, ej. onclick="cargarVista('/Admin/Solicitudes')"
    window.cargarVista = url => cargarVista(url);
})();
