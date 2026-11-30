(function () {
    // "Mi equipo": los técnicos activos con sus órdenes abiertas, del más cargado al menos cargado. Los datos llegan de la API por
    // /Proxy/Ordenes/CargaTecnicos. Todo texto de la API se escribe con textContent. La lógica sin DOM vive en asignacion.js.
    const raiz = document.getElementById('vistaMiEquipo');
    if (!raiz) return;

    // Una visita anterior a esta pantalla (Navegacion.js reemplaza el contenido sin recargar) no debe escribir en la nueva
    window.__equipoCancelar?.();

    // Los nodos se toman de esta vista una sola vez; así una respuesta tardía nunca toca los de otra
    const $ = id => raiz.querySelector('#' + id);
    const tbody = $('tbodyEquipo');
    const estadoLista = $('estadoLista');
    const resumen = $('resumenEquipo');
    const aviso = $('avisoError');

    let peticion = null;
    window.__equipoCancelar = () => peticion?.abort();

    function celda(etiqueta, contenido) {
        const td = document.createElement('td');
        td.setAttribute('role', 'cell');
        td.dataset.etiqueta = etiqueta;
        if (contenido instanceof Node) td.appendChild(contenido);
        else td.textContent = contenido ?? '';
        return td;
    }

    // La barra es relativa al técnico que más tiene y se repite en texto: el número va en su propia columna
    function barra(abiertas, maximo) {
        const caja = document.createElement('span');
        caja.className = 'JO-Barra';
        caja.setAttribute('aria-hidden', 'true');
        const relleno = document.createElement('i');
        relleno.style.inlineSize = Asignacion.porcentajeDeCarga(abiertas, maximo) + '%';
        caja.appendChild(relleno);
        return caja;
    }

    function fila(tecnico, maximo) {
        const tr = document.createElement('tr');
        tr.setAttribute('role', 'row');

        const th = document.createElement('th');
        th.scope = 'row';
        th.setAttribute('role', 'rowheader');
        th.textContent = tecnico.nombre;

        tr.append(th, celda('Carga', barra(tecnico.ordenesAbiertas, maximo)), celda('Órdenes abiertas', String(tecnico.ordenesAbiertas)));
        return tr;
    }

    const mostrarError = (mensaje, opciones) => AvisoError.mostrarError(aviso, mensaje, cargar, opciones);

    async function cargar() {
        peticion?.abort();
        peticion = new AbortController();
        estadoLista.textContent = 'Cargando técnicos...';
        estadoLista.classList.remove('d-none');

        try {
            const tecnicos = await apiClient.get('/Proxy/Ordenes/CargaTecnicos', null, { signal: peticion.signal });
            if (!Array.isArray(tecnicos)) throw new Error('El servidor respondió algo inesperado. Intenta de nuevo.');

            const maximo = Math.max(0, ...tecnicos.map(t => t.ordenesAbiertas));
            tbody.replaceChildren(...Asignacion.ordenarPorMasCarga(tecnicos).map(t => fila(t, maximo)));
            resumen.textContent = Asignacion.textoEquipo(tecnicos.length);
            estadoLista.textContent = Asignacion.textoEquipo(0);
            estadoLista.classList.toggle('d-none', tecnicos.length > 0);
            // Si lo que se reintentó era esta carga, el foco que estaba en "Reintentar" pasa a la tabla
            AvisoError.ocultarError(aviso, raiz.querySelector('.Sol-Tabla'));
        } catch (e) {
            if (e.name === 'AbortError') return;
            tbody.replaceChildren();
            estadoLista.classList.add('d-none');
            resumen.textContent = '';
            mostrarError(e.message || 'No se pudo cargar a los técnicos.');
        }
    }

    cargar();
})();
