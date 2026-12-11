(function () {
    // Fuente de datos de las pantallas del subdirector. Hoy son datos de ejemplo en memoria, con los mismos nombres de campo
    // que el JSON de la API (OrdenListaDto, OrdenDetalleDto, DictamenDto y AutorizacionDto). Al conectar, cada método se
    // cambia por la llamada que indica su comentario CONECTAR (busca "CONECTAR:") y las pantallas no cambian.
    // Las acciones no modifican nada: los botones terminan en "pendiente de conectar" (decisión de David, 2026-12-10).
    const VB = typeof module !== 'undefined' && typeof require === 'function' ? require('./vistoBueno.js') : window.VistoBueno;

    const JEFE_EJECUTOR = 'Mario Uc Canché';
    const SUBDIRECTORA = 'Rosa Medina Pech';
    const FINANZAS = 'Laura Chi Ek';
    const ADMINISTRADOR = 'Jorge Ehuan Can';

    // Un texto de exactamente 500 caracteres, el máximo de la solicitud y del dictamen, para probar que nada se desborda
    const largo = texto => texto.repeat(Math.ceil(500 / texto.length)).slice(0, 500);

    const foto = (id, fecha) => ({
        id, tipoContenido: 'image/jpeg', tamano: 850000 + id * 1000,
        hashSha256: id.toString(16).padStart(64, '0'), fecha
    });

    const decision = (paso, resolucion, usuario, fecha, extra = {}) =>
        ({ paso, resolucion, usuario, fecha, motivo: null, partida: null, montoAutorizado: null, ...extra });

    // Arma las cuatro respuestas de una orden a partir de lo que la distingue. Lo demás sale con valores de una orden común
    function orden(d) {
        const externa = Boolean(d.proveedor);
        const tecnico = externa ? null : d.tecnico ?? 'Luis Pérez Cauich';
        const lista = {
            numControl: d.n, tipoGestion: 'Correctivo', tipoServicio: d.servicio, tecnico,
            proveedorExterno: externa ? d.proveedor : null, fechaRealizacion: d.fecha, trabajoRealizado: d.realizado ?? null, programa: null,
            estado: d.estado, prioridad: d.prioridad ?? 'Normal', fechaVerificacion: d.verificacion ?? null, cantidadMateriales: 0
        };
        const detalle = {
            numControl: d.n, folioSolicitud: d.folio, estado: d.estado, tipoGestion: 'Correctivo', programa: null,
            prioridad: lista.prioridad, ejecucion: externa ? 'Externo' : 'Interno', tipoServicio: d.servicio,
            trabajoARealizar: d.trabajo, trabajoRealizado: d.realizado ?? null, tecnicoId: externa ? null : 3, tecnico,
            proveedorExterno: lista.proveedorExterno, fechaRealizacion: d.fecha, diasEstimados: externa ? null : d.dias ?? 3,
            solicitante: d.solicitante ?? 'Ana García Pool', area: d.area ?? 'Laboratorio de Redes',
            edificio: d.edificio ?? 'Edificio K', lugarFalla: d.lugar ?? 'Aula K-3', descripcionSolicitud: d.descripcion
        };
        const dictamen = externa ? null : {
            id: d.n, numControl: d.n, tecnico, fecha: d.fechaDictamen ?? d.fecha, descripcion: d.diagnostico,
            requiereCompra: true, costoEstimado: d.costo, refacciones: d.refacciones ?? null, diasEstimados: detalle.diasEstimados,
            fotos: Array.from({ length: d.fotos ?? 2 }, (_, i) => foto(d.n * 10 + i + 1, d.fechaDictamen ?? d.fecha))
        };
        const autorizacion = {
            numControl: d.n, autorizacion: d.autorizacion, partida: d.partida ?? null, montoAutorizado: d.monto ?? null,
            costoEstimado: externa ? null : d.costo,
            cotizacion: d.partida ? { id: d.n, tipoContenido: 'application/pdf', tamano: 240000, hashSha256: 'c'.repeat(64), fecha: d.fechaFinanzas } : null,
            decisiones: d.decisiones ?? []
        };
        return { orden: lista, detalle, dictamen, autorizacion };
    }

    // Validación del jefe ejecutor, visto bueno de la subdirectora y autorización de Finanzas, cada una un día después
    const validada = fecha => decision('PorValidar', 'Aprobada', JEFE_EJECUTOR, fecha);
    const conVistoBueno = (f1, f2, usuario = SUBDIRECTORA) => [validada(f1), decision('PorVoBo', 'Aprobada', usuario, f2)];
    const autorizada = (f1, f2, f3, partida, monto, usuario) => [
        ...conVistoBueno(f1, f2, usuario),
        decision('PorPresupuesto', 'Aprobada', FINANZAS, f3, { partida, montoAutorizado: monto })
    ];

    const ORDENES = [
        // ---------- Esperan el visto bueno ----------
        orden({
            n: 101, folio: 'SOL-26-031', servicio: 'Plomería', estado: 'EnDiagnostico', autorizacion: 'PorVoBo', fecha: '2026-12-01T09:15:00',
            trabajo: 'Cambiar la tubería de alimentación del lavabo', descripcion: 'El lavabo del baño de hombres gotea por debajo y moja el piso.',
            area: 'Servicios Escolares', edificio: 'Edificio A', lugar: 'Baño de hombres, planta baja',
            diagnostico: 'La tubería de cobre está picada en dos tramos. Hay que cambiar 3 metros y las llaves de paso.',
            costo: 1850, refacciones: '3 m de tubo de cobre de 1/2", 2 llaves de paso, soldadura', fechaDictamen: '2026-12-02T11:00:00',
            decisiones: [validada('2026-12-03T10:00:00')]
        }),
        orden({
            n: 102, folio: 'SOL-26-034', servicio: 'Aire acondicionado', estado: 'EnDiagnostico', autorizacion: 'PorVoBo', prioridad: 'Urgente',
            fecha: '2026-12-04T08:40:00', trabajo: 'Revisar el minisplit que no enfría',
            descripcion: 'El aire del centro de datos no enfría; los servidores están a 31 °C.', area: 'Centro de Cómputo', edificio: 'Edificio C',
            lugar: 'Centro de datos', diagnostico: 'El compresor no arranca aunque se cambió el capacitor. Hay que cambiar el compresor.',
            costo: 4850, refacciones: 'Compresor rotativo de 18,000 BTU, gas R410A', dias: 2, fotos: 3, fechaDictamen: '2026-12-04T13:00:00',
            decisiones: [validada('2026-12-04T16:30:00')]
        }),
        orden({
            n: 103, folio: 'SOL-26-036', servicio: 'Impermeabilización', estado: 'Asignada', autorizacion: 'PorVoBo', fecha: '2026-12-05T10:00:00',
            proveedor: 'Impermeabilizantes y Recubrimientos Industriales del Golfo de México, S.A. de C.V. (impermeabilizantes-recubrimientos-golfo.com.mx)',
            trabajo: 'Impermeabilizar la azotea del edificio D', descripcion: 'Se filtra agua en tres salones cuando llueve.',
            area: 'Ciencias Básicas', edificio: 'Edificio D', lugar: 'Azotea'
        }),
        orden({
            n: 104, folio: 'SOL-26-022', servicio: 'Herrería', estado: 'Asignada', autorizacion: 'PorVoBo', fecha: '2026-11-24T09:30:00',
            proveedor: 'Herrería Hernández', trabajo: 'Cambiar el portón del estacionamiento',
            descripcion: 'El portón del estacionamiento de maestros ya no cierra y la bisagra está rota.',
            area: 'Recursos Materiales', edificio: 'Estacionamiento', lugar: 'Portón de maestros',
            decisiones: [
                decision('PorVoBo', 'Rechazada', SUBDIRECTORA, '2026-11-26T12:00:00', { motivo: 'Falta una segunda cotización para comparar.' }),
                decision('Rechazada', 'Reabierta', JEFE_EJECUTOR, '2026-12-02T09:00:00', { motivo: 'Ya se pidió la segunda cotización; Finanzas la sube con la autorización.' })
            ]
        }),
        orden({
            n: 105, folio: 'SOL-26-037', servicio: 'Electricidad', estado: 'EnDiagnostico', autorizacion: 'PorVoBo', fecha: '2026-12-06T12:10:00',
            trabajo: 'Revisar el tablero eléctrico del laboratorio de electrónica',
            descripcion: largo('Al encender los osciloscopios se bota la pastilla del tablero <b>principal</b> y se apaga todo el laboratorio. '),
            area: 'Taller de Electrónica', edificio: 'Edificio F', lugar: 'Laboratorio de electrónica 2',
            diagnostico: largo('El tablero tiene pastillas de 20 A para circuitos que piden 30 A y el cableado está calentándose en dos puntos. '),
            costo: 12400, refacciones: '6 pastillas termomagnéticas de 30 A, 40 m de cable calibre 10, barras de tierra', dias: 4,
            fechaDictamen: '2026-12-07T10:00:00', decisiones: [validada('2026-12-08T09:00:00')]
        }),
        orden({
            n: 106, folio: 'SOL-26-038', servicio: 'Albañilería', estado: 'EnDiagnostico', autorizacion: 'PorVoBo', fecha: '2026-12-07T08:00:00',
            trabajo: 'Reparar la banqueta frente a la biblioteca', descripcion: 'La banqueta está levantada por las raíces y ya se cayó un alumno.',
            area: 'Biblioteca', edificio: 'Biblioteca', lugar: 'Acceso principal',
            diagnostico: 'Hay que romper 12 m² de banqueta, cortar raíces y volver a colar con malla.', costo: 7200,
            refacciones: 'Cemento, arena, grava, malla electrosoldada', dias: 5, fotos: 6, fechaDictamen: '2026-12-08T12:00:00',
            decisiones: [validada('2026-12-09T09:30:00')]
        }),

        // ---------- Ya pasaron por el visto bueno ----------
        orden({
            n: 201, folio: 'SOL-26-028', servicio: 'Carpintería', estado: 'EnDiagnostico', autorizacion: 'PorPresupuesto', fecha: '2026-11-27T09:00:00',
            trabajo: 'Cambiar la puerta del cubículo 4', descripcion: 'La puerta está hinchada y no cierra.', lugar: 'Cubículo 4',
            diagnostico: 'La puerta de tambor está podrida en la parte baja; hay que cambiarla con su marco.', costo: 3150,
            decisiones: conVistoBueno('2026-11-28T10:00:00', '2026-11-30T11:00:00')
        }),
        orden({
            n: 202, folio: 'SOL-26-029', servicio: 'Pintura', estado: 'Asignada', autorizacion: 'PorPresupuesto', fecha: '2026-11-28T10:00:00',
            proveedor: 'Pinturas del Valle', trabajo: 'Pintar el pasillo del edificio B', descripcion: 'El pasillo está manchado de humedad.',
            edificio: 'Edificio B', lugar: 'Pasillo planta alta',
            decisiones: [decision('PorVoBo', 'Aprobada', SUBDIRECTORA, '2026-12-01T12:00:00')]
        }),
        orden({
            n: 203, folio: 'SOL-26-019', servicio: 'Aire acondicionado', estado: 'EnProceso', autorizacion: 'Autorizada', fecha: '2026-11-18T09:00:00',
            trabajo: 'Cambiar el ventilador del minisplit de la sala de maestros', descripcion: 'El minisplit hace ruido y no saca aire.',
            lugar: 'Sala de maestros', diagnostico: 'El motor del ventilador está quemado.', costo: 2600, partida: '35701', monto: 2600,
            fechaFinanzas: '2026-11-24T10:00:00', decisiones: autorizada('2026-11-19T10:00:00', '2026-11-21T09:00:00', '2026-11-24T10:00:00', '35701', 2600)
        }),
        orden({
            n: 204, folio: 'SOL-26-012', servicio: 'Electricidad', estado: 'Cerrada', autorizacion: 'Autorizada', fecha: '2026-11-10T09:00:00', realizado: 'Se cambiaron las 3 luminarias por LED y se probó el circuito.', verificacion: '2026-11-20T12:00:00',
            trabajo: 'Cambiar 3 luminarias del aula K-5', descripcion: 'Tres lámparas parpadean.', lugar: 'Aula K-5',
            diagnostico: 'Los balastros están dañados; conviene cambiar a luminarias LED.', costo: 5600, partida: '24601', monto: 5900,
            fechaFinanzas: '2026-11-14T10:00:00',
            decisiones: [
                ...conVistoBueno('2026-11-11T10:00:00', '2026-11-12T09:00:00'),
                decision('PorPresupuesto', 'Aprobada', FINANZAS, '2026-11-14T10:00:00',
                    { partida: '24601', montoAutorizado: 5900, motivo: 'La cotización final incluye la instalación.' })
            ]
        }),
        orden({
            n: 205, folio: 'SOL-26-015', servicio: 'Plomería', estado: 'FinalizadaTecnico', autorizacion: 'Autorizada', fecha: '2026-11-12T09:00:00', realizado: 'Se instaló la bomba nueva de 1 HP y se revisó el flotador.',
            trabajo: 'Cambiar la bomba de agua de la cisterna', descripcion: 'No sube agua a los baños del edificio A.', edificio: 'Edificio A', lugar: 'Cisterna',
            diagnostico: 'La bomba de 1 HP está quemada.', costo: 9800, partida: '35101', monto: 9800, fechaFinanzas: '2026-11-17T10:00:00',
            decisiones: autorizada('2026-11-13T10:00:00', '2026-11-14T09:00:00', '2026-11-17T10:00:00', '35101', 9800)
        }),
        orden({
            n: 206, folio: 'SOL-26-025', servicio: 'Aire acondicionado', estado: 'EnDiagnostico', autorizacion: 'Rechazada', fecha: '2026-11-25T09:00:00',
            trabajo: 'Instalar un minisplit nuevo en el cubículo 7', descripcion: 'El cubículo no tiene ventilación.', lugar: 'Cubículo 7',
            diagnostico: 'No hay equipo; se propone comprar uno de 12,000 BTU.', costo: 12500,
            decisiones: [
                validada('2026-11-26T10:00:00'),
                decision('PorVoBo', 'Rechazada', SUBDIRECTORA, '2026-11-27T12:00:00', { motivo: 'Hay un equipo en el almacén que sirve. Reubicarlo.' })
            ]
        }),
        orden({
            n: 207, folio: 'SOL-26-026', servicio: 'Carpintería', estado: 'EnDiagnostico', autorizacion: 'Rechazada', fecha: '2026-11-26T09:00:00',
            trabajo: 'Cambiar 6 sillas de la sala de juntas', descripcion: 'Las sillas están rotas.', lugar: 'Sala de juntas',
            diagnostico: 'Las 6 sillas tienen la base rota; no tienen reparación.', costo: 7200,
            decisiones: [
                ...conVistoBueno('2026-11-27T10:00:00', '2026-11-28T09:00:00'),
                decision('PorPresupuesto', 'Rechazada', FINANZAS, '2026-12-01T10:00:00', { motivo: 'La partida de mobiliario ya no tiene saldo este año.' })
            ]
        }),
        orden({
            n: 208, folio: 'SOL-26-017', servicio: 'Albañilería', estado: 'Cancelada', autorizacion: 'Rechazada', fecha: '2026-11-14T09:00:00',
            trabajo: 'Cambiar el piso del edificio C', descripcion: 'El piso está levantado en el pasillo.', edificio: 'Edificio C', lugar: 'Pasillo',
            diagnostico: 'Hay que cambiar 80 m² de piso.', costo: 48000,
            decisiones: [
                validada('2026-11-15T10:00:00'),
                decision('PorVoBo', 'Rechazada', SUBDIRECTORA, '2026-11-17T12:00:00', { motivo: 'El monto rebasa lo que se puede autorizar por solicitud. Dividir por áreas.' }),
                decision('Rechazada', 'Cancelada', JEFE_EJECUTOR, '2026-11-18T09:00:00', { motivo: 'Se harán tres solicitudes, una por área.' })
            ]
        }),
        orden({
            n: 209, folio: 'SOL-26-021', servicio: 'Electricidad', estado: 'EnDiagnostico', autorizacion: 'PorValidar', fecha: '2026-11-20T09:00:00',
            trabajo: 'Cambiar los contactos del laboratorio de cómputo 1', descripcion: 'Varios contactos no tienen corriente.',
            lugar: 'Laboratorio de cómputo 1', diagnostico: 'Hay 14 contactos quemados.', costo: 2100,
            decisiones: [
                validada('2026-11-21T10:00:00'),
                decision('PorVoBo', 'Rechazada', SUBDIRECTORA, '2026-11-22T12:00:00', { motivo: 'Confirmar si los contactos son polarizados.' }),
                decision('Rechazada', 'Reabierta', JEFE_EJECUTOR, '2026-11-25T09:00:00', { motivo: 'El técnico confirmó que sí; se ajustó el dictamen.' })
            ]
        }),
        orden({
            n: 210, folio: 'SOL-26-020', servicio: 'Cerrajería', estado: 'EnProceso', autorizacion: 'Autorizada', fecha: '2026-11-19T09:00:00',
            trabajo: 'Cambiar las chapas de la dirección', descripcion: 'Se perdieron las llaves de la dirección.', area: 'Dirección', edificio: 'Edificio A', lugar: 'Dirección',
            diagnostico: 'Hay que cambiar 3 chapas de alta seguridad.', costo: 3900, partida: '29101', monto: 3900, fechaFinanzas: '2026-11-23T10:00:00',
            decisiones: autorizada('2026-11-20T10:00:00', '2026-11-21T09:00:00', '2026-11-23T10:00:00', '29101', 3900, ADMINISTRADOR)
        }),
        orden({
            n: 211, folio: 'SOL-26-033', servicio: 'Plomería', estado: 'EnDiagnostico', autorizacion: 'PorPresupuesto', prioridad: 'Urgente',
            fecha: '2026-12-03T07:50:00', trabajo: 'Destapar el drenaje de la cafetería', descripcion: 'El drenaje de la cafetería está tapado y huele mal.',
            area: 'Cafetería', edificio: 'Cafetería', lugar: 'Cocina', diagnostico: 'El drenaje está colapsado en un tramo de 4 m.', costo: 6300,
            decisiones: conVistoBueno('2026-12-03T12:00:00', '2026-12-03T17:00:00')
        })
    ];

    const EJEMPLO = {
        ordenes: Object.fromEntries(ORDENES.map(o => [o.orden.numControl, o])),
        pendientes: [101, 102, 103, 104, 105, 106],
        historial: [104, 201, 202, 203, 204, 205, 206, 207, 208, 209, 210, 211]
    };

    function error(status, mensaje) {
        const e = new Error(mensaje);
        e.status = status;
        return e;
    }

    function crear() {
        const datos = structuredClone(EJEMPLO);
        const deLaOrden = n => {
            const o = datos.ordenes[n];
            if (!o) throw error(404, 'No existe la orden ' + n + '.');
            return o;
        };

        return {
            // CONECTAR: true. Con true, tras una acción la orden sale de la lista y el aviso dice lo que pasó de verdad
            conectado: false,

            // CONECTAR: GET api/Ordenes?autorizacion=PorVoBo (hueco 1 del diseño: hoy la lista no filtra por autorización)
            async pendientes() {
                return structuredClone(datos.pendientes.map(n => datos.ordenes[n].orden));
            },

            // CONECTAR: GET api/Ordenes/{n}
            async detalle(n) {
                return structuredClone(deLaOrden(n).detalle);
            },

            // CONECTAR: GET api/Ordenes/{n}/Dictamen (una externa no tiene dictamen: la API responde 404 y aquí es null)
            async dictamen(n) {
                return structuredClone(deLaOrden(n).dictamen);
            },

            // CONECTAR: GET api/Ordenes/{n}/Autorizacion
            async autorizacion(n) {
                return structuredClone(deLaOrden(n).autorizacion);
            },

            // CONECTAR: hueco 2 del diseño. Hoy serían GET api/Ordenes y un GET api/Ordenes/{n}/Autorizacion por orden;
            // conviene un endpoint que traiga, por orden, la última decisión del paso PorVoBo y la autorización actual
            async historial() {
                return structuredClone(datos.historial.map(n => ({ orden: datos.ordenes[n].orden, autorizacion: datos.ordenes[n].autorizacion })));
            },

            // CONECTAR: await apiClient.put('/Proxy/Ordenes/' + n + '/Autorizacion/VistoBueno') (sin cuerpo; 409 si la orden ya
            // no está en PorVoBo). No devuelve nada: la pantalla decide con `conectado`, que al conectar pasa a true
            async darVistoBueno(n) {
                deLaOrden(n);
            },

            // CONECTAR: await apiClient.put('/Proxy/Ordenes/' + n + '/Autorizacion/Rechazar', VB.cuerpoRechazo(motivo))
            // (la API revisa el motivo antes que la orden). No devuelve nada, igual que darVistoBueno
            async rechazar(n, motivo) {
                if (VB.cuerpoRechazo(motivo) === null) {
                    throw error(400, (motivo ?? '').trim() === ''
                        ? 'Escribe el motivo del rechazo.'
                        : 'El motivo no puede pasar de ' + VB.MAXIMO_MOTIVO + ' caracteres.');
                }
                deLaOrden(n);
            },

            // CONECTAR: GET api/Ordenes/{n}/Dictamen/Fotos/{id} → '/Proxy/Ordenes/' + n + '/Dictamen/Fotos/' + id
            urlFoto(n, id) {
                return null;
            },

            // CONECTAR: GET api/Ordenes/{n}/Autorizacion/Cotizacion → '/Proxy/Ordenes/' + n + '/Autorizacion/Cotizacion'
            urlCotizacion(n) {
                return null;
            }
        };
    }

    const api = { crear, EJEMPLO };
    if (typeof window !== 'undefined') window.FuenteSubdirector = api;
    if (typeof module !== 'undefined') module.exports = api;
})();
