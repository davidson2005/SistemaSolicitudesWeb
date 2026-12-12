(function () {
    // Fuente de datos de ejemplo de "Reportes" mientras la vista no está conectada (decisión de David, 2026-12-10).
    // Arma el ReporteDto (camelCase) como ReporteService: mismas columnas, textos de las filas, totales y errores (400 con el mensaje
    // de la API). Para conectar, se reemplaza por GET /Proxy/Reportes/{Ordenes|Prestamos|Materiales}?desde=&hasta=&estado=&tecnicoId=
    // &areaId=&edificioId=&lugarId= en cada lugar marcado con "CONECTAR:". El PDF es el mismo GET con &formato=pdf.
    const R = typeof module !== 'undefined' ? require('./reportes.js') : window.Reportes;

    const EJEMPLO = {
        tecnicos: [{ id: 3, nombre: 'Luis Pech Uc' }, { id: 4, nombre: 'Jorge Canul May' }, { id: 5, nombre: 'Ana Chi Ku' }],
        areas: [{ id: 1, nombre: 'Departamento de Sistemas' }, { id: 2, nombre: 'Dirección' }, { id: 3, nombre: 'Ciencias Básicas' }, { id: 4, nombre: 'Biblioteca' }],
        edificios: [{ id: 1, nombre: 'Edificio A' }, { id: 2, nombre: 'Edificio C' }, { id: 3, nombre: 'Edificio Administrativo' }],
        lugares: [
            { id: 1, edificioId: 1, nombre: 'Aula 1' }, { id: 2, edificioId: 1, nombre: 'Aula 2' },
            { id: 3, edificioId: 2, nombre: 'Laboratorio de Redes' }, { id: 4, edificioId: 2, nombre: 'Baños' },
            { id: 5, edificioId: 3, nombre: 'Dirección' }
        ],
        materiales: [
            { id: 1, codigo: 'CAB-THW-12', nombre: 'Cable THW calibre 12', unidad: 'metro' },
            { id: 2, codigo: 'FOC-LED-60', nombre: 'Foco LED 60 W', unidad: 'pieza' },
            { id: 3, codigo: 'CON-DUP', nombre: 'Contacto dúplex', unidad: 'pieza' },
            { id: 9, codigo: 'PIN-VIN-B', nombre: 'Pintura vinílica blanca', unidad: 'cubeta' }
        ],
        herramientas: [{ id: 1, nombre: 'Taladro percutor' }, { id: 2, nombre: 'Multímetro digital' }, { id: 3, nombre: 'Escalera tijera 6' }],
        // lugarId null = la falla se escribió en "Otro": solo sale por su edificio
        ordenes: [
            { numControl: 1, folio: 'SOL-2026-0003', servicio: 'Electricidad', areaId: 1, tecnicoId: 3, proveedor: null, fecha: '2026-09-02', estado: 'Cerrada', prioridad: 'Normal', autorizacion: 'NoRequiere', monto: null, edificioId: 1, lugarId: 1 },
            { numControl: 2, folio: 'SOL-2026-0007', servicio: 'Plomería', areaId: 3, tecnicoId: 4, proveedor: null, fecha: '2026-10-14', estado: 'Cerrada', prioridad: 'Urgente', autorizacion: 'Autorizada', monto: 3450, edificioId: 2, lugarId: 4 },
            { numControl: 3, folio: 'SOL-2026-0011', servicio: 'Pintura', areaId: 2, tecnicoId: null, proveedor: 'Pinturas del Golfo', fecha: '2026-10-28', estado: 'Cerrada', prioridad: 'Normal', autorizacion: 'Autorizada', monto: 12800, edificioId: 3, lugarId: 5 },
            { numControl: 4, folio: 'SOL-2026-0015', servicio: 'Electricidad', areaId: 1, tecnicoId: 3, proveedor: null, fecha: '2026-11-12', estado: 'FinalizadaTecnico', prioridad: 'Normal', autorizacion: 'NoRequiere', monto: null, edificioId: 1, lugarId: 2 },
            { numControl: 8, folio: 'SOL-2026-0019', servicio: 'Electricidad', areaId: 1, tecnicoId: 5, proveedor: null, fecha: '2026-11-25', estado: 'EnProceso', prioridad: 'Urgente', autorizacion: 'NoRequiere', monto: null, edificioId: 2, lugarId: 3 },
            { numControl: 9, folio: 'SOL-2026-0021', servicio: 'Plomería', areaId: 4, tecnicoId: 4, proveedor: null, fecha: '2026-12-01', estado: 'EnDiagnostico', prioridad: 'Normal', autorizacion: 'PorValidar', monto: null, edificioId: 2, lugarId: null },
            { numControl: 11, folio: 'SOL-2026-0024', servicio: 'Pintura', areaId: 2, tecnicoId: null, proveedor: null, fecha: '2026-12-04', estado: 'Cancelada', prioridad: 'Normal', autorizacion: 'NoRequiere', monto: null, edificioId: 3, lugarId: 5 },
            { numControl: 12, folio: 'SOL-2026-0026', servicio: 'Carpintería', areaId: 3, tecnicoId: null, proveedor: null, fecha: '2026-12-08', estado: 'PorAsignar', prioridad: 'Normal', autorizacion: 'NoRequiere', monto: null, edificioId: 1, lugarId: 1 }
        ],
        prestamos: [
            { id: 1, numControl: 1, herramientaId: 3, tecnicoId: 3, piezas: 1, prestada: '2026-09-02', devuelta: '2026-09-03', estado: 'Devuelta', cobrado: null },
            { id: 2, numControl: 2, herramientaId: 1, tecnicoId: 4, piezas: 1, prestada: '2026-10-14', devuelta: null, estado: 'Cobrada', cobrado: 2350 },
            { id: 3, numControl: 4, herramientaId: 2, tecnicoId: 3, piezas: 1, prestada: '2026-11-12', devuelta: '2026-11-13', estado: 'Devuelta', cobrado: null },
            { id: 4, numControl: 8, herramientaId: 3, tecnicoId: 5, piezas: 1, prestada: '2026-11-25', devuelta: null, estado: 'Prestada', cobrado: null },
            { id: 5, numControl: 8, herramientaId: 1, tecnicoId: 5, piezas: 2, prestada: '2026-11-26', devuelta: null, estado: 'Prestada', cobrado: null },
            { id: 6, numControl: 9, herramientaId: 1, tecnicoId: 4, piezas: 1, prestada: '2026-12-02', devuelta: null, estado: 'Solicitada', cobrado: null }
        ],
        consumos: [
            { numControl: 1, materialId: 2, cantidad: 6 }, { numControl: 1, materialId: 1, cantidad: 25 },
            { numControl: 2, materialId: 3, cantidad: 2 }, { numControl: 4, materialId: 2, cantidad: 4 },
            { numControl: 4, materialId: 3, cantidad: 3 }, { numControl: 8, materialId: 1, cantidad: 40 },
            { numControl: 3, materialId: 9, cantidad: 6 }
        ]
    };

    function fallo(mensaje) {
        const error = new Error(mensaje);
        error.status = 400;
        return error;
    }

    function hoyLocal() {
        const d = new Date();
        return d.getFullYear() + '-' + String(d.getMonth() + 1).padStart(2, '0') + '-' + String(d.getDate()).padStart(2, '0');
    }

    // Fecha y hora locales sin zona ('AAAA-MM-DDTHH:mm:ss'), como las devuelve la API: new Date() la lee como hora local
    function ahoraLocal() {
        const d = new Date();
        const dos = n => String(n).padStart(2, '0');
        return hoyLocal() + 'T' + dos(d.getHours()) + ':' + dos(d.getMinutes()) + ':' + dos(d.getSeconds());
    }

    const fechaCorta = texto => texto.split('-').reverse().join('/'); // dd/MM/yyyy
    const dinero = n => n.toLocaleString('es-MX', { style: 'currency', currency: 'MXN', minimumFractionDigits: 2 });

    // datos: para las pruebas (por ejemplo, más de 2000 órdenes); la pantalla usa el ejemplo
    function crear(datos = EJEMPLO) {
        const d = structuredClone(datos);
        const nombre = (lista, id) => lista.find(x => x.id === id)?.nombre;
        const orden = n => d.ordenes.find(o => o.numControl === n);
        const responsable = o => o.tecnicoId != null ? nombre(d.tecnicos, o.tecnicoId) : o.proveedor;

        // Rango(), Estado() y UbicacionInvalidaAsync() de la API, en su orden
        function comenzar(filtro, tipo) {
            const hoy = hoyLocal();
            const error = R.validarFiltro(filtro, { hoy, lugares: d.lugares, estados: R.estadosDe(tipo) });
            if (error) throw fallo(error);
            const { desde, hasta } = R.rangoEfectivo(filtro, hoy);
            const estado = filtro.estado ? R.estadosDe(tipo).find(e => e.valor.toLowerCase() === filtro.estado.trim().toLowerCase()).valor : null;
            return { desde, hasta, estado };
        }

        // Filtros de la orden (área de la solicitud, técnico, edificio y lugar)
        const pasaOrden = (o, f) => (f.tecnicoId == null || o.tecnicoId === f.tecnicoId) && (f.areaId == null || o.areaId === f.areaId)
            && (f.edificioId == null || o.edificioId === f.edificioId) && (f.lugarId == null || o.lugarId === f.lugarId);

        function descripcion(f, estado) {
            const filtros = [];
            if (estado) filtros.push('Estado: ' + estado);
            if (f.tecnicoId != null) filtros.push('Técnico: ' + (nombre(d.tecnicos, f.tecnicoId) ?? f.tecnicoId));
            if (f.areaId != null) filtros.push('Área: ' + (nombre(d.areas, f.areaId) ?? f.areaId));
            if (f.edificioId != null) filtros.push('Edificio: ' + (nombre(d.edificios, f.edificioId) ?? f.edificioId));
            if (f.lugarId != null) filtros.push('Lugar: ' + (nombre(d.lugares, f.lugarId) ?? f.lugarId));
            return filtros;
        }

        const nuevo = (titulo, rango, filtros) => ({
            titulo, desde: rango.desde + 'T00:00:00', hasta: rango.hasta + 'T00:00:00', filtros, columnas: [], filas: [], totales: [],
            generado: ahoraLocal(), generadoPor: 'la vista de muestra'
        });
        const tope = total => { if (total > R.MAXIMO_FILAS) throw fallo(R.demasiadas(total)); };
        const enRango = (fecha, r) => fecha >= r.desde && fecha <= r.hasta;
        function contarPor(lista, clave) {
            const grupos = new Map();
            for (const x of lista) grupos.set(clave(x), [...(grupos.get(clave(x)) ?? []), x]);
            return grupos;
        }
        // La API ordena los grupos por el número del enum
        const ordenDeEstado = (tipo, valor) => R.estadosDe(tipo).find(e => e.valor === valor).numero;

        function ordenesFiltradas(filtro, rango) {
            return d.ordenes.filter(o => enRango(o.fecha, rango) && (!rango.estado || o.estado === rango.estado) && pasaOrden(o, filtro));
        }

        return {
            // CONECTAR: GET /Proxy/Reportes/Ordenes?{Reportes.aConsulta(filtro)}
            async ordenes(filtro = {}) {
                const rango = comenzar(filtro, 'ordenes');
                const filas = ordenesFiltradas(filtro, rango);
                tope(filas.length);
                filas.sort((a, b) => a.fecha.localeCompare(b.fecha) || a.numControl - b.numControl);
                const r = nuevo('Reporte de órdenes de trabajo', rango, descripcion(filtro, rango.estado));
                r.columnas = ['Orden', 'Folio', 'Servicio', 'Área', 'Responsable', 'Fecha', 'Estado', 'Prioridad', 'Gasto', 'Monto'];
                r.filas = filas.map(o => [String(o.numControl), o.folio, o.servicio, nombre(d.areas, o.areaId), responsable(o) ?? 'Sin asignar',
                    fechaCorta(o.fecha), o.estado, o.prioridad, o.autorizacion, o.monto != null ? dinero(o.monto) : '—']);
                r.totales.push('Órdenes: ' + filas.length);
                for (const [estado, grupo] of [...contarPor(filas, o => o.estado)].sort((a, b) => ordenDeEstado('ordenes', a[0]) - ordenDeEstado('ordenes', b[0])))
                    r.totales.push(estado + ': ' + grupo.length);
                r.totales.push('Monto autorizado: ' + dinero(filas.reduce((s, o) => s + (o.monto ?? 0), 0)));
                return r;
            },

            // CONECTAR: GET /Proxy/Reportes/Prestamos?{Reportes.aConsulta(filtro)} (la fecha es la de salida de la herramienta)
            async prestamos(filtro = {}) {
                const rango = comenzar(filtro, 'prestamos');
                const filas = d.prestamos.filter(p => {
                    const o = orden(p.numControl);
                    return enRango(p.prestada, rango) && (!rango.estado || p.estado === rango.estado)
                        && (filtro.tecnicoId == null || p.tecnicoId === filtro.tecnicoId) && pasaOrden(o, { ...filtro, tecnicoId: null });
                });
                tope(filas.length);
                filas.sort((a, b) => a.prestada.localeCompare(b.prestada) || a.id - b.id);
                const r = nuevo('Reporte de préstamos de herramientas', rango, descripcion(filtro, rango.estado));
                r.columnas = ['Orden', 'Herramienta', 'Técnico', 'Área', 'Piezas', 'Prestada', 'Devuelta', 'Estado', 'Cobrado'];
                r.filas = filas.map(p => [String(p.numControl), nombre(d.herramientas, p.herramientaId), nombre(d.tecnicos, p.tecnicoId),
                    nombre(d.areas, orden(p.numControl).areaId), String(p.piezas), fechaCorta(p.prestada), p.devuelta ? fechaCorta(p.devuelta) : '—',
                    p.estado, p.cobrado != null ? dinero(p.cobrado) : '—']);
                r.totales.push('Préstamos: ' + filas.length);
                for (const [estado, grupo] of [...contarPor(filas, p => p.estado)].sort((a, b) => ordenDeEstado('prestamos', a[0]) - ordenDeEstado('prestamos', b[0])))
                    r.totales.push(estado + ': ' + grupo.length + ' (' + grupo.reduce((s, p) => s + p.piezas, 0) + ' pieza(s))');
                r.totales.push('Cobrado por pérdidas: ' + dinero(filas.reduce((s, p) => s + (p.cobrado ?? 0), 0)));
                return r;
            },

            // CONECTAR: GET /Proxy/Reportes/Materiales?{Reportes.aConsulta(filtro)} (las líneas de consumo de las órdenes que pasan los filtros)
            async materiales(filtro = {}) {
                const rango = comenzar(filtro, 'materiales');
                const numeros = new Set(ordenesFiltradas(filtro, rango).map(o => o.numControl));
                const filas = d.consumos.filter(c => numeros.has(c.numControl));
                tope(filas.length);
                filas.sort((a, b) => orden(a.numControl).fecha.localeCompare(orden(b.numControl).fecha) || a.numControl - b.numControl || a.materialId - b.materialId);
                const material = id => d.materiales.find(m => m.id === id);
                const r = nuevo('Reporte de consumo de materiales', rango, descripcion(filtro, rango.estado));
                r.columnas = ['Orden', 'Fecha', 'Área', 'Responsable', 'Estado', 'Código', 'Material', 'Cantidad', 'Unidad'];
                r.filas = filas.map(c => {
                    const o = orden(c.numControl);
                    const m = material(c.materialId);
                    return [String(c.numControl), fechaCorta(o.fecha), nombre(d.areas, o.areaId), responsable(o) ?? 'Sin asignar', o.estado,
                        m.codigo, m.nombre, String(c.cantidad), m.unidad];
                });
                r.totales.push('Líneas de consumo: ' + filas.length);
                for (const [id, grupo] of [...contarPor(filas, c => c.materialId)].sort((a, b) => material(a[0]).nombre.localeCompare(material(b[0]).nombre, 'es'))) {
                    const m = material(id);
                    r.totales.push(m.nombre + ' (' + m.codigo + '): ' + grupo.reduce((s, c) => s + c.cantidad, 0) + ' ' + m.unidad);
                }
                return r;
            },

            // CONECTAR: técnicos de GET /Proxy/Usuarios?rolId=<id del rol TECNICO> (sin "activo": un reporte histórico necesita también a
            // los dados de baja; api/Catalogos/Tecnicos solo da activos); áreas de GET /Proxy/Areas; edificios de GET /Proxy/Catalogos/Edificios.
            // Los lugares llegan por edificio (GET /Proxy/Catalogos/Edificios/{id}/Lugares, solo activos): llenarLugares se vuelve asíncrona y
            // debe descartar respuestas viejas si se cambia de edificio rápido
            async catalogos() {
                return structuredClone({ tecnicos: d.tecnicos, areas: d.areas, edificios: d.edificios, lugares: d.lugares });
            }
        };
    }

    const api = { crear, EJEMPLO, hoyLocal };
    if (typeof window !== 'undefined') window.FuenteReportes = api;
    if (typeof module !== 'undefined') module.exports = api;
})();
