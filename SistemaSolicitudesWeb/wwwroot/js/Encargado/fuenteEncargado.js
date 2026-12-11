(function () {
    // Fuente de datos de las pantallas del jefe ejecutor. Hoy son datos de ejemplo en memoria con los nombres de campo del JSON de la
    // API (SolicitudDetalleDto, OrdenListaDto, OrdenDetalleDto, DictamenDto, AutorizacionDto, PrestamoDto). Las órdenes salen de los
    // mismos ejemplos del subdirector (fuenteSubdirector.js) más algunas propias, así todas las pantallas cuentan la misma historia.
    // Al conectar, cada método se cambia por la llamada de su comentario CONECTAR (busca "CONECTAR:") y las pantallas no cambian.
    // Las acciones validan como la API y no modifican nada: terminan en "pendiente de conectar" (decisión de David, 2026-12-10).
    const enNode = typeof module !== 'undefined' && typeof require === 'function';
    const E = enNode ? require('./encargado.js') : window.Encargado;
    const FS = enNode ? require('../Subdirector/fuenteSubdirector.js') : window.FuenteSubdirector;

    const SOLICITUDES = [
        { folio: 'SOL-26-040', descripcion: 'La puerta del aula A-4 no cierra y la chapa está floja.', area: 'Servicios Escolares', solicitante: 'Ana García Pool', edificio: 'Edificio A', lugarFalla: 'Aula A-4', ejecucion: 'Interno', fecha: '2026-12-09T09:20:00', estado: 'Pendiente' },
        { folio: 'SOL-26-041', descripcion: 'Se fue la luz en el laboratorio de química y huele a quemado en el tablero.', area: 'Ciencias Básicas', solicitante: 'Pedro Can Uc', edificio: 'Edificio D', lugarFalla: 'Laboratorio de química', ejecucion: 'Interno', fecha: '2026-12-10T08:05:00', estado: 'Pendiente' },
        { folio: 'SOL-26-042', descripcion: 'Fumigar la biblioteca: hay cucarachas en el área de lectura.', area: 'Biblioteca', solicitante: 'Rosa May Chi', edificio: 'Biblioteca', lugarFalla: 'Área de lectura', ejecucion: 'Externo', fecha: '2026-12-10T11:40:00', estado: 'Pendiente' },
        { folio: 'SOL-26-038', descripcion: 'Gotea el techo del pasillo del edificio C cuando llueve.', area: 'Departamento de Sistemas', solicitante: 'Jorge Ku Pech', edificio: 'Edificio C', lugarFalla: 'Pasillo planta alta', ejecucion: 'Interno', fecha: '2026-12-08T10:00:00', estado: 'Aceptada' },
        { folio: 'SOL-26-039', descripcion: 'Dar mantenimiento al elevador del edificio administrativo.', area: 'Dirección', solicitante: 'Laura Sosa Can', edificio: 'Edificio Administrativo', lugarFalla: 'Elevador', ejecucion: 'Externo', fecha: '2026-12-08T12:30:00', estado: 'Aceptada' }
    ];

    const CATALOGOS = {
        tiposServicio: [
            { id: 1, nombre: 'Electricidad', activo: true }, { id: 2, nombre: 'Plomería', activo: true }, { id: 3, nombre: 'Carpintería', activo: true },
            { id: 4, nombre: 'Pintura', activo: true }, { id: 5, nombre: 'Fumigación', activo: true }, { id: 6, nombre: 'Elevadores', activo: true }
        ],
        // carga: órdenes abiertas (GET api/Ordenes/CargaTecnicos)
        tecnicos: [
            { id: 3, nombre: 'Luis Pérez Cauich', activo: true, carga: 3 }, { id: 4, nombre: 'Jorge Canul May', activo: true, carga: 1 },
            { id: 5, nombre: 'Ana Chi Ku', activo: true, carga: 0 }
        ],
        condiciones: [{ id: 1, nombre: 'Nueva' }, { id: 2, nombre: 'Buena' }, { id: 3, nombre: 'Dañada' }]
    };

    // Copia una orden de ejemplo del subdirector con otro número y otros datos (sus cuatro respuestas)
    function copia(base, n, cambios = {}) {
        const o = structuredClone(base);
        for (const parte of ['orden', 'detalle', 'autorizacion']) o[parte].numControl = n;
        if (o.dictamen) o.dictamen.numControl = n;
        if (cambios.estado) { o.orden.estado = cambios.estado; o.detalle.estado = cambios.estado; }
        if (cambios.autorizacion) o.autorizacion.autorizacion = cambios.autorizacion;
        if (cambios.decisiones) o.autorizacion.decisiones = cambios.decisiones;
        if ('dictamen' in cambios) o.dictamen = cambios.dictamen;
        if (cambios.realizado) { o.orden.trabajoRealizado = cambios.realizado; o.detalle.trabajoRealizado = cambios.realizado; }
        if (cambios.servicio) { o.orden.tipoServicio = cambios.servicio; o.detalle.tipoServicio = cambios.servicio; }
        if (cambios.trabajo) o.detalle.trabajoARealizar = cambios.trabajo;
        return o;
    }

    function ordenesDeEjemplo() {
        const s = structuredClone(FS.EJEMPLO.ordenes);
        const propias = {
            301: copia(s[101], 301, { estado: 'EnDiagnostico', autorizacion: 'PorValidar', decisiones: [] }),
            302: copia(s[102], 302, { estado: 'EnDiagnostico', autorizacion: 'PorValidar', decisiones: [] }),
            401: copia(s[205], 401, {
                estado: 'FinalizadaTecnico', autorizacion: 'NoRequiere', decisiones: [], dictamen: null, servicio: 'Electricidad',
                trabajo: 'Cambiar 2 contactos del aula A-2', realizado: 'Se cambiaron los 2 contactos dañados y se probó con multímetro.'
            }),
            402: copia(s[205], 402, {
                estado: 'FinalizadaTecnico', autorizacion: 'NoRequiere', decisiones: [], dictamen: null, servicio: 'Carpintería',
                trabajo: 'Ajustar las bisagras de 4 puertas del edificio B', realizado: 'Se ajustaron y lubricaron las bisagras; una puerta necesitó tornillos nuevos.'
            })
        };
        return { ...s, ...propias };
    }

    const MATERIALES = {
        205: [{ codigo: 'COD-PVC-1', nombre: 'Codo PVC 1 pulgada', cantidad: 4, unidad: 'pieza' }],
        401: [{ codigo: 'CON-DUP', nombre: 'Contacto dúplex', cantidad: 2, unidad: 'pieza' }, { codigo: 'CIN-AIS', nombre: 'Cinta aislante', cantidad: 1, unidad: 'rollo' }],
        402: [{ codigo: 'TOR-1-4', nombre: 'Tornillo 1/4 con taquete', cantidad: 8, unidad: 'pieza' }]
    };

    // PrestamoDto + valorReposicion (de la herramienta) y valorReposicionAlPerder (lo que se fijó al reportar la pérdida)
    const PRESTAMOS = [
        { id: 21, numControl: 205, codHerramientas: 1, herramienta: 'Taladro percutor', cantidad: 1, tecnicoId: 3, tecnico: 'Luis Pérez Cauich', fechaPrestamo: '2026-11-12T09:30:00', fechaDevolucion: '2026-11-14T13:00:00', estado: 'Devuelta', observaciones: null, montoCobrado: null, fechaCobro: null, valorReposicion: 2350, valorReposicionAlPerder: null },
        { id: 22, numControl: 402, codHerramientas: 3, herramienta: 'Escalera tijera 6', cantidad: 1, tecnicoId: 4, tecnico: 'Jorge Canul May', fechaPrestamo: '2026-12-08T10:00:00', fechaDevolucion: null, estado: 'Prestada', observaciones: null, montoCobrado: null, fechaCobro: null, valorReposicion: 1900, valorReposicionAlPerder: null },
        { id: 23, numControl: 8, codHerramientas: 6, herramienta: 'Pinzas de corte', cantidad: 2, tecnicoId: 5, tecnico: 'Ana Chi Ku', fechaPrestamo: '2026-12-09T08:15:00', fechaDevolucion: null, estado: 'Prestada', observaciones: null, montoCobrado: null, fechaCobro: null, valorReposicion: 175, valorReposicionAlPerder: null },
        { id: 24, numControl: 9, codHerramientas: 2, herramienta: 'Multímetro digital', cantidad: 1, tecnicoId: 4, tecnico: 'Jorge Canul May', fechaPrestamo: '2026-12-10T09:00:00', fechaDevolucion: null, estado: 'Solicitada', observaciones: null, montoCobrado: null, fechaCobro: null, valorReposicion: 4200, valorReposicionAlPerder: null },
        { id: 25, numControl: 301, codHerramientas: 1, herramienta: 'Taladro percutor', cantidad: 2, tecnicoId: 3, tecnico: 'Luis Pérez Cauich', fechaPrestamo: '2026-12-10T10:30:00', fechaDevolucion: null, estado: 'Solicitada', observaciones: null, montoCobrado: null, fechaCobro: null, valorReposicion: 2350, valorReposicionAlPerder: null },
        { id: 26, numControl: 203, codHerramientas: 7, herramienta: 'Rodillo 9 pulgadas', cantidad: 1, tecnicoId: 5, tecnico: 'Ana Chi Ku', fechaPrestamo: '2026-11-25T09:00:00', fechaDevolucion: null, estado: 'Perdida', observaciones: 'Se quedó en la azotea del edificio B y no apareció.', montoCobrado: null, fechaCobro: null, valorReposicion: 0, valorReposicionAlPerder: 95 }
    ];

    function error(status, mensaje, campo) {
        const e = new Error(mensaje);
        e.status = status;
        if (campo) e.campo = campo;
        return e;
    }

    function crear() {
        const solicitudes = structuredClone(SOLICITUDES);
        const ordenes = ordenesDeEjemplo();
        const prestamos = structuredClone(PRESTAMOS);
        const catalogos = structuredClone(CATALOGOS);
        const todas = () => Object.values(ordenes);

        const deLaSolicitud = folio => {
            const s = solicitudes.find(x => x.folio === folio);
            if (!s) throw error(404, 'No existe la solicitud ' + folio + '.');
            return s;
        };
        const deLaOrden = n => {
            const o = ordenes[n];
            if (!o) throw error(404, 'No existe la orden ' + n + '.');
            return o;
        };
        const delPrestamo = id => {
            const p = prestamos.find(x => x.id === id);
            if (!p) throw error(404, 'No existe el préstamo ' + id + '.');
            return p;
        };
        const si = (mensaje, campo) => { if (mensaje) throw error(400, mensaje, campo); };

        return {
            // CONECTAR: true. Con true, tras una acción el elemento sale de la lista y el aviso dice lo que pasó de verdad
            conectado: false,

            // ---- Solicitudes ----
            // CONECTAR: GET /Proxy/Solicitudes?estado=Pendiente (paginada: pedir varias páginas o un tamaño mayor)
            async solicitudesPorAceptar() { return structuredClone(solicitudes.filter(s => s.estado === 'Pendiente')); },
            // CONECTAR: GET /Proxy/Ordenes/SolicitudesDisponibles (SolicitudParaOrdenDto: folio, descripcion, area, ejecucion)
            async solicitudesSinOrden() { return structuredClone(solicitudes.filter(s => s.estado === 'Aceptada')); },
            // CONECTAR: GET /Proxy/Solicitudes/{folio}
            async solicitud(folio) { return structuredClone(deLaSolicitud(folio)); },
            // CONECTAR (hueco de la API): GET api/Catalogos/TiposServicio es solo SUPER_ADMIN y su OpcionDto no trae `activo`: hace
            // falta abrirlo al jefe ejecutor (o un endpoint de tipos activos). Técnicos: GET /Proxy/Ordenes/CargaTecnicos devuelve
            // CargaTecnicoDto { tecnicoId, nombre, ordenesAbiertas }: mapear a { id, nombre, carga, activo: true }
            async catalogosOrden() { return structuredClone({ tiposServicio: catalogos.tiposServicio, tecnicos: catalogos.tecnicos }); },
            // CONECTAR: PUT /Proxy/Solicitudes/{folio}/Aceptar
            async aceptar(folio) { deLaSolicitud(folio); },
            // CONECTAR: PUT /Proxy/Solicitudes/{folio}/Rechazar { motivo }
            async rechazarSolicitud(folio, motivo) { si(E.validarRechazoSolicitud(motivo), 'motivo'); deLaSolicitud(folio); },
            // CONECTAR: POST /Proxy/Ordenes { folioSolicitud, tipoServicioId, trabajoARealizar, tipoGestion, programa, prioridad, ejecucion,
            // tecnicoId, proveedorExterno, contactoProveedor } → { numControl }
            async crearOrden(datos) {
                const falla = E.validarOrden(datos, catalogos);
                if (falla) throw error(400, falla.mensaje, falla.campo);
                deLaSolicitud(datos.folio);
            },

            // ---- Autorizaciones ----
            // CONECTAR: GET /Proxy/Ordenes?autorizacion=PorValidar (hueco del diseño del subdirector: hoy la lista no filtra por autorización)
            async porValidar() { return structuredClone(todas().filter(o => o.autorizacion.autorizacion === 'PorValidar').map(o => o.orden)); },
            // CONECTAR: GET /Proxy/Ordenes?autorizacion=Rechazada, sin las canceladas
            async rechazadas() {
                return structuredClone(todas().filter(o => o.autorizacion.autorizacion === 'Rechazada' && o.orden.estado !== 'Cancelada').map(o => o.orden));
            },
            // CONECTAR: GET /Proxy/Ordenes/{n}, /Dictamen (404 → null) y /Autorizacion
            async detalleOrden(n) { return structuredClone(deLaOrden(n).detalle); },
            async dictamen(n) { return structuredClone(deLaOrden(n).dictamen); },
            async autorizacion(n) { return structuredClone(deLaOrden(n).autorizacion); },
            // CONECTAR: PUT /Proxy/Ordenes/{n}/Autorizacion/Validar
            async validar(n) { deLaOrden(n); },
            // CONECTAR: PUT /Proxy/Ordenes/{n}/Autorizacion/Rechazar { motivo }
            async rechazarAutorizacion(n, motivo) { si(E.validarMotivoAutorizacion('rechazo', motivo), 'motivo'); deLaOrden(n); },
            // CONECTAR: PUT /Proxy/Ordenes/{n}/Autorizacion/Reabrir { motivo }
            async reabrir(n, nota) { si(E.validarMotivoAutorizacion('reabrir', nota), 'motivo'); deLaOrden(n); },
            // CONECTAR: PUT /Proxy/Ordenes/{n}/Autorizacion/Cancelar { motivo }
            async cancelarOrden(n, motivo) { si(E.validarMotivoAutorizacion('cancelar', motivo), 'motivo'); deLaOrden(n); },

            // ---- Cierre ----
            // CONECTAR: GET /Proxy/Ordenes?estado=FinalizadaTecnico (paginada)
            async porCerrar() { return structuredClone(todas().filter(o => o.orden.estado === 'FinalizadaTecnico').map(o => o.orden)); },
            // CONECTAR: GET /Proxy/Ordenes/{n}/Materiales. OrdenMaterialDto trae unidadMedida (no unidad) y no trae codigo
            async materiales(n) { deLaOrden(n); return structuredClone(MATERIALES[n] ?? []); },
            // CONECTAR: GET /Proxy/Prestamos?numControl={n}
            async prestamosDeOrden(n) { return structuredClone(prestamos.filter(p => p.numControl === n)); },
            // CONECTAR: PUT /Proxy/Ordenes/{n}/Cierre { contrasena }. Aquí la contraseña NO se compara ni se guarda
            async cerrar(n, contrasena) {
                si(E.validarCierre(contrasena), 'contrasena');
                deLaOrden(n);
                if (prestamos.some(p => p.numControl === n && p.estado === 'Prestada'))
                    throw error(409, 'La orden tiene herramientas prestadas sin devolver. Recíbelas o repórtalas como perdidas antes de cerrarla.');
            },
            // CONECTAR: PUT /Proxy/Ordenes/{n}/Cierre/Rechazo { motivo }
            async noCerrar(n, motivo) { si(E.validarNoCierre(motivo), 'motivo'); deLaOrden(n); },

            // ---- Préstamos ----
            // CONECTAR: GET /Proxy/Prestamos?estado={estado}&pagina= (pagina: 20 por omisión, 50 como máximo). Hueco de la API:
            // PrestamoDto no expone el valor de reposición ni el que se fijó al perder (el cobro usa ese); GET /Proxy/Herramientas/{cod}
            // solo da el actual. Hace falta agregarlos a PrestamoDto para mostrar cuánto se cobraría
            async prestamos(estado) { return structuredClone(prestamos.filter(p => p.estado === estado)); },
            // CONECTAR (hueco de la API): CatalogosAdmin es solo SUPER_ADMIN y no hay otro endpoint de condiciones para este rol
            async condiciones() { return structuredClone(catalogos.condiciones); },
            // CONECTAR: PUT /Proxy/Prestamos/{id}/Entrega
            async entregar(id) { delPrestamo(id); },
            // CONECTAR: PUT /Proxy/Prestamos/{id}/Rechazo { observaciones }
            async rechazarPrestamo(id, motivo) { const p = delPrestamo(id); si(E.validarPrestamo('rechazo', { texto: motivo }, { condiciones: catalogos.condiciones, prestamo: p }), 'texto'); },
            // CONECTAR: PUT /Proxy/Prestamos/{id}/Devolucion { observaciones, condicionId }
            async recibir(id, { observaciones, condicionId }) {
                const p = delPrestamo(id);
                si(E.validarPrestamo('devolucion', { texto: observaciones, condicionId }, { condiciones: catalogos.condiciones, prestamo: p }), 'texto');
            },
            // CONECTAR: PUT /Proxy/Prestamos/{id}/Perdida { observaciones }
            async perdida(id, observacion) { const p = delPrestamo(id); si(E.validarPrestamo('perdida', { texto: observacion }, { condiciones: catalogos.condiciones, prestamo: p }), 'texto'); },
            // CONECTAR: PUT /Proxy/Prestamos/{id}/Cobro { observaciones }
            async cobrar(id, observaciones) { const p = delPrestamo(id); si(E.validarPrestamo('cobro', { texto: observaciones }, { condiciones: catalogos.condiciones, prestamo: p }), 'texto'); }
        };
    }

    const api = { crear };
    if (typeof window !== 'undefined') window.FuenteEncargado = api;
    if (typeof module !== 'undefined') module.exports = api;
})();
