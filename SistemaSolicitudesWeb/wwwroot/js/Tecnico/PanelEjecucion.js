(function () {
    // Panel de ejecución: pausar y terminar (con el material del almacén usado) cuando la orden está en proceso, y reanudar cuando está en
    // pausa. Todo se revisa en el navegador con Trabajo (la API vuelve a validar); un error de la API deja el formulario como estaba.
    function montar(ctx) {
        const $ = ctx.$;
        const bloqueProceso = $('bloqueProceso');
        const panelReanudar = $('panelReanudar');
        const formPausa = $('formPausa');
        const motivo = $('pausaMotivo');
        const errorPausa = $('errPausa');
        const formTerminar = $('formTerminar');
        const trabajo = $('terTrabajo');
        const selectMaterial = $('terMaterial');
        const cantidad = $('terCantidad');
        const listaUsados = $('listaMaterialesUsados');
        const errorTerminar = $('errTerminar');
        const avisoMateriales = $('avisoMateriales');

        let disponibles = [];   // lo que hay en el almacén: { id, nombre, unidad, disponible }
        let usadas = [];        // las líneas agregadas: { materialId, nombre, unidad, cantidad, disponible }
        let peticionMateriales = null;
        let idMostrado = null;  // la orden cuyos formularios están en pantalla: al cambiar de orden se limpian

        function mostrar(caja, texto) {
            caja.textContent = texto;
            caja.classList.remove('d-none');
        }

        function ocultar(caja) {
            caja.textContent = '';
            caja.classList.add('d-none');
        }

        // ---- Material del almacén ----
        function pintarOpciones() {
            selectMaterial.replaceChildren(new Option(disponibles.length ? 'Elige un material' : 'No hay material con existencia', ''));
            for (const m of disponibles) selectMaterial.add(new Option(m.nombre + ' (' + m.unidad + ', hay ' + m.disponible + ')', String(m.id)));
        }

        function pintarUsadas() {
            listaUsados.replaceChildren(...usadas.map(linea => {
                const li = document.createElement('li');
                const texto = document.createElement('span');
                texto.textContent = linea.nombre + ' · ' + linea.cantidad + ' ' + linea.unidad;
                const quitar = document.createElement('button');
                quitar.type = 'button';
                quitar.className = 'btn btn-sm btn-outline-secondary';
                quitar.textContent = 'Quitar';
                quitar.setAttribute('aria-label', 'Quitar ' + linea.nombre);
                quitar.addEventListener('click', () => {
                    usadas = usadas.filter(u => u.materialId !== linea.materialId);
                    pintarUsadas();
                    selectMaterial.focus(); // el botón que tenía el foco desaparece: el foco pasa al select
                });
                li.append(texto, quitar);
                return li;
            }));
        }

        // Sin esperar: la pantalla ya se puede usar. Si falla, se puede terminar sin material y hay "Reintentar"
        async function cargarMateriales() {
            peticionMateriales?.abort();
            peticionMateriales = new AbortController();
            try {
                const lista = await apiClient.get('/Proxy/Materiales', null, { signal: peticionMateriales.signal });
                if (!Array.isArray(lista)) throw new Error('El servidor respondió algo inesperado. Intenta de nuevo.');
                disponibles = lista.filter(m => m.cantidadDisponible > 0)
                    .map(m => ({ id: m.id, nombre: m.nombre, unidad: m.unidadMedida, disponible: m.cantidadDisponible }))
                    .sort((a, b) => a.nombre.localeCompare(b.nombre, 'es'));
                // Las líneas ya agregadas se validan contra las existencias más recientes
                for (const linea of usadas) linea.disponible = disponibles.find(m => m.id === linea.materialId)?.disponible ?? 0;
                const elegido = selectMaterial.value;
                pintarOpciones();
                if (elegido) selectMaterial.value = elegido;
                AvisoError.ocultarError(avisoMateriales, selectMaterial);
            } catch (e) {
                if (e.name === 'AbortError') return;
                AvisoError.mostrarError(avisoMateriales, (e.message || 'No se pudo cargar el material.') + ' Puedes terminar sin declarar material.', cargarMateriales);
            }
        }

        // Una línea nueva se revisa junto con las que ya hay: así salen los mismos mensajes que al terminar (repetido, cantidad, existencia)
        $('btnAgregarMaterial').addEventListener('click', () => {
            ocultar(errorTerminar);
            const material = disponibles.find(m => String(m.id) === selectMaterial.value);
            if (!material) { mostrar(errorTerminar, 'Elige un material.'); selectMaterial.focus(); return; }
            const nueva = { materialId: material.id, nombre: material.nombre, unidad: material.unidad, cantidad: Number(cantidad.value), disponible: material.disponible };
            const problema = Trabajo.validarFinalizar('x', [...usadas, nueva]);
            if (problema) { mostrar(errorTerminar, problema); cantidad.focus(); return; }
            usadas.push(nueva);
            pintarUsadas();
            selectMaterial.value = '';
            cantidad.value = '';
            selectMaterial.focus();
        });

        // Enter en la cantidad agrega la línea; sin esto el envío implícito del formulario terminaría la orden sin querer
        cantidad.addEventListener('keydown', evento => {
            if (evento.key !== 'Enter') return;
            evento.preventDefault();
            $('btnAgregarMaterial').click();
        });

        // ---- Pausar ----
        function limpiarPausa() {
            formPausa.reset();
            ocultar(errorPausa);
        }

        formPausa.addEventListener('submit', evento => {
            evento.preventDefault();
            ocultar(errorPausa);
            const cuerpo = Trabajo.cuerpoPausa(motivo.value);
            // Sin motivo válido no sale ninguna petición
            if (!cuerpo) { mostrar(errorPausa, 'Escribe el motivo de la pausa (máximo 500 caracteres).'); motivo.focus(); return; }
            const orden = ctx.orden();
            if (!orden) return;
            ctx.enviar(() => apiClient.put('/Proxy/Ordenes/' + encodeURIComponent(orden.id) + '/Pausa', cuerpo), 'Orden ' + orden.id + ' en pausa.')
                .then(salioBien => { if (salioBien) limpiarPausa(); });
        });

        // ---- Terminar ----
        function limpiarTerminar() {
            formTerminar.reset();
            usadas = [];
            pintarUsadas();
            ocultar(errorTerminar);
        }

        formTerminar.addEventListener('submit', evento => {
            evento.preventDefault();
            ocultar(errorTerminar);
            // Un material elegido o una cantidad escrita sin agregar se perderían en silencio
            if (selectMaterial.value || cantidad.value !== '') {
                mostrar(errorTerminar, 'Tienes un material sin agregar: pulsa "Agregar material" o bórralo.');
                $('btnAgregarMaterial').focus();
                return;
            }
            const problema = Trabajo.validarFinalizar(trabajo.value, usadas);
            if (problema) {
                mostrar(errorTerminar, problema);
                (/trabajo/i.test(problema) ? trabajo : selectMaterial).focus();
                return;
            }
            const orden = ctx.orden();
            if (!orden) return;
            // Solo se limpia si salió bien: con un error o un conflicto el informe y el material quedan como estaban
            ctx.enviar(() => apiClient.put('/Proxy/Ordenes/' + encodeURIComponent(orden.id) + '/Finalizar', Trabajo.cuerpoFinalizar(trabajo.value, usadas)),
                'Trabajo de la orden ' + orden.id + ' terminado.').then(salioBien => { if (salioBien) limpiarTerminar(); });
        });

        // ---- Reanudar ----
        $('btnReanudar').addEventListener('click', () => {
            const orden = ctx.orden();
            if (!orden) return;
            ctx.enviar(() => apiClient.put('/Proxy/Ordenes/' + encodeURIComponent(orden.id) + '/Reanudar'), 'Orden ' + orden.id + ' reanudada.');
        });

        // ---- Cada vez que se muestra una orden ----
        ctx.alMostrar(orden => {
            const enProceso = orden.estado === 'EnProceso';
            bloqueProceso.classList.toggle('d-none', !enProceso);
            panelReanudar.classList.toggle('d-none', orden.estado !== 'EnPausa');
            if (orden.id !== idMostrado) {
                idMostrado = orden.id;
                limpiarPausa();
                limpiarTerminar();
            }
            if (enProceso) cargarMateriales();
        });
    }

    window.PanelEjecucion = { montar };
})();
