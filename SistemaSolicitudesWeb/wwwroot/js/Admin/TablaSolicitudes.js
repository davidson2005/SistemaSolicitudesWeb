(function () {
    // Tabla de solicitudes paginada, compartida por DashBoardPrincipal y Solicitudes.
    // La vista debe tener: #tbodySolicitudes, #paginacionSolicitudes, #paginacionTexto,
    // #btnPaginaAnterior y #btnPaginaSiguiente. Las peticiones pasan por apiClient.
    const estados = {
        Pendiente: { texto: 'Pendiente', clase: 'bg-warning-subtle text-warning-emphasis' },
        EnProceso: { texto: 'En proceso', clase: 'bg-primary-subtle text-primary' },
        Completada: { texto: 'Completada', clase: 'bg-success-subtle text-success' },
        Cancelada: { texto: 'Cancelada', clase: 'bg-secondary-subtle text-secondary' }
    };

    function celda(texto) {
        const td = document.createElement('td');
        td.textContent = texto ?? '';
        return td;
    }

    // url: acción de AdminController que devuelve { pagina, tamanoPagina, total, datos }
    // filtros: función que devuelve los parámetros extra (estado, folio, orden...) en cada carga
    function crear({ url, tamanoPagina = 10, filtros = () => ({}), mensajeVacio = 'No hay solicitudes registradas.' }) {
        const $ = id => document.getElementById(id);
        const tbody = $('tbodySolicitudes');
        let paginaActual = 1;
        let peticionActual = null;

        function mostrarMensaje(texto, clase) {
            tbody.innerHTML = '';
            const tr = document.createElement('tr');
            const td = celda(texto);
            td.colSpan = 7;
            td.className = 'text-center py-4 ' + clase;
            tr.appendChild(td);
            tbody.appendChild(tr);
        }

        function pintarFila(s) {
            const tr = document.createElement('tr');
            const folio = celda(s.folio);
            folio.className = 'fw-bold';
            tr.appendChild(folio);
            tr.appendChild(celda(s.tipoServicio));
            tr.appendChild(celda(s.descripcion));
            tr.appendChild(celda(s.solicitante));
            tr.appendChild(celda(s.area));
            tr.appendChild(celda(new Date(s.fecha).toLocaleDateString('es-MX')));

            const est = estados[s.estado] || { texto: s.estado, clase: 'bg-light text-dark' };
            const tdEstado = document.createElement('td');
            const badge = document.createElement('span');
            badge.className = 'badge ' + est.clase;
            badge.textContent = est.texto;
            tdEstado.appendChild(badge);
            tr.appendChild(tdEstado);

            tbody.appendChild(tr);
        }

        async function cargar(pagina = 1) {
            // Si cambian el filtro antes de que responda la petición anterior, se cancela
            if (peticionActual) peticionActual.abort();
            const controlador = new AbortController();
            peticionActual = controlador;

            // Solo se mandan los filtros con valor
            const parametros = { pagina, tamanoPagina };
            Object.entries(filtros() || {}).forEach(([clave, valor]) => {
                if (valor !== undefined && valor !== null && valor !== '') parametros[clave] = valor;
            });

            try {
                const d = await apiClient.get(url, parametros, { signal: controlador.signal });
                if (peticionActual !== controlador) return;
                paginaActual = d.pagina;

                if (!d.datos || d.datos.length === 0) {
                    mostrarMensaje(mensajeVacio, 'text-muted');
                } else {
                    tbody.innerHTML = '';
                    d.datos.forEach(pintarFila);
                }

                const desde = d.total === 0 ? 0 : (d.pagina - 1) * d.tamanoPagina + 1;
                const hasta = Math.min(d.pagina * d.tamanoPagina, d.total);
                $('paginacionTexto').textContent = 'Mostrando ' + desde + '-' + hasta + ' de ' + d.total + ' registros';
                $('btnPaginaAnterior').disabled = d.pagina <= 1;
                $('btnPaginaSiguiente').disabled = hasta >= d.total;
                // d-none en lugar de style.display: .d-flex de Bootstrap usa !important y gana al estilo en línea
                $('paginacionSolicitudes').classList.toggle('d-none', d.total === 0);
            } catch (e) {
                if (e.name === 'AbortError') return;
                mostrarMensaje('No se pudieron cargar las solicitudes.', 'text-danger');
                $('paginacionSolicitudes').classList.add('d-none');
                console.error(e);
            } finally {
                if (peticionActual === controlador) peticionActual = null;
            }
        }

        $('btnPaginaAnterior').addEventListener('click', () => cargar(paginaActual - 1));
        $('btnPaginaSiguiente').addEventListener('click', () => cargar(paginaActual + 1));

        return { cargar };
    }

    window.TablaSolicitudes = { crear };
})();
