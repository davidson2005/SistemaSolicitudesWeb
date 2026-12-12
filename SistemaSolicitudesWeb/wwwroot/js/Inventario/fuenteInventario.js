(function () {
    // Fuente de datos de ejemplo de "Inventario" mientras la vista no está conectada (decisión de David, 2026-12-10).
    // Misma forma que el cliente de la API: métodos async que devuelven HerramientaDto / MaterialDto (camelCase) o lanzan un Error
    // con .status (400, 404, 409) y el mensaje de la API. Para conectar, se reemplaza por llamadas a /Proxy/... en cada lugar
    // marcado con "CONECTAR:" (grep "CONECTAR:"). Al conectar: la API responde solo { mensaje }, sin .campo, y conviene un tiempo
    // límite por petición. Recargar la página o salir de la pantalla vuelve al ejemplo.
    const I = typeof module !== 'undefined' ? require('./inventario.js') : window.Inventario;

    // Catálogos con los mismos nombres que los ejemplos de Catálogos y Áreas
    const CATALOGOS = {
        areas: [
            { id: 1, nombre: 'Dirección General' }, { id: 4, nombre: 'Departamento de Sistemas' }, { id: 5, nombre: 'Laboratorio de Redes' },
            { id: 7, nombre: 'Mantenimiento' }, { id: 8, nombre: 'Oficina de Electricidad' }, { id: 9, nombre: 'Taller de Electrónica' }
        ],
        categorias: [
            { id: 1, nombre: 'Eléctrico' }, { id: 2, nombre: 'Plomería' }, { id: 3, nombre: 'Herramienta manual' }, { id: 5, nombre: 'Pintura' }
        ],
        condiciones: [{ id: 1, nombre: 'Nueva' }, { id: 2, nombre: 'Buena' }, { id: 3, nombre: 'Regular' }, { id: 4, nombre: 'Para reparar' }],
        estados: [{ id: 1, nombre: 'Activa' }, { id: 2, nombre: 'En reparación' }, { id: 3, nombre: 'Dada de baja' }, { id: 4, nombre: 'Extraviada' }]
    };

    // prestadas: piezas que hoy tiene algún técnico; pedidas: peticiones sin entregar (en la API salen de los préstamos; aquí son fijas)
    const EJEMPLO = {
        catalogos: CATALOGOS,
        herramientas: [
            { id: 1, nombre: 'Taladro percutor', marca: 'Bosch', numeroSerie: null, cantidad: 6, prestadas: 2, pedidas: 2, valorReposicion: 2350, fechaAdquisicion: '2025-03-10', condicionId: 2, estadoId: 1, areaId: 7, categoriaId: 1 },
            { id: 2, nombre: 'Multímetro digital', marca: 'Fluke', numeroSerie: 'FL-117-0042', cantidad: 1, prestadas: 0, pedidas: 1, valorReposicion: 4800, fechaAdquisicion: '2024-08-22', condicionId: 1, estadoId: 1, areaId: 8, categoriaId: 1 },
            { id: 3, nombre: 'Escalera tijera 6', marca: 'Cuprum', numeroSerie: null, cantidad: 3, prestadas: 1, valorReposicion: 1900, fechaAdquisicion: '2023-11-05', condicionId: 2, estadoId: 1, areaId: null, categoriaId: 3 },
            { id: 4, nombre: 'Llave Stillson 14', marca: 'Truper', numeroSerie: null, cantidad: 5, prestadas: 0, valorReposicion: 420, fechaAdquisicion: '2024-02-14', condicionId: 3, estadoId: 1, areaId: 7, categoriaId: 2 },
            { id: 5, nombre: 'Pistola de calor', marca: 'Makita', numeroSerie: null, cantidad: 2, prestadas: 0, valorReposicion: 1350, fechaAdquisicion: '2025-06-30', condicionId: 4, estadoId: 2, areaId: 9, categoriaId: 1 },
            { id: 6, nombre: 'Pinzas de corte', marca: 'Truper', numeroSerie: null, cantidad: 10, prestadas: 4, valorReposicion: 180, fechaAdquisicion: '2024-09-01', condicionId: 2, estadoId: 1, areaId: null, categoriaId: 3 },
            { id: 7, nombre: 'Rodillo 9 pulgadas', marca: 'Comex', numeroSerie: null, cantidad: 0, prestadas: 0, valorReposicion: 95, fechaAdquisicion: '2025-01-20', condicionId: 1, estadoId: 1, areaId: null, categoriaId: 5 },
            { id: 8, nombre: 'Probador de red', marca: 'Klein', numeroSerie: 'KT-200-17', cantidad: 1, prestadas: 1, valorReposicion: 1650, fechaAdquisicion: '2024-05-18', condicionId: 2, estadoId: 1, areaId: 5, categoriaId: 1 },
            { id: 9, nombre: 'Juego de desarmadores', marca: 'Urrea', numeroSerie: null, cantidad: 8, prestadas: 0, valorReposicion: 310, fechaAdquisicion: '2023-07-12', condicionId: 3, estadoId: 1, areaId: 4, categoriaId: 3 },
            { id: 10, nombre: 'Soldadora inversora', marca: 'Lincoln', numeroSerie: null, cantidad: 1, prestadas: 0, valorReposicion: 6900, fechaAdquisicion: '2022-10-03', condicionId: 3, estadoId: 3, areaId: 7, categoriaId: 1 }
        ],
        materiales: [
            { id: 1, codigo: 'CAB-THW-12', nombre: 'Cable THW calibre 12', unidadMedida: 'metro', cantidadDisponible: 240, cantidadMinima: 100, categoriaId: 1 },
            { id: 2, codigo: 'FOC-LED-60', nombre: 'Foco LED 60 W', unidadMedida: 'pieza', cantidadDisponible: 8, cantidadMinima: 10, categoriaId: 1 },
            { id: 3, codigo: 'CON-DUP', nombre: 'Contacto dúplex', unidadMedida: 'pieza', cantidadDisponible: 35, cantidadMinima: 15, categoriaId: 1 },
            { id: 4, codigo: 'APA-SEN', nombre: 'Apagador sencillo', unidadMedida: 'pieza', cantidadDisponible: 0, cantidadMinima: 10, categoriaId: 1 },
            { id: 5, codigo: 'CIN-AIS', nombre: 'Cinta aislante', unidadMedida: 'rollo', cantidadDisponible: 20, cantidadMinima: 12, categoriaId: 1 },
            { id: 6, codigo: 'TUB-PVC-1', nombre: 'Tubo PVC 1 pulgada', unidadMedida: 'tramo', cantidadDisponible: 14, cantidadMinima: 6, categoriaId: 2 },
            { id: 7, codigo: 'COD-PVC-1', nombre: 'Codo PVC 1 pulgada', unidadMedida: 'pieza', cantidadDisponible: 5, cantidadMinima: 8, categoriaId: 2 },
            { id: 8, codigo: 'TEF-01', nombre: 'Cinta teflón', unidadMedida: 'rollo', cantidadDisponible: 30, cantidadMinima: 10, categoriaId: 2 },
            { id: 9, codigo: 'PIN-VIN-B', nombre: 'Pintura vinílica blanca', unidadMedida: 'cubeta', cantidadDisponible: 7, cantidadMinima: 3, categoriaId: 5 },
            { id: 10, codigo: 'LIJ-100', nombre: 'Lija de agua 100', unidadMedida: 'hoja', cantidadDisponible: 60, cantidadMinima: 20, categoriaId: 5 },
            { id: 11, codigo: 'TOR-1-4', nombre: 'Tornillo 1/4 con taquete', unidadMedida: 'pieza', cantidadDisponible: 400, cantidadMinima: 100, categoriaId: 3 },
            { id: 12, codigo: 'SIL-TRA', nombre: 'Silicón transparente', unidadMedida: 'cartucho', cantidadDisponible: 9, cantidadMinima: 4, categoriaId: null }
        ]
    };

    function fallo(status, mensaje, campo) {
        const error = new Error(mensaje);
        error.status = status;
        if (campo) error.campo = campo;
        return error;
    }

    // Fecha de hoy en la hora local ('AAAA-MM-DD'), como DateTime.Today de la API
    function hoyLocal() {
        const d = new Date();
        return d.getFullYear() + '-' + String(d.getMonth() + 1).padStart(2, '0') + '-' + String(d.getDate()).padStart(2, '0');
    }

    function crear() {
        const datos = structuredClone(EJEMPLO);
        const nombreDe = (lista, id) => lista.find(x => x.id === id)?.nombre ?? null;

        const dtoHerramienta = h => ({
            ...structuredClone(h),
            disponibles: Math.max(0, h.cantidad - h.prestadas),
            pedidas: h.pedidas ?? 0,
            condicion: nombreDe(datos.catalogos.condiciones, h.condicionId),
            estado: nombreDe(datos.catalogos.estados, h.estadoId),
            area: nombreDe(datos.catalogos.areas, h.areaId),
            categoria: nombreDe(datos.catalogos.categorias, h.categoriaId)
        });
        const dtoMaterial = m => ({
            ...structuredClone(m),
            estado: I.estadoMaterial(m.cantidadDisponible, m.cantidadMinima),
            categoria: nombreDe(datos.catalogos.categorias, m.categoriaId)
        });

        function herramienta(id) {
            const h = datos.herramientas.find(x => x.id === id);
            if (!h) throw fallo(404, `No existe la herramienta ${id}.`);
            return h;
        }
        function material(id) {
            const m = datos.materiales.find(x => x.id === id);
            if (!m) throw fallo(404, `No existe el material ${id}.`);
            return m;
        }
        // Como la API: por nombre y luego por id
        const porNombre = (a, b) => a.nombre.localeCompare(b.nombre, 'es') || a.id - b.id;
        const lanzar = error => { if (error) throw fallo(error.status, error.mensaje, error.campo); };
        const texto = valor => (valor ?? '').trim();

        return {
            // CONECTAR: GET api/Herramientas (la pantalla filtra en el cliente; la API también acepta ?texto=&areaId=&estadoId=)
            async herramientas() { return datos.herramientas.map(dtoHerramienta).sort(porNombre); },

            // CONECTAR: GET api/Materiales (la API también acepta ?texto=&estado=)
            async materiales() { return datos.materiales.map(dtoMaterial).sort(porNombre); },

            // CONECTAR: áreas de GET api/Areas; categorías, condiciones y estados de GET api/CatalogosAdmin/{categorias|condiciones|estados}
            async catalogos() { return structuredClone(datos.catalogos); },

            // CONECTAR: POST api/Herramientas
            async crearHerramienta(entrada) {
                lanzar(I.validarHerramienta(entrada, { catalogos: datos.catalogos, creando: true, hoy: hoyLocal() }));
                const h = {
                    id: Math.max(0, ...datos.herramientas.map(x => x.id)) + 1,
                    nombre: texto(entrada.nombre), marca: texto(entrada.marca), numeroSerie: texto(entrada.numeroSerie) || null,
                    cantidad: entrada.cantidad, prestadas: 0, valorReposicion: entrada.valorReposicion, fechaAdquisicion: entrada.fechaAdquisicion,
                    condicionId: entrada.condicionId, estadoId: entrada.estadoId, areaId: entrada.areaId ?? null, categoriaId: entrada.categoriaId ?? null
                };
                datos.herramientas.push(h);
                return dtoHerramienta(h);
            },

            // CONECTAR: PUT api/Herramientas/{id} ([Required] vacío da 400; luego busca y valida con la cantidad actual)
            async actualizarHerramienta(id, entrada) {
                lanzar(I.faltaRequerido(entrada, I.REQUERIDOS.herramienta)); // [Required] del DTO: antes de buscar
                const h = herramienta(id);
                lanzar(I.validarHerramienta(entrada, { catalogos: datos.catalogos, creando: false, cantidadActual: h.cantidad }));
                Object.assign(h, {
                    nombre: texto(entrada.nombre), marca: texto(entrada.marca), numeroSerie: texto(entrada.numeroSerie) || null,
                    valorReposicion: entrada.valorReposicion, condicionId: entrada.condicionId, estadoId: entrada.estadoId,
                    areaId: entrada.areaId ?? null, categoriaId: entrada.categoriaId ?? null
                });
                return dtoHerramienta(h);
            },

            // CONECTAR: PUT api/Herramientas/{id}/Piezas { tipo: Entrada|Salida, cantidad, motivo }
            async ajustarPiezas(id, entrada) {
                const tipo = (entrada.tipo ?? '').trim().toLowerCase();
                // Como la API: tipo, cantidad y motivo antes de buscar la herramienta
                const previa = I.validarAjuste({ numeroSerie: null, cantidad: 0, disponibles: Infinity }, entrada);
                lanzar(previa);
                const h = herramienta(id);
                lanzar(I.validarAjuste(dtoHerramienta(h), entrada));
                h.cantidad += tipo === 'entrada' ? entrada.cantidad : -entrada.cantidad;
                return dtoHerramienta(h);
            },

            // CONECTAR: POST api/Materiales { codigo, nombre, unidadMedida, cantidadInicial, cantidadMinima, categoriaId }
            async crearMaterial(entrada) {
                lanzar(I.validarMaterial(entrada, { materiales: datos.materiales, catalogos: datos.catalogos, creando: true }));
                const m = {
                    id: Math.max(0, ...datos.materiales.map(x => x.id)) + 1,
                    codigo: texto(entrada.codigo), nombre: texto(entrada.nombre), unidadMedida: texto(entrada.unidadMedida),
                    cantidadDisponible: entrada.cantidadInicial, cantidadMinima: entrada.cantidadMinima, categoriaId: entrada.categoriaId ?? null
                };
                datos.materiales.push(m);
                return dtoMaterial(m);
            },

            // CONECTAR: PUT api/Materiales/{id} { nombre, unidadMedida, cantidadMinima, categoriaId } ([Required] vacío da 400; luego busca y valida)
            async actualizarMaterial(id, entrada) {
                lanzar(I.faltaRequerido(entrada, I.REQUERIDOS.actualizarMaterial)); // [Required] del DTO: antes de buscar
                const m = material(id);
                lanzar(I.validarMaterial(entrada, { materiales: datos.materiales, catalogos: datos.catalogos, creando: false, idActual: id }));
                Object.assign(m, { nombre: texto(entrada.nombre), unidadMedida: texto(entrada.unidadMedida), cantidadMinima: entrada.cantidadMinima, categoriaId: entrada.categoriaId ?? null });
                return dtoMaterial(m);
            },

            // CONECTAR: POST api/Materiales/{id}/Entradas { cantidad, observaciones }
            async registrarEntrada(id, entrada) {
                // Como la API: cantidad y observaciones antes de buscar el material
                lanzar(I.validarEntrada({ cantidadDisponible: 0 }, entrada));
                const m = material(id);
                lanzar(I.validarEntrada(m, entrada));
                m.cantidadDisponible += entrada.cantidad;
                return dtoMaterial(m);
            }
        };
    }

    const api = { crear, EJEMPLO, hoyLocal };
    if (typeof window !== 'undefined') window.FuenteInventario = api;
    if (typeof module !== 'undefined') module.exports = api;
})();
