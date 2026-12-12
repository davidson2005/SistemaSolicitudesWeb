(function () {
    // Lógica pura de las pantallas del subdirector: no toca el DOM para poder probarla con node:test.

    // El motivo de un rechazo de la autorización no puede pasar de 500 caracteres (DecisionAutorizacion.MaximoMotivo).
    // Es distinto del rechazo de una solicitud (250, Resolucion.cuerpoRechazo): no se reusa aquel
    const MAXIMO_MOTIVO = 500;

    // El cuerpo del PUT .../Autorizacion/Rechazar, o null si el motivo no es válido (entonces no se manda nada)
    function cuerpoRechazo(motivo) {
        const limpio = (motivo ?? '').trim();
        return limpio === '' || limpio.length > MAXIMO_MOTIVO ? null : { motivo: limpio };
    }

    function textoResultado(accion, numControl, conectado) {
        if (!conectado) {
            return accion === 'vistoBueno'
                ? 'Pendiente de conectar: aquí se daría el visto bueno a la orden ' + numControl + '.'
                : 'Pendiente de conectar: aquí se rechazaría la orden ' + numControl + ' con tu motivo.';
        }
        return accion === 'vistoBueno'
            ? 'Visto bueno dado a la orden ' + numControl + '. El gasto pasó a Finanzas.'
            : 'Orden ' + numControl + ' rechazada. El jefe ejecutor verá tu motivo.';
    }

    // Cuenta lo mismo que valida cuerpoRechazo (sin espacios al principio ni al final): nunca "503 de 500" sin error
    const textoContador = valor => (valor ?? '').trim().length + ' de ' + MAXIMO_MOTIVO + ' caracteres';

    // El detalle vacío tras resolver una orden (conectado): si ya no queda ninguna, no se pide elegir
    const textoDetalleVacio = total => (total > 0 ? 'Elige una orden de la lista.' : 'No quedan órdenes esperando tu visto bueno.');

    function textoPendientes(total) {
        if (total === 0) return 'No hay órdenes esperando tu visto bueno.';
        return total === 1 ? '1 orden espera tu visto bueno' : total + ' órdenes esperan tu visto bueno';
    }

    // Una orden externa tiene proveedor y no técnico (OrdenListaDto y OrdenDetalleDto traen proveedorExterno)
    const esExterna = orden => typeof orden?.proveedorExterno === 'string' && orden.proveedorExterno !== '';

    // Urgentes primero; después la que lleva más tiempo esperando; empate por número de orden
    function ordenarPendientes(ordenes) {
        const urgencia = o => (o.prioridad === 'Urgente' ? 0 : 1);
        return [...ordenes].sort((a, b) =>
            urgencia(a) - urgencia(b)
            || String(a.fechaRealizacion).localeCompare(String(b.fechaRealizacion))
            || a.numControl - b.numControl);
    }

    // La API manda las decisiones en el orden en que se tomaron (por Id): la última del paso es la vigente
    function ultimaDecisionDelPaso(decisiones, paso) {
        const delPaso = (decisiones ?? []).filter(d => d.paso === paso);
        return delPaso.length ? delPaso[delPaso.length - 1] : null;
    }

    const PASOS = {
        PorValidar: 'Validación del jefe ejecutor',
        PorVoBo: 'Visto bueno del subdirector',
        PorPresupuesto: 'Finanzas',
        // La reapertura y la cancelación se guardan con el paso Rechazada
        Rechazada: 'Después del rechazo'
    };
    const RESOLUCIONES = { Aprobada: 'Aprobada', Rechazada: 'Rechazada', Reabierta: 'Reabierta', Cancelada: 'Orden cancelada' };

    const textoPaso = paso => (Object.hasOwn(PASOS, paso) ? PASOS[paso] : paso);
    const textoResolucion = resolucion => (Object.hasOwn(RESOLUCIONES, resolucion) ? RESOLUCIONES[resolucion] : resolucion);
    // En el paso del visto bueno una decisión solo puede ser Aprobada o Rechazada
    const textoDecision = resolucion => (resolucion === 'Aprobada' ? 'Visto bueno' : textoResolucion(resolucion));

    // Los 8 valores de EstadoOrden dichos para quien autoriza (Trabajo.textoEstado habla al técnico y no conoce Cerrada ni Cancelada)
    const ESTADOS = {
        PorAsignar: 'Por asignar',
        Asignada: 'Asignada',
        EnDiagnostico: 'En diagnóstico',
        EnProceso: 'En proceso',
        EnPausa: 'En pausa',
        FinalizadaTecnico: 'Terminada por el técnico',
        Cerrada: 'Cerrada',
        Cancelada: 'Cancelada'
    };
    const textoEstadoOrden = estado => (Object.hasOwn(ESTADOS, estado) ? ESTADOS[estado] : estado);

    // En qué va el gasto de una orden que ya pasó por el visto bueno. Una orden cancelada gana sobre la autorización
    function textoDondeVa(autorizacion, estado, textoEstado = textoEstadoOrden) {
        if (estado === 'Cancelada') return 'Orden cancelada';
        switch (autorizacion) {
            case 'PorPresupuesto': return 'En Finanzas';
            case 'Autorizada': return 'Gasto autorizado · ' + textoEstado(estado);
            case 'Rechazada': return 'Rechazada: espera al jefe ejecutor';
            case 'PorValidar': return 'Reabierta: la revisa el jefe ejecutor';
            case 'PorVoBo': return 'Espera otra vez el visto bueno';
            default: return autorizacion;
        }
    }

    // Una fila por orden con la última decisión tomada en el paso del visto bueno (de quien sea: también SUPER_ADMIN)
    function filasHistorial(items, textoEstado) {
        return items.flatMap(({ orden, autorizacion }) => {
            const decision = ultimaDecisionDelPaso(autorizacion?.decisiones, 'PorVoBo');
            if (!decision) return [];
            return [{
                numControl: orden.numControl,
                tipoServicio: orden.tipoServicio,
                resolucion: decision.resolucion,
                fecha: decision.fecha,
                usuario: decision.usuario,
                dondeVa: textoDondeVa(autorizacion.autorizacion, orden.estado, textoEstado)
            }];
        });
    }

    const filtrarHistorial = (filas, filtro) => (filtro ? filas.filter(f => f.resolucion === filtro) : [...filas]);

    function ordenarHistorial(filas, orden) {
        const signo = orden === 'antiguas' ? 1 : -1;
        return [...filas].sort((a, b) => signo * String(a.fecha).localeCompare(String(b.fecha)) || a.numControl - b.numControl);
    }

    // Tras abrir o cerrar el motivo, o tras una acción, la página cambia de alto y se desplaza: lo que queda bajo el puntero ya
    // no es el botón que se pulsó. Durante esta espera los botones de acción ignoran los clics, así el segundo clic de un doble
    // clic nunca cae en "Sí, rechazar" ni en "Dar visto bueno" (visto en el navegador). 600 ms cubre el doble clic de Windows (500)
    const ESPERA_TRAS_CAMBIO_MS = 600;

    function enfriamiento(ms, reloj = () => Date.now()) {
        let hasta = 0;
        return {
            marcar() { hasta = reloj() + ms; },
            activo() { return reloj() < hasta; }
        };
    }

    const MONEDA = new Intl.NumberFormat('es-MX', { minimumFractionDigits: 2, maximumFractionDigits: 2 });
    const textoMoneda = valor => (valor == null ? '' : '$' + MONEDA.format(valor));

    function textoFecha(iso) {
        if (!iso) return '';
        return new Date(iso).toLocaleDateString('es-MX', { day: '2-digit', month: '2-digit', year: 'numeric' });
    }

    const api = {
        MAXIMO_MOTIVO, cuerpoRechazo, textoResultado, textoPendientes, esExterna, ordenarPendientes, ultimaDecisionDelPaso,
        textoPaso, textoResolucion, textoDecision, textoDondeVa, filasHistorial, filtrarHistorial, ordenarHistorial, textoMoneda, textoFecha,
        ESPERA_TRAS_CAMBIO_MS, enfriamiento, textoEstadoOrden, textoContador, textoDetalleVacio
    };
    if (typeof window !== 'undefined') window.VistoBueno = api;
    if (typeof module !== 'undefined') module.exports = api;
})();
