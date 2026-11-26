(function () {
    // Vista Solicitudes: tabla completa con filtro por estado, orden y folio,
    // más la columna Acciones (ver, aceptar, rechazar, generar OT, ver OT, motivo).
    // Las URLs vienen de la vista (data-attributes del contenedor #vistaSolicitudes).
    const contenedor = document.getElementById('vistaSolicitudes');
    const $ = id => document.getElementById(id);
    const urls = contenedor.dataset;

    // El folio llega del buscador (/Admin/Solicitudes?folio=...) y el controlador lo pone en data-folio
    let estado = '';
    let folio = contenedor.dataset.folio || '';
    let folioSeleccionado = null;

    const modal = id => bootstrap.Modal.getOrCreateInstance($(id));
    const fecha = apiClient.fechaLarga;

    // ---------- Acciones por estado ----------

    // Qué botones lleva cada estado (en el orden en que se muestran).
    // Una aceptada genera su OT; si ya tiene una (y no está cancelada) se puede ver.
    function accionesDe(s) {
        switch (s.estado) {
            case 'PorAprobar': return ['ver', 'rechazar']; // aprobar lo hace el jefe del área en su pantalla
            case 'Pendiente': return ['ver', 'aceptar', 'rechazar'];
            case 'Aceptada': return s.estadoOrden && s.estadoOrden !== 'Cancelada' ? ['ver', 'verOrden'] : ['ver', 'generarOrden'];
            case 'Rechazada': return ['ver', 'motivo'];
            default: return ['ver'];
        }
    }

    const botonesAccion = {
        ver: { icono: 'bi-eye', clase: 'Accion-Ver', titulo: 'Ver solicitud', accion: verSolicitud },
        aceptar: { icono: 'bi-check-circle', clase: 'Accion-Aceptar', titulo: 'Aceptar', accion: abrirAceptar },
        rechazar: { icono: 'bi-x-circle', clase: 'Accion-Rechazar', titulo: 'Rechazar', accion: abrirRechazar },
        generarOrden: { icono: 'bi-file-earmark-check', clase: 'Accion-Orden', titulo: 'Generar OT', accion: generarOrden },
        verOrden: { icono: 'bi-file-earmark-text', clase: 'Accion-Orden', titulo: 'Ver OT', accion: verOrden },
        motivo: { icono: 'bi-info-circle', clase: 'Accion-Info', titulo: 'Motivo del rechazo', accion: verSolicitud }
    };

    function crearAcciones(s) {
        const grupo = document.createElement('div');
        grupo.className = 'd-inline-flex gap-1';
        accionesDe(s).forEach(clave => {
            const def = botonesAccion[clave];
            const boton = document.createElement('button');
            boton.type = 'button';
            boton.className = 'Accion ' + def.clase;
            boton.title = def.titulo;
            boton.setAttribute('aria-label', def.titulo + ' ' + s.folio);
            boton.setAttribute('data-bs-toggle', 'tooltip');
            const icono = document.createElement('i');
            icono.className = 'bi ' + def.icono;
            boton.appendChild(icono);
            boton.addEventListener('click', () => {
                bootstrap.Tooltip.getInstance(boton)?.hide();
                def.accion(s.folio);
            });
            grupo.appendChild(boton);
            new bootstrap.Tooltip(boton, { trigger: 'hover focus' });
        });
        return grupo;
    }

    // Muestra la fila (dt y dd con data-fecha="id") solo si la fecha existe
    function mostrarFechaOpcional(id, valor) {
        contenedor.querySelectorAll('[data-fecha="' + id + '"]').forEach(el => el.classList.toggle('d-none', !valor));
        $(id).textContent = valor ? fecha(valor) : '';
    }

    // Ver solicitud (y el motivo cuando está rechazada)
    async function verSolicitud(folioVer) {
        $('verFolio').textContent = folioVer;
        $('verCargando').textContent = 'Cargando...';
        $('verCargando').classList.remove('d-none');
        $('verDatos').classList.add('d-none');
        $('verMotivo').classList.add('d-none');
        modal('modalVerSolicitud').show();

        try {
            const d = await apiClient.get(urls.urlDetalle, { folio: folioVer });
            const badge = TablaSolicitudes.badgeEstado(d.estado);
            $('verEstado').className = badge.className;
            $('verEstado').textContent = badge.textContent;
            $('verFecha').textContent = fecha(d.fecha);
            mostrarFechaOpcional('verFechaRespuesta', d.fechaRespuesta);
            $('verSolicitante').textContent = d.solicitante;
            $('verCorreo').textContent = d.correoSolicitante;
            $('verArea').textContent = d.area;
            // Las solicitudes anteriores no tienen edificio ni lugar
            $('verLugar').textContent = d.edificio ? d.edificio + (d.lugarFalla ? ' · ' + d.lugarFalla : '') : 'Sin especificar';
            $('verTipoServicio').textContent = d.tipoServicio;
            $('verEjecucion').textContent = ({ Interno: 'Interna', Externo: 'Externa' })[d.ejecucion] || 'Sin especificar';
            $('verDescripcion').textContent = d.descripcion;
            if (d.motivoRechazo) {
                $('verMotivoTexto').textContent = d.motivoRechazo;
                $('verMotivo').classList.remove('d-none');
            }
            $('verCargando').classList.add('d-none');
            $('verDatos').classList.remove('d-none');
        } catch (e) {
            $('verCargando').textContent = e.message || 'No se pudo cargar la solicitud.';
            console.error(e);
        }
    }

    // Ver la orden de trabajo de una solicitud en proceso
    async function verOrden(folioVer) {
        $('ordenNumero').textContent = '';
        $('ordenCargando').textContent = 'Cargando...';
        $('ordenCargando').classList.remove('d-none');
        $('ordenDatos').classList.add('d-none');
        modal('modalVerOrden').show();

        try {
            const d = await apiClient.get(urls.urlDetalle, { folio: folioVer });
            const o = d.orden;
            if (!o) {
                $('ordenCargando').textContent = 'Esta solicitud todavía no tiene orden de trabajo.';
                return;
            }
            $('ordenNumero').textContent = '#' + o.numControl;
            $('ordenFolio').textContent = d.folio;
            $('ordenEstado').textContent = o.estado;
            $('ordenTipoServicio').textContent = o.tipoServicio;
            $('ordenTecnico').textContent = o.tecnico || 'Sin asignar';
            $('ordenFecha').textContent = fecha(o.fecha);
            $('ordenTrabajo').textContent = o.trabajoARealizar;
            $('ordenRealizado').textContent = o.trabajoRealizado || 'Pendiente';
            $('ordenCargando').classList.add('d-none');
            $('ordenDatos').classList.remove('d-none');
        } catch (e) {
            $('ordenCargando').textContent = e.message || 'No se pudo cargar la orden de trabajo.';
            console.error(e);
        }
    }

    // Generar OT: abre la vista Órdenes con el folio y ahí se abre el modal "Nueva orden"
    function generarOrden(folioOrden) {
        cargarVista(urls.urlGenerarOrden + '?' + new URLSearchParams({ folio: folioOrden }).toString());
    }

    function abrirAceptar(folioAceptar) {
        folioSeleccionado = folioAceptar;
        $('aceptarFolio').textContent = folioAceptar;
        $('aceptarError').classList.add('d-none');
        $('btnConfirmarAceptar').disabled = false;
        modal('modalAceptarSolicitud').show();
    }

    function abrirRechazar(folioRechazar) {
        folioSeleccionado = folioRechazar;
        $('rechazarFolio').textContent = folioRechazar;
        $('rechazarMotivo').value = '';
        $('rechazarMotivo').classList.remove('is-invalid');
        $('rechazarError').classList.add('d-none');
        $('btnConfirmarRechazar').disabled = false;
        modal('modalRechazarSolicitud').show();
    }

    function mostrarError(id, e) {
        $(id).textContent = e.message || 'No se pudo completar la acción.';
        $(id).classList.remove('d-none');
        console.error(e);
    }

    $('btnConfirmarAceptar').addEventListener('click', async () => {
        const boton = $('btnConfirmarAceptar');
        boton.disabled = true;
        try {
            await apiClient.post(urls.urlAceptar + '?' + new URLSearchParams({ folio: folioSeleccionado }));
            modal('modalAceptarSolicitud').hide();
            tabla.recargar();
            cargarResumen();
        } catch (e) {
            mostrarError('aceptarError', e);
            boton.disabled = false;
        }
    });

    $('btnConfirmarRechazar').addEventListener('click', async () => {
        const motivo = $('rechazarMotivo').value.trim();
        if (!motivo) {
            $('rechazarMotivo').classList.add('is-invalid');
            $('rechazarMotivo').focus();
            return;
        }
        const boton = $('btnConfirmarRechazar');
        boton.disabled = true;
        try {
            await apiClient.post(urls.urlRechazar + '?' + new URLSearchParams({ folio: folioSeleccionado }), { motivo });
            modal('modalRechazarSolicitud').hide();
            tabla.recargar();
            cargarResumen();
        } catch (e) {
            mostrarError('rechazarError', e);
            boton.disabled = false;
        }
    });

    $('rechazarMotivo').addEventListener('input', () => $('rechazarMotivo').classList.remove('is-invalid'));

    // ---------- Tarjetas ----------

    // 45 -> "45 min", 150 -> "2.5 h", 3000 -> "2.1 días"
    function formatoTiempo(minutos) {
        if (minutos === null || minutos === undefined) return 'Sin datos';
        if (minutos < 60) return Math.round(minutos) + ' min';
        const horas = minutos / 60;
        if (horas < 48) return horas.toFixed(1) + ' h';
        return (horas / 24).toFixed(1) + ' días';
    }

    async function cargarResumen() {
        try {
            const d = await apiClient.get(urls.urlResumen);
            $('kpiSolicitudesHoy').textContent = d.solicitudesHoy;
            $('kpiTiempoRespuesta').textContent = formatoTiempo(d.tiempoRespuestaMinutos);
            $('kpiPorAtender').textContent = d.porAtender;
            // Si la API respondió, el sistema está en línea
            $('kpiSistemaActivo').textContent = 'En línea';
        } catch (e) {
            $('kpiSistemaActivo').textContent = 'Sin conexión';
            console.error(e);
        }
    }

    // ---------- Tabla y filtros ----------

    const tabla = TablaSolicitudes.crear({
        url: urls.urlSolicitudes,
        tamanoPagina: 10,
        filtros: () => ({ estado, folio, orden: $('ordenSolicitudes').value }),
        mensajeVacio: 'No hay solicitudes con ese filtro.',
        acciones: crearAcciones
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

    // Al registrar una solicitud se vuelve a la primera página para verla y se actualizan las tarjetas
    $('btnNuevaSolicitud').addEventListener('click', () => NuevaSolicitud.abrir(() => {
        tabla.cargar(1);
        cargarResumen();
    }));

    $('btnQuitarFolio').addEventListener('click', () => {
        folio = '';
        mostrarFolio();
        tabla.cargar(1);
    });

    mostrarFolio();
    tabla.cargar(1);
    cargarResumen();
})();
