(function () {
    // Aviso de error de las pantallas del solicitante: el mensaje va como texto (viene de la API) y, si hay algo que repetir,
    // con un botón "Reintentar". textContent borraría el botón, por eso se arma todo con replaceChildren.
    // El foco de quien navega con teclado no debe caer a <body>: el botón que se pulsa no se borra hasta que hay respuesta,
    // y si se reemplaza por otro (el reintento falló) el foco pasa al nuevo.

    // destino: dónde queda el foco si estaba dentro del aviso (por ejemplo la tabla que acaba de cargar)
    function ocultarError(caja, destino) {
        const teniaFoco = caja.contains(document.activeElement);
        caja.classList.add('d-none');
        caja.replaceChildren();
        if (teniaFoco) destino?.focus();
    }

    // Si una petición cuelga, "Reintentando..." no puede quedarse para siempre: pasado este tiempo el botón vuelve a ofrecer Reintentar
    const ESPERA_REINTENTO_MS = 20000;

    // enfocar: el aviso recibe el foco aunque estuviera fuera de él (por ejemplo, estaba en un botón que esta falla acaba de ocultar)
    function mostrarError(caja, mensaje, reintentar, { enfocar = false } = {}) {
        const teniaFoco = enfocar || caja.contains(document.activeElement);
        const texto = document.createElement('span');
        texto.textContent = mensaje;
        const nodos = [texto];
        let boton = null;

        if (reintentar) {
            boton = document.createElement('button');
            boton.type = 'button';
            boton.className = 'btn btn-sm btn-outline-danger ms-2';
            boton.textContent = 'Reintentar';
            boton.addEventListener('click', () => {
                if (boton.getAttribute('aria-disabled') === 'true') return; // ya está reintentando
                boton.setAttribute('aria-disabled', 'true');
                boton.classList.add('disabled');
                texto.textContent = 'Reintentando...';
                setTimeout(() => {
                    // Solo si esta caja sigue mostrando este mismo botón: si el reintento terminó, la caja ya cambió
                    if (!caja.contains(boton)) return;
                    boton.setAttribute('aria-disabled', 'false');
                    boton.classList.remove('disabled');
                    texto.textContent = mensaje;
                }, ESPERA_REINTENTO_MS);
                reintentar();
            });
            nodos.push(boton);
        }

        caja.replaceChildren(...nodos);
        caja.classList.remove('d-none');
        if (teniaFoco) boton?.focus();
    }

    if (typeof window !== 'undefined') window.AvisoError = { mostrarError, ocultarError };
    if (typeof module !== 'undefined') module.exports = { mostrarError, ocultarError };
})();
