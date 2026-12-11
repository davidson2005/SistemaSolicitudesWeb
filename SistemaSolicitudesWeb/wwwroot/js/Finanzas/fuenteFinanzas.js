(function () {
    // Fuente de datos de las pantallas de Finanzas. Hoy son datos de ejemplo en memoria: los MISMOS que usa el subdirector
    // (fuenteSubdirector.js), así las dos pantallas cuentan la misma historia de cada orden. Los campos son los del JSON de la API
    // (OrdenListaDto, OrdenDetalleDto, DictamenDto y AutorizacionDto). Al conectar, cada método se cambia por la llamada que indica
    // su comentario CONECTAR (busca "CONECTAR:") y las pantallas no cambian.
    // Las acciones validan y no modifican nada: terminan en "pendiente de conectar" (decisión de David, 2026-12-10).
    const enNode = typeof module !== 'undefined' && typeof require === 'function';
    const AG = enNode ? require('./autorizacionGasto.js') : window.AutorizacionGasto;
    const VB = enNode ? require('../Subdirector/vistoBueno.js') : window.VistoBueno;
    const FS = enNode ? require('../Subdirector/fuenteSubdirector.js') : window.FuenteSubdirector;

    function error(status, mensaje, campo) {
        const e = new Error(mensaje);
        e.status = status;
        if (campo) e.campo = campo;
        return e;
    }

    function crear() {
        const ordenes = structuredClone(FS.EJEMPLO.ordenes);
        const todas = Object.values(ordenes);
        const deLaOrden = n => {
            const o = ordenes[n];
            if (!o) throw error(404, 'No existe la orden ' + n + '.');
            return o;
        };
        const tieneDecisionDeFinanzas = o => o.autorizacion.decisiones.some(d => d.paso === 'PorPresupuesto');

        return {
            // CONECTAR: true. Con true, tras una acción la orden sale de la lista y el aviso dice lo que pasó de verdad
            conectado: false,

            // CONECTAR: GET /Proxy/Ordenes?autorizacion=PorPresupuesto (hueco 1 del diseño del subdirector: hoy la lista no filtra por autorización)
            async pendientes() {
                return structuredClone(todas.filter(o => o.autorizacion.autorizacion === 'PorPresupuesto').map(o => o.orden));
            },

            // CONECTAR: GET /Proxy/Ordenes/{n}
            async detalle(n) { return structuredClone(deLaOrden(n).detalle); },

            // CONECTAR: GET /Proxy/Ordenes/{n}/Dictamen (una externa no tiene dictamen: la API responde 404 y aquí es null)
            async dictamen(n) { return structuredClone(deLaOrden(n).dictamen); },

            // CONECTAR: GET /Proxy/Ordenes/{n}/Autorizacion
            async autorizacion(n) { return structuredClone(deLaOrden(n).autorizacion); },

            // CONECTAR: hueco 2 del diseño del subdirector: hace falta un endpoint con la última decisión del paso PorPresupuesto por orden
            async historial() {
                return structuredClone(todas.filter(tieneDecisionDeFinanzas).map(o => ({ orden: o.orden, autorizacion: o.autorizacion })));
            },

            // CONECTAR: apiClient.postForm('/Proxy/Ordenes/' + n + '/Autorizacion/Autorizar', FormData con AG.cuerpoAutorizacion(datos) y el
            // archivo en "cotizacion") — el proxy ya pasa multipart, como en Tecnico\PanelDictamen.js. La API responde solo { mensaje }: el
            // campo a marcar se deduce comparando con los mensajes de validarAutorizacion (como campoDe en PanelDictamen.js). Una petición de
            // más de 6 MB choca con RequestSizeLimit (sin mensaje) y el limitador "dictamen" puede dar 429. 409 si ya no está en PorPresupuesto
            async autorizar(n, datos, archivo) {
                const o = deLaOrden(n);
                const falla = AG.validarAutorizacion({ ...datos, archivo }, { costoEstimado: o.autorizacion.costoEstimado });
                if (falla) throw error(400, falla.mensaje, falla.campo);
            },

            // CONECTAR: PUT /Proxy/Ordenes/{n}/Autorizacion/Rechazar con VB.cuerpoRechazo(motivo) (la API revisa el motivo antes que la orden)
            async rechazar(n, motivo) {
                if (VB.cuerpoRechazo(motivo) === null) {
                    throw error(400, (motivo ?? '').trim() === ''
                        ? 'Escribe el motivo del rechazo.'
                        : 'El motivo no puede pasar de ' + VB.MAXIMO_MOTIVO + ' caracteres.');
                }
                deLaOrden(n);
            },

        };
    }

    const api = { crear };
    if (typeof window !== 'undefined') window.FuenteFinanzas = api;
    if (typeof module !== 'undefined') module.exports = api;
})();
