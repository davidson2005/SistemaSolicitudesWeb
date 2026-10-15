(function () {
    // Buscador de la barra superior: espera a que el usuario deje de escribir (debounce)
    // antes de pedir resultados, y cancela la petición anterior si sigue escribiendo.
    const contenedor = document.getElementById('buscador');
    if (!contenedor) return;

    const input = document.getElementById('buscadorGlobal');
    const lista = document.getElementById('resultadosBusqueda');
    const urlBuscar = contenedor.dataset.urlBuscar;

    const ESPERA_MS = 300;      // tiempo sin teclear antes de buscar
    const MINIMO_LETRAS = 2;    // no se busca con menos caracteres

    // Cómo se ve y a qué vista lleva cada tipo de resultado (las URLs vienen del layout)
    const tipos = {
        solicitud: { icono: 'bi-file-text', url: contenedor.dataset.urlSolicitud, parametro: 'folio' },
        tecnico: { icono: 'bi-person-workspace', url: contenedor.dataset.urlTecnico, parametro: 'id' },
        herramienta: { icono: 'bi-tools', url: contenedor.dataset.urlHerramienta, parametro: 'herramienta' },
        material: { icono: 'bi-box-seam', url: contenedor.dataset.urlMaterial, parametro: 'material' }
    };

    let temporizador = null;
    let peticionActual = null;
    let resultados = [];
    let indiceSeleccionado = -1;

    // Devuelve una función que solo se ejecuta cuando pasan "espera" ms sin volver a llamarla
    function debounce(funcion, espera) {
        return function (...args) {
            clearTimeout(temporizador);
            temporizador = setTimeout(() => funcion.apply(this, args), espera);
        };
    }

    function abrirLista() {
        lista.hidden = false;
        input.setAttribute('aria-expanded', 'true');
    }

    function cerrarLista() {
        lista.hidden = true;
        input.setAttribute('aria-expanded', 'false');
        indiceSeleccionado = -1;
    }

    function mostrarMensaje(texto) {
        lista.innerHTML = '';
        const li = document.createElement('li');
        li.className = 'Resultado-Mensaje';
        li.textContent = texto;
        lista.appendChild(li);
        abrirLista();
    }

    function urlDe(resultado) {
        const tipo = tipos[resultado.tipo];
        if (!tipo || !tipo.url) return null;
        return tipo.url + '?' + new URLSearchParams({ [tipo.parametro]: resultado.clave }).toString();
    }

    function irA(resultado) {
        const url = urlDe(resultado);
        if (!url) return;
        cerrarLista();
        input.value = '';
        input.blur();
        // Navegacion.js carga la vista dentro de la zona de contenido
        if (window.cargarVista) window.cargarVista(url);
        else window.location.href = url;
    }

    function pintarResultados() {
        lista.innerHTML = '';
        if (resultados.length === 0) {
            mostrarMensaje('Sin resultados para "' + input.value.trim() + '".');
            return;
        }

        resultados.forEach((r, i) => {
            const tipo = tipos[r.tipo] || { icono: 'bi-search' };
            const li = document.createElement('li');
            li.className = 'Resultado';
            li.setAttribute('role', 'option');

            const icono = document.createElement('i');
            icono.className = 'bi ' + tipo.icono;

            const texto = document.createElement('div');
            texto.className = 'Resultado-Texto';
            const titulo = document.createElement('span');
            titulo.className = 'Resultado-Titulo';
            titulo.textContent = r.titulo;
            const detalle = document.createElement('span');
            detalle.className = 'Resultado-Detalle';
            detalle.textContent = r.detalle;
            texto.append(titulo, detalle);

            li.append(icono, texto);
            // mousedown en lugar de click para que se ejecute antes del blur del input
            li.addEventListener('mousedown', e => { e.preventDefault(); irA(r); });
            li.addEventListener('mouseenter', () => seleccionar(i));
            lista.appendChild(li);
        });
        abrirLista();
    }

    function seleccionar(indice) {
        const items = lista.querySelectorAll('.Resultado');
        items.forEach(li => li.classList.remove('seleccionado'));
        indiceSeleccionado = indice;
        if (items[indice]) {
            items[indice].classList.add('seleccionado');
            items[indice].scrollIntoView({ block: 'nearest' });
        }
    }

    async function buscar(termino) {
        // Cancela la búsqueda anterior si todavía no termina
        if (peticionActual) peticionActual.abort();
        const controlador = new AbortController();
        peticionActual = controlador;

        try {
            const datos = await apiClient.get(urlBuscar, { termino }, { signal: controlador.signal });
            if (peticionActual !== controlador) return;
            resultados = datos || [];
            indiceSeleccionado = -1;
            pintarResultados();
        } catch (e) {
            if (e.name === 'AbortError') return; // ya se pidió otra búsqueda
            mostrarMensaje('No se pudo realizar la búsqueda.');
            console.error(e);
        } finally {
            if (peticionActual === controlador) peticionActual = null;
        }
    }

    const buscarConDebounce = debounce(buscar, ESPERA_MS);

    input.addEventListener('input', () => {
        const termino = input.value.trim();
        if (termino.length < MINIMO_LETRAS) {
            clearTimeout(temporizador);
            if (peticionActual) peticionActual.abort();
            resultados = [];
            cerrarLista();
            return;
        }
        buscarConDebounce(termino);
    });

    // Flechas para moverse, Enter para abrir y Escape para cerrar
    input.addEventListener('keydown', e => {
        if (e.key === 'Escape') {
            cerrarLista();
            return;
        }
        if (lista.hidden || resultados.length === 0) return;

        if (e.key === 'ArrowDown') {
            e.preventDefault();
            seleccionar((indiceSeleccionado + 1) % resultados.length);
        } else if (e.key === 'ArrowUp') {
            e.preventDefault();
            seleccionar((indiceSeleccionado - 1 + resultados.length) % resultados.length);
        } else if (e.key === 'Enter') {
            e.preventDefault();
            irA(resultados[indiceSeleccionado >= 0 ? indiceSeleccionado : 0]);
        }
    });

    input.addEventListener('focus', () => {
        if (resultados.length > 0 && input.value.trim().length >= MINIMO_LETRAS) pintarResultados();
    });
    input.addEventListener('blur', cerrarLista);
})();
