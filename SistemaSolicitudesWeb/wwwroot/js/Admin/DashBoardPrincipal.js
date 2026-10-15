(function () {
    // Las peticiones pasan por apiClient (wwwroot/js/apiClient.js), que carga el layout
    // Las URLs vienen de la vista (data-attributes del contenedor #dashboardPrincipal)
    // La tabla de solicitudes recientes la dibuja TablaSolicitudes.js
    const contenedorDashboard = document.getElementById('dashboardPrincipal');
    const urlResumen = contenedorDashboard.dataset.urlResumen;
    const urlSolicitudes = contenedorDashboard.dataset.urlSolicitudes;

    const $ = id => document.getElementById(id);

    async function cargarResumen() {
        try {
            const d = await apiClient.get(urlResumen);

            $('kpiSolicitudesPendientes').textContent = d.solicitudesPendientes;
            if (d.solicitudesHoy > 0) {
                $('badgeSolicitudesHoy').textContent = '+' + d.solicitudesHoy + ' hoy';
                $('badgeSolicitudesHoy').style.display = '';
            }
            $('kpiOrdenesActivas').textContent = d.ordenesActivas;
            $('kpiHerramientas').textContent = d.herramientasDisponibles;
            $('kpiTecnicos').textContent = d.tecnicosAsignados + ' / ' + d.totalTecnicos;
            $('kpiTecnicosPorcentaje').textContent = d.totalTecnicos > 0
                ? Math.round(d.tecnicosAsignados * 100 / d.totalTecnicos) + '%'
                : '0%';
            $('kpiFinalizados').textContent = d.mantenimientosFinalizados;

            $('eficienciaValor').textContent = d.eficienciaMes + '%';
            $('eficienciaBarra').style.width = Math.min(d.eficienciaMes, 100) + '%';
            $('eficienciaObjetivo').textContent = d.objetivoEficiencia;

            const contenedor = $('contenedorAlertas');
            contenedor.innerHTML = '';
            if (!d.alertas || d.alertas.length === 0) {
                contenedor.innerHTML = '<p class="text-muted small mb-0">No hay alertas por ahora.</p>';
            } else {
                d.alertas.forEach(a => {
                    const div = document.createElement('div');
                    div.className = 'alert alert-' + (a.tipo === 'danger' ? 'danger' : 'warning') + ' py-2 px-3 small mb-2';
                    div.textContent = a.mensaje;
                    contenedor.appendChild(div);
                });
            }
        } catch (e) {
            $('contenedorAlertas').innerHTML = '<p class="text-danger small mb-0">No se pudo cargar el resumen.</p>';
            console.error(e);
        }
    }

    $('fechaHoy').textContent = new Date().toLocaleDateString('es-MX', { day: 'numeric', month: 'long', year: 'numeric' });

    cargarResumen();
    TablaSolicitudes.crear({ url: urlSolicitudes, tamanoPagina: 5 }).cargar(1);
})();
