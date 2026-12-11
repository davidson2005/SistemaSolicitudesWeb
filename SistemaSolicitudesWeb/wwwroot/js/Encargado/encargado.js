(function () {
    // Lógica pura de las pantallas del jefe ejecutor (Encargado): no toca el DOM para poder probarla con node:test.
    // Reglas, mensajes y orden copiados de la API: SolicitudService (rechazo), CrearOrdenDto + OrdenService.CrearAsync,
    // AutorizacionService (rechazar, reabrir, cancelar), CierreService y PrestamoService.

    const MAXIMO_RECHAZO_SOLICITUD = 250;
    const MAXIMO_TRABAJO = 200;          // OrdenDeTrabajo.MaximoTrabajoARealizar
    const MAXIMO_PROVEEDOR = 100;        // OrdenDeTrabajo.MaximoProveedor
    const MAXIMO_MOTIVO = 500;           // DecisionAutorizacion.MaximoMotivo y CierreService.MaximoMotivo
    const MAXIMO_OBSERVACIONES = 200;    // OrdenHerramienta.MaximoObservaciones
    const MONTO_MAXIMO = 99999999.99;    // OrdenHerramienta.MontoMaximo

    const GESTIONES = Object.freeze([
        { valor: 'Preventivo', texto: 'Preventivo' }, { valor: 'Correctivo', texto: 'Correctivo' },
        { valor: 'Solicitud', texto: 'Por solicitud' }, { valor: 'Programada', texto: 'Programada' }
    ]);
    const PROGRAMAS = Object.freeze([
        { valor: 'Anual', texto: 'Anual' }, { valor: 'Trimestral', texto: 'Trimestral' },
        { valor: 'Extraordinario', texto: 'Extraordinario' }, { valor: 'Infraestructura', texto: 'Infraestructura' }
    ]);
    const PRIORIDADES = ['Normal', 'Urgente'];
    const EJECUCIONES = ['Interno', 'Externo'];

    const vacio = v => (v ?? '').trim() === '';
    // Enum.TryParse(..., ignoreCase: true) + IsDefined
    const enLista = (lista, v) => lista.some(x => x.toLowerCase() === (v ?? '').trim().toLowerCase());
    const error = (campo, mensaje) => ({ campo, mensaje });

    function validarRechazoSolicitud(motivo) {
        if (vacio(motivo)) return 'El motivo del rechazo es obligatorio.';
        // [StringLength(250)] de RechazarSolicitudDto mide el texto tal como llega, sin recortar
        if (motivo.length > MAXIMO_RECHAZO_SOLICITUD) return `El motivo no puede pasar de ${MAXIMO_RECHAZO_SOLICITUD} caracteres.`;
        return null;
    }

    function validarOrden(d, { tiposServicio, tecnicos }) {
        // Atributos de CrearOrdenDto: ModelState responde con el primero, antes del servicio, y NO en el orden en que se declaran:
        // por largo del nombre de la propiedad y luego alfabético (Ejecucion, TipoGestion, FolioSolicitud, TipoServicioId,
        // ProveedorExterno, TrabajoARealizar, ContactoProveedor). Comprobado contra la API local el 2026-12-11. StringLength mide sin recortar
        if (vacio(d.ejecucion)) return error('ejecucion', 'Selecciona si la orden es interna o externa.');
        if (vacio(d.tipoGestion)) return error('tipoGestion', 'Selecciona el tipo de mantenimiento.');
        if (!(Number.isInteger(d.tipoServicioId) && d.tipoServicioId >= 1)) return error('tipoServicioId', 'Selecciona el tipo de servicio.');
        if ((d.proveedor ?? '').length > MAXIMO_PROVEEDOR) return error('proveedor', `El proveedor no puede pasar de ${MAXIMO_PROVEEDOR} caracteres.`);
        if (vacio(d.trabajo)) return error('trabajo', 'Describe el trabajo a realizar.');
        if (d.trabajo.length > MAXIMO_TRABAJO) return error('trabajo', `El trabajo a realizar no puede pasar de ${MAXIMO_TRABAJO} caracteres.`);
        if ((d.contacto ?? '').length > MAXIMO_PROVEEDOR) return error('contacto', `El contacto del proveedor no puede pasar de ${MAXIMO_PROVEEDOR} caracteres.`);

        // OrdenService.CrearAsync
        if (!enLista(GESTIONES.map(g => g.valor), d.tipoGestion)) return error('tipoGestion', 'Selecciona el tipo de mantenimiento.');
        if (d.tipoGestion.trim().toLowerCase() === 'programada' && !enLista(PROGRAMAS.map(p => p.valor), d.programa))
            return error('programa', 'Selecciona el programa de mantenimiento.');
        if (!vacio(d.prioridad) && !enLista(PRIORIDADES, d.prioridad)) return error('prioridad', 'La prioridad no es válida.');
        if (!enLista(EJECUCIONES, d.ejecucion)) return error('ejecucion', 'Selecciona si la orden es interna o externa.');
        if (d.ejecucion.trim().toLowerCase() === 'interno') {
            if (d.tecnicoId != null && !tecnicos.some(t => t.id === d.tecnicoId && t.activo)) return error('tecnicoId', 'Selecciona un técnico activo.');
        } else {
            if (vacio(d.proveedor)) return error('proveedor', 'Escribe el nombre del proveedor externo.');
            if (d.proveedor.trim().length > MAXIMO_PROVEEDOR) return error('proveedor', `El nombre del proveedor no puede pasar de ${MAXIMO_PROVEEDOR} caracteres.`);
            if (vacio(d.contacto)) return error('contacto', 'Escribe un teléfono o correo de contacto del proveedor.');
            if (d.contacto.trim().length > MAXIMO_PROVEEDOR) return error('contacto', `El contacto del proveedor no puede pasar de ${MAXIMO_PROVEEDOR} caracteres.`);
        }
        if (!tiposServicio.some(t => t.id === d.tipoServicioId && t.activo)) return error('tipoServicioId', 'El tipo de servicio seleccionado no existe.');
        return null;
    }

    const MENSAJE_MOTIVO = {
        rechazo: 'Escribe el motivo del rechazo.',
        reabrir: 'Escribe la nota para reabrir la autorización.',
        cancelar: 'Escribe el motivo de la cancelación.'
    };
    function validarMotivoAutorizacion(accion, motivo) {
        if (vacio(motivo)) return MENSAJE_MOTIVO[accion];
        if (motivo.trim().length > MAXIMO_MOTIVO) return `El motivo no puede pasar de ${MAXIMO_MOTIVO} caracteres.`;
        return null;
    }

    // La contraseña no se recorta ni se guarda: solo se revisa que haya algo escrito
    const validarCierre = contrasena => (contrasena ? null : 'Escribe tu contraseña para cerrar la orden.');
    function validarNoCierre(motivo) {
        if (vacio(motivo)) return 'Escribe el motivo por el que no cierras la orden.';
        if (motivo.trim().length > MAXIMO_MOTIVO) return `El motivo no puede pasar de ${MAXIMO_MOTIVO} caracteres.`;
        return null;
    }

    // PrestamoService.ValidarTexto: "Escribe {nombre}." y "{Nombre} no puede pasar de 200 caracteres." (texto tal cual de la API)
    function validarTexto(texto, obligatorio, nombre) {
        const limpio = (texto ?? '').trim();
        if (!limpio) return obligatorio ? `Escribe ${nombre}.` : null;
        if (limpio.length > MAXIMO_OBSERVACIONES) return `${nombre.charAt(0).toUpperCase()}${nombre.slice(1)} no puede pasar de ${MAXIMO_OBSERVACIONES} caracteres.`;
        return null;
    }
    const valorParaCobrar = p => p.valorReposicionAlPerder ?? p.valorReposicion;

    function validarPrestamo(accion, { texto, condicionId = null }, { condiciones, prestamo }) {
        switch (accion) {
            case 'rechazo': return validarTexto(texto, true, 'el motivo');
            case 'devolucion':
                return validarTexto(texto, false, 'las observaciones')
                    ?? (condicionId != null && !condiciones.some(c => c.id === condicionId) ? 'La condición elegida no existe.' : null);
            case 'perdida':
                return validarTexto(texto, true, 'la observación')
                    ?? (!(prestamo.valorReposicion > 0) ? 'La herramienta no tiene valor de reposición. Captúralo en la herramienta antes de reportar la pérdida.' : null)
                    ?? (prestamo.valorReposicion * prestamo.cantidad > MONTO_MAXIMO
                        ? 'El monto a cobrar por estas piezas pasa del máximo que se puede registrar. Ajusta el valor de reposición.' : null);
            case 'cobro':
                return validarTexto(texto, false, 'las observaciones')
                    ?? (!(valorParaCobrar(prestamo) > 0) ? 'La herramienta no tiene valor de reposición. Captúralo en la herramienta antes de cobrar.' : null);
            default: return null;
        }
    }

    function montoACobrar(p) {
        const valor = valorParaCobrar(p);
        return valor > 0 ? Math.round(valor * p.cantidad * 100) / 100 : null;
    }

    const ACCIONES = {
        aceptar: id => 'se aceptaría la solicitud ' + id,
        rechazarSolicitud: id => 'se rechazaría la solicitud ' + id + ' con tu motivo',
        crearOrden: id => 'se crearía la orden de la solicitud ' + id,
        validar: id => 'se validaría el dictamen de la orden ' + id + ' y pasaría al subdirector',
        rechazo: id => 'se rechazaría la autorización de la orden ' + id,
        reabrir: id => 'se reabriría la autorización de la orden ' + id,
        cancelar: id => 'se cancelaría la orden ' + id,
        cerrar: id => 'se cerraría la orden ' + id,
        noCerrar: id => 'se regresaría la orden ' + id + ' al técnico con tu motivo',
        entregar: id => 'se entregaría la herramienta del préstamo ' + id,
        rechazarPrestamo: id => 'se rechazaría la petición del préstamo ' + id,
        devolucion: id => 'se recibiría la herramienta del préstamo ' + id,
        perdida: id => 'se reportaría como perdida la herramienta del préstamo ' + id,
        cobro: id => 'se registraría el cobro del préstamo ' + id
    };
    // Sin conectar no se cambia nada; conectado, la pantalla dice lo que pasó (cada script arma su texto)
    const textoResultado = (accion, id, conectado) => (conectado ? '' : 'Pendiente de conectar: aquí ' + ACCIONES[accion](id) + '.');

    function textoCarga(t) {
        const carga = t.carga === 0 ? 'sin órdenes abiertas' : t.carga === 1 ? '1 orden abierta' : t.carga + ' órdenes abiertas';
        return t.nombre + ' · ' + carga;
    }

    const api = {
        MAXIMO_RECHAZO_SOLICITUD, MAXIMO_TRABAJO, MAXIMO_PROVEEDOR, MAXIMO_MOTIVO, MAXIMO_OBSERVACIONES, GESTIONES, PROGRAMAS,
        validarRechazoSolicitud, validarOrden, validarMotivoAutorizacion, validarCierre, validarNoCierre, validarPrestamo, montoACobrar,
        textoResultado, textoCarga
    };
    if (typeof window !== 'undefined') window.Encargado = api;
    if (typeof module !== 'undefined') module.exports = api;
})();
