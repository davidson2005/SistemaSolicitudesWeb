(function () {
    // Opciones del menú lateral (sin contar "Cerrar sesión")
    const opciones = document.querySelectorAll('.Menu .nav-item:not(.mt-auto)');

    function normalizarRuta(url) {
        return new URL(url, window.location.origin).pathname.toLowerCase().replace(/\/$/, '');
    }

    // Marca como activa la opción indicada y quita el activo de las demás. aria-current="page" dice a los lectores
    // de pantalla cuál es la página actual (el color de "activo" solo se ve)
    function marcarActivo(opcion) {
        opciones.forEach(item => {
            item.classList.remove('activo');
            item.querySelector('.nav-link').removeAttribute('aria-current');
        });
        if (opcion) {
            opcion.classList.add('activo');
            opcion.querySelector('.nav-link').setAttribute('aria-current', 'page');
        }
    }

    // Activa la opción cuya URL coincide con la indicada (si ninguna coincide, deja el activo como estaba)
    function marcarActivoPorUrl(url) {
        const ruta = normalizarRuta(url);
        const opcion = Array.from(opciones).find(item =>
            normalizarRuta(item.querySelector('.nav-link').href) === ruta);
        if (opcion) marcarActivo(opcion);
    }

    // Al cargar la página, activa la opción de la URL actual
    marcarActivoPorUrl(window.location.href);

    // Al presionar una opción, se marca como activa
    opciones.forEach(item => {
        item.querySelector('.nav-link').addEventListener('click', () => marcarActivo(item));
    });

    // Botón ☰ de la barra superior.
    // Laptop: oculta o muestra el menú y lo recuerda en este navegador (.menu-oculto).
    // Celular: abre y cierra el menú como panel encima del contenido (.menu-abierto-movil), siempre arranca cerrado.
    const raiz = document.documentElement;
    const botonMenu = document.getElementById('btnAlternarMenu');
    const botonCerrar = document.getElementById('btnCerrarMenu');
    const fondoMenu = document.getElementById('fondoMenu');
    const menuLateral = document.getElementById('menuLateral');
    const esMovil = window.matchMedia('(max-width: 767.98px)');

    // Menú visible o no, según el tamaño de pantalla
    function actualizarEstado() {
        const visible = esMovil.matches
            ? raiz.classList.contains('menu-abierto-movil')
            : !raiz.classList.contains('menu-oculto');
        menuLateral.inert = !visible; // Oculto, sus enlaces no reciben foco con Tab
        botonMenu.setAttribute('aria-expanded', String(visible));
        botonMenu.title = visible ? 'Ocultar menú' : 'Mostrar menú';
    }

    function abrirMovil(abierto) {
        raiz.classList.toggle('menu-abierto-movil', abierto);
        actualizarEstado();
        if (abierto) botonCerrar?.focus();
        else if (menuLateral.contains(document.activeElement)) botonMenu.focus();
    }

    if (botonMenu && menuLateral) {
        actualizarEstado();

        botonMenu.addEventListener('click', () => {
            if (esMovil.matches) {
                abrirMovil(!raiz.classList.contains('menu-abierto-movil'));
                return;
            }
            const oculto = !raiz.classList.contains('menu-oculto');
            raiz.classList.toggle('menu-oculto', oculto);
            actualizarEstado();
            try { localStorage.setItem('menuAdminOculto', oculto ? '1' : '0'); } catch (e) { }
        });

        // En celular se cierra con la X, tocando el fondo, con Escape o al elegir una opción
        botonCerrar?.addEventListener('click', () => abrirMovil(false));
        fondoMenu?.addEventListener('click', () => abrirMovil(false));
        document.addEventListener('keydown', e => {
            if (e.key === 'Escape' && raiz.classList.contains('menu-abierto-movil')) abrirMovil(false);
        });
        menuLateral.querySelectorAll('.nav-link').forEach(enlace =>
            enlace.addEventListener('click', () => { if (esMovil.matches) abrirMovil(false); }));

        // Al girar el celular o cambiar el tamaño de la ventana, se cierra el panel y se recalcula
        esMovil.addEventListener('change', () => {
            raiz.classList.remove('menu-abierto-movil');
            actualizarEstado();
        });
    }

    // Navegacion.js lo usa al cambiar de vista con fetch o con atrás/adelante
    window.menuAdmin = { marcarActivoPorUrl };
})();
