(function () {
    // Vista Solicitudes: tabla completa con filtro por estado, orden y folio.
    // La URL viene de la vista (data-attributes del contenedor #vistaSolicitudes).
    const contenedor = document.getElementById('vistaSolicitudes');
    const $ = id => document.getElementById(id);

    // El folio llega del buscador (/Admin/Solicitudes?folio=...) y el controlador lo pone en data-folio
    let estado = '';
    let folio = contenedor.dataset.folio || '';

    const tabla = TablaSolicitudes.crear({
        url: contenedor.dataset.urlSolicitudes,
        tamanoPagina: 10,
        filtros: () => ({ estado, folio, orden: $('ordenSolicitudes').value }),
        mensajeVacio: 'No hay solicitudes con ese filtro.'
    });

    function mostrarFolio() {
        $('filtroFolio').classList.toggle('d-none', !folio);
        $('filtroFolioTexto').textContent = folio;
    }

    // Botones de estado: data-estado="" es "Todas"
    const botones = contenedor.querySelectorAll('.Filtrar [data-estado]');
    botones.forEach(boton => {
        boton.addEventListener('click', () => {
            botones.forEach(b => b.classList.toggle('active', b === boton));
            estado = boton.dataset.estado;
            tabla.cargar(1);
        });
    });

    $('ordenSolicitudes').addEventListener('change', () => tabla.cargar(1));

    $('btnQuitarFolio').addEventListener('click', () => {
        folio = '';
        mostrarFolio();
        tabla.cargar(1);
    });

    mostrarFolio();
    tabla.cargar(1);
})();
