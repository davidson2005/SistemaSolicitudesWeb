(function () {
    // Opciones del menú lateral (sin contar "Cerrar sesión")
    const opciones = document.querySelectorAll('.Menu .nav-item:not(.mt-auto)');

    function normalizarRuta(url) {
        return new URL(url, window.location.origin).pathname.toLowerCase().replace(/\/$/, '');
    }

    // Marca como activa la opción indicada y quita el activo de las demás
    function marcarActivo(opcion) {
        opciones.forEach(item => item.classList.remove('activo'));
        if (opcion) opcion.classList.add('activo');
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

    // Navegacion.js lo usa al cambiar de vista con fetch o con atrás/adelante
    window.menuAdmin = { marcarActivoPorUrl };
})();
