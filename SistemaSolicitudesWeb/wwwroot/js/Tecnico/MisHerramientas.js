(function () {
    // "Mis herramientas": los préstamos del técnico (la API ya devuelve solo los suyos), más recientes primero, con filtro por estado.
    // Los datos llegan de la API por /Proxy/Prestamos. Todo texto de la API se escribe con textContent. Misma estructura que
    // Terminadas.js del jefe de oficina: paginador con aria-disabled, una petición viva a la vez, foco cuidado y avisos con Reintentar.
    const raiz = document.getElementById('vistaMisHerramientas');
    if (!raiz) return;

    // Una visita anterior a esta pantalla (Navegacion.js reemplaza el contenido sin recargar) no debe escribir en la nueva
    window.__misHerramientasCancelar?.();

    // Los nodos se toman de esta vista una sola vez; así una respuesta tardía nunca toca los de otra
    const $ = id => raiz.querySelector('#' + id);
    const TAMANO_PAGINA = 10;

    const tbody = $('tbodyPrestamos');
    const estadoLista = $('estadoLista');
    const paginacion = $('paginacion');
    const aviso = $('avisoError');
    const resultado = $('avisoResultado');
    const botonAnterior = $('btnAnterior');
    const botonSiguiente = $('btnSiguiente');

    let pagina = 1;
    let estado = '';
    let peticion = null;
    window.__misHerramientasCancelar = () => peticion?.abort();

    const fecha = valor => (valor ? new Date(valor).toLocaleDateString('es-MX') : '');

    function celda(etiqueta, contenido) {
        const td = document.createElement('td');
        td.setAttribute('role', 'cell');
        td.dataset.etiqueta = etiqueta;
        td.textContent = contenido ?? '';
        return td;
    }

    function celdaEstado(prestamo) {
        const td = celda('Estado');
        const insignia = document.createElement('span');
        insignia.className = 'TE-Prestamo';
        insignia.dataset.estado = prestamo.estado;
        insignia.textContent = Herramientas.textoEstado(prestamo.estado);
        td.appendChild(insignia);

        const nota = Herramientas.notaDe(prestamo);
        if (nota) {
            const p = document.createElement('small');
            p.className = 'TE-Nota';
            p.textContent = nota;
            td.appendChild(p);
        }
        return td;
    }

    function fila(prestamo) {
        const tr = document.createElement('tr');
        tr.setAttribute('role', 'row');

        const th = document.createElement('th');
        th.scope = 'row';
        th.setAttribute('role', 'rowheader');
        th.textContent = prestamo.herramienta;

        tr.append(
            th,
            celda('Cantidad', String(prestamo.cantidad)),
            celda('Orden', '#' + prestamo.numControl),
            celda('Fecha', fecha(prestamo.fechaPrestamo)),
            celdaEstado(prestamo)
        );
        return tr;
    }

    const mostrarError = (mensaje, opciones) => AvisoError.mostrarError(aviso, mensaje, cargar, opciones);

    // Anterior y Siguiente no usan `disabled`: un botón que se deshabilita con el foco lo pierde (cae a <body>).
    // Con aria-disabled sigue enfocable y el clic se ignora aquí.
    function disponible(boton, hay) {
        boton.setAttribute('aria-disabled', String(!hay));
        boton.classList.toggle('disabled', !hay);
    }
    const estaDisponible = boton => boton.getAttribute('aria-disabled') !== 'true';

    async function cargar() {
        peticion?.abort();
        // Cada carga tiene su propio controlador: una respuesta de una carga anterior no escribe en la actual
        const mia = new AbortController();
        peticion = mia;

        estadoLista.textContent = 'Cargando herramientas...';
        estadoLista.classList.remove('d-none');

        try {
            const parametros = { pagina, tamanoPagina: TAMANO_PAGINA };
            if (estado) parametros.estado = estado;
            const respuesta = await apiClient.get('/Proxy/Prestamos', parametros, { signal: mia.signal });
            if (!Array.isArray(respuesta?.datos) || !Number.isInteger(respuesta.pagina)) throw new Error('El servidor respondió algo inesperado. Intenta de nuevo.');

            // La API puede devolver otra página que la pedida (por ejemplo la última si se pasó): se sigue la suya
            pagina = respuesta.pagina;
            tbody.replaceChildren(...respuesta.datos.map(fila));
            estadoLista.textContent = estado ? 'No tienes herramientas en este estado.' : 'Todavía no has pedido herramientas.';
            estadoLista.classList.toggle('d-none', respuesta.datos.length > 0);

            const pie = Paginacion.estado(respuesta, 'préstamos', 'préstamo');
            $('paginacionTexto').textContent = pie.texto;
            disponible(botonAnterior, pie.hayAnterior);
            disponible(botonSiguiente, pie.haySiguiente);
            paginacion.classList.toggle('d-none', !pie.visible);
            // Si lo que se reintentó era esta carga, el foco que estaba en "Reintentar" pasa a la tabla
            AvisoError.ocultarError(aviso, raiz.querySelector('.Sol-Tabla'));
        } catch (e) {
            if (e.name === 'AbortError') return;
            // Lo que se oculta aquí puede tener el foco (Siguiente, Anterior): se pasa a "Reintentar" para no dejarlo en <body>
            const enfocar = paginacion.contains(document.activeElement) || tbody.contains(document.activeElement);
            tbody.replaceChildren();
            paginacion.classList.add('d-none');
            estadoLista.classList.add('d-none');
            mostrarError(e.message || 'No se pudieron cargar las herramientas.', { enfocar });
        }
    }

    // Lo usa el modal de pedir (PedirHerramienta.js)
    window.MisHerramientasLista = {
        recargar() { cargar(); },
        mostrarResultado(texto) {
            resultado.className = 'alert alert-success';
            resultado.textContent = texto;
        },
        // Un aviso viejo no se queda al filtrar o al pedir otra cosa; vacío primero, así un texto igual se vuelve a anunciar
        limpiarResultado() {
            resultado.className = '';
            resultado.textContent = '';
        }
    };

    raiz.querySelectorAll('.Sol-Filtro').forEach(boton => boton.addEventListener('click', () => {
        raiz.querySelectorAll('.Sol-Filtro').forEach(b => b.setAttribute('aria-pressed', String(b === boton)));
        estado = boton.dataset.estado;
        pagina = 1;
        window.MisHerramientasLista.limpiarResultado();
        cargar();
    }));
    botonAnterior.addEventListener('click', () => { if (estaDisponible(botonAnterior)) { pagina--; window.MisHerramientasLista.limpiarResultado(); cargar(); } });
    botonSiguiente.addEventListener('click', () => { if (estaDisponible(botonSiguiente)) { pagina++; window.MisHerramientasLista.limpiarResultado(); cargar(); } });

    cargar();
})();
