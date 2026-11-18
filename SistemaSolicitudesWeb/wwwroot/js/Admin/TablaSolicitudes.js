(function () {
    // Tabla de solicitudes paginada, compartida por DashBoardPrincipal y Solicitudes.
    // La vista debe tener: #tbodySolicitudes, #paginacionSolicitudes, #paginacionTexto,
    // #btnPaginaAnterior y #btnPaginaSiguiente. Las peticiones pasan por apiClient.
    const estados = {
        PorAprobar: { texto: 'Por aprobar', clase: 'bg-primary-subtle text-primary-emphasis' },
        Pendiente: { texto: 'Pendiente', clase: 'bg-warning-subtle text-warning-emphasis' },
        Aceptada: { texto: 'Aceptada', clase: 'bg-info-subtle text-info-emphasis' },
        Rechazada: { texto: 'Rechazada', clase: 'bg-danger-subtle text-danger' },
        Cancelada: { texto: 'Cancelada', clase: 'bg-secondary-subtle text-secondary' }
    };

    // Estado de la orden de trabajo, que se muestra debajo del de la solicitud aceptada
    const estadosOrden = {
        PorAsignar: 'OT por asignar',
        Asignada: 'OT asignada',
        EnDiagnostico: 'OT en diagnóstico',
        EnProceso: 'OT en proceso',
        EnPausa: 'OT en pausa',
        FinalizadaTecnico: 'OT finalizada',
        Cerrada: 'OT cerrada',
        Cancelada: 'OT cancelada'
    };

    function celda(texto) {
        const td = document.createElement('td');
        td.textContent = texto ?? '';
        return td;
    }

    // Para que otras vistas (por ejemplo el modal de Solicitudes) usen los mismos colores
    function badgeEstado(estado) {
        const est = estados[estado] || { texto: estado, clase: 'bg-light text-dark' };
        const badge = document.createElement('span');
        badge.className = 'badge ' + est.clase;
        badge.textContent = est.texto;
        return badge;
    }

    // url: acción de AdminController que devuelve { pagina, tamanoPagina, total, datos }
    // filtros: función que devuelve los parámetros extra (estado, folio, orden...) en cada carga
    // acciones: opcional, función (solicitud) => elemento para la última columna; si no se pasa
    //           no se dibuja la columna (el dashboard no la usa)
    function crear({ url, tamanoPagina = 6, filtros = () => ({}), mensajeVacio = 'No hay solicitudes registradas.', acciones = null }) {
        const $ = id => document.getElementById(id);
        const tbody = $('tbodySolicitudes');
        // Las filas de mensaje ocupan todas las columnas del encabezado
        const columnas = tbody.closest('table').querySelectorAll('thead th').length || 7;
        let paginaActual = 1;
        let peticionActual = null;

        // Cierra los tooltips de Bootstrap de las filas antes de borrarlas (si no, se quedan flotando)
        function limpiarFilas() {
            if (window.bootstrap) {
                tbody.querySelectorAll('[data-bs-toggle="tooltip"]').forEach(el => bootstrap.Tooltip.getInstance(el)?.dispose());
            }
            tbody.innerHTML = '';
        }

        function mostrarMensaje(texto, clase) {
            limpiarFilas();
            const tr = document.createElement('tr');
            const td = celda(texto);
            td.colSpan = columnas;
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

            const tdEstado = document.createElement('td');
            tdEstado.appendChild(badgeEstado(s.estado));
            if (s.estadoOrden) {
                const orden = document.createElement('div');
                orden.className = 'text-muted small';
                orden.textContent = estadosOrden[s.estadoOrden] || s.estadoOrden;
                tdEstado.appendChild(orden);
            }
            tr.appendChild(tdEstado);

            if (acciones) {
                const tdAcciones = document.createElement('td');
                tdAcciones.className = 'text-end text-nowrap';
                const contenido = acciones(s);
                if (contenido) tdAcciones.appendChild(contenido);
                tr.appendChild(tdAcciones);
            }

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
                    limpiarFilas();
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

        // recargar: vuelve a pedir la página actual (después de aceptar o rechazar)
        return { cargar, recargar: () => cargar(paginaActual) };
    }

    window.TablaSolicitudes = { crear, badgeEstado };
})();
