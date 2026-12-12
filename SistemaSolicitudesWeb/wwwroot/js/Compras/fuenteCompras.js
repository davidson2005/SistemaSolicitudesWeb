(function () {
    // Fuente de datos de ejemplo de "Compras recibidas" mientras la vista no está conectada (decisión de David, 2026-12-10).
    // Misma forma que el cliente de la API: métodos async que devuelven PaginaDto<CompraResumenDto> y CompraDetalleDto (camelCase) o
    // lanzan un Error con .status (400, 404, 409) y el mensaje de la API. Para conectar, se reemplaza por llamadas a /Proxy/Compras en
    // cada lugar marcado con "CONECTAR:" (grep "CONECTAR:"). Al conectar: la API responde solo { mensaje }, sin .campo, y conviene un
    // tiempo límite por petición. Recargar la página o salir de la pantalla vuelve al ejemplo.
    const C = typeof module !== 'undefined' ? require('./compras.js') : window.Compras;

    // Mismos artículos y números que el ejemplo de Inventario
    const EJEMPLO = {
        materiales: [
            { id: 1, codigo: 'CAB-THW-12', nombre: 'Cable THW calibre 12', unidadMedida: 'metro', cantidadDisponible: 240 },
            { id: 2, codigo: 'FOC-LED-60', nombre: 'Foco LED 60 W', unidadMedida: 'pieza', cantidadDisponible: 8 },
            { id: 4, codigo: 'APA-SEN', nombre: 'Apagador sencillo', unidadMedida: 'pieza', cantidadDisponible: 0 },
            { id: 5, codigo: 'CIN-AIS', nombre: 'Cinta aislante', unidadMedida: 'rollo', cantidadDisponible: 20 },
            { id: 7, codigo: 'COD-PVC-1', nombre: 'Codo PVC 1 pulgada', unidadMedida: 'pieza', cantidadDisponible: 5 },
            { id: 9, codigo: 'PIN-VIN-B', nombre: 'Pintura vinílica blanca', unidadMedida: 'cubeta', cantidadDisponible: 7 },
            { id: 10, codigo: 'LIJ-100', nombre: 'Lija de agua 100', unidadMedida: 'hoja', cantidadDisponible: 60 }
        ],
        herramientas: [
            { id: 1, nombre: 'Taladro percutor', marca: 'Bosch', numeroSerie: null, cantidad: 6, estado: 'Activa' },
            { id: 2, nombre: 'Multímetro digital', marca: 'Fluke', numeroSerie: 'FL-117-0042', cantidad: 1, estado: 'Activa' },
            { id: 3, nombre: 'Escalera tijera 6', marca: 'Cuprum', numeroSerie: null, cantidad: 3, estado: 'Activa' },
            { id: 6, nombre: 'Pinzas de corte', marca: 'Truper', numeroSerie: null, cantidad: 10, estado: 'Activa' },
            { id: 7, nombre: 'Rodillo 9 pulgadas', marca: 'Comex', numeroSerie: null, cantidad: 0, estado: 'Activa' },
            { id: 10, nombre: 'Soldadora inversora', marca: 'Lincoln', numeroSerie: null, cantidad: 1, estado: 'Dada de baja' }
        ],
        // Órdenes de trabajo para ligar la compra (opcional)
        ordenes: [
            { numControl: 4, estado: 'FinalizadaTecnico', trabajo: 'Cambio de luminarias en Aula 1' },
            { numControl: 8, estado: 'EnProceso', trabajo: 'Reparación de contactos en Laboratorio de Redes' },
            { numControl: 9, estado: 'EnDiagnostico', trabajo: 'Fuga en baños del Edificio C' },
            { numControl: 11, estado: 'Cancelada', trabajo: 'Pintura de la Dirección' }
        ],
        // partidas: { materialId | codHerramientas, cantidad, costoUnitario }
        compras: [
            { id: 6, fechaRecepcion: '2026-12-08', proveedor: 'Eléctrica Peninsular', numeroFactura: 'EP-4410', numeroOrdenCompra: 'OC-2026-118', numControl: 8, observaciones: 'Llegó completo.', registradaPor: 'Marta Olvera Cruz', fechaRegistro: '2026-12-08T10:32:00', partidas: [{ materialId: 1, codHerramientas: null, cantidad: 100, costoUnitario: 14.9 }, { materialId: 5, codHerramientas: null, cantidad: 12, costoUnitario: 22 }] },
            { id: 5, fechaRecepcion: '2026-11-27', proveedor: 'Ferretería del Centro', numeroFactura: 'A-1020', numeroOrdenCompra: 'OC-2026-112', numControl: null, observaciones: null, registradaPor: 'Mariana Ortiz Can', fechaRegistro: '2026-11-27T13:05:00', partidas: [{ materialId: null, codHerramientas: 6, cantidad: 4, costoUnitario: 175 }, { materialId: 10, codHerramientas: null, cantidad: 50, costoUnitario: 6.5 }] },
            { id: 4, fechaRecepcion: '2026-11-10', proveedor: 'Comex Campeche', numeroFactura: 'CX-88123', numeroOrdenCompra: null, numControl: null, observaciones: 'Factura sin costos desglosados.', registradaPor: 'Marta Olvera Cruz', fechaRegistro: '2026-11-10T09:12:00', partidas: [{ materialId: 9, codHerramientas: null, cantidad: 4, costoUnitario: null }] },
            { id: 3, fechaRecepcion: '2026-10-21', proveedor: 'Eléctrica Peninsular', numeroFactura: 'EP-4302', numeroOrdenCompra: 'OC-2026-097', numControl: 4, observaciones: null, registradaPor: 'Marta Olvera Cruz', fechaRegistro: '2026-10-21T11:40:00', partidas: [{ materialId: 2, codHerramientas: null, cantidad: 20, costoUnitario: 38 }] },
            { id: 2, fechaRecepcion: '2026-09-15', proveedor: 'Ferretería del Centro', numeroFactura: 'A-0987', numeroOrdenCompra: 'OC-2026-081', numControl: null, observaciones: null, registradaPor: 'Mariana Ortiz Can', fechaRegistro: '2026-09-15T16:20:00', partidas: [{ materialId: null, codHerramientas: 1, cantidad: 2, costoUnitario: 2350 }, { materialId: null, codHerramientas: 3, cantidad: 1, costoUnitario: 1900 }] },
            { id: 1, fechaRecepcion: '2026-08-04', proveedor: 'Plomería y Más', numeroFactura: 'PM-551', numeroOrdenCompra: null, numControl: null, observaciones: null, registradaPor: 'Marta Olvera Cruz', fechaRegistro: '2026-08-04T08:55:00', partidas: [{ materialId: 7, codHerramientas: null, cantidad: 30, costoUnitario: 9.75 }] }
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

    // Fecha y hora locales sin zona ('AAAA-MM-DDTHH:mm:ss'), como las devuelve la API: new Date() la lee como hora local
    function ahoraLocal() {
        const d = new Date();
        const dos = n => String(n).padStart(2, '0');
        return hoyLocal() + 'T' + dos(d.getHours()) + ':' + dos(d.getMinutes()) + ':' + dos(d.getSeconds());
    }

    function crear() {
        const datos = structuredClone(EJEMPLO);

        function partidaDetalle(p) {
            if (p.materialId != null) {
                const m = datos.materiales.find(x => x.id === p.materialId);
                return { tipo: 'Material', articuloId: m.id, codigo: m.codigo, nombre: m.nombre, unidadOMarca: m.unidadMedida, cantidad: p.cantidad, costoUnitario: p.costoUnitario, importe: C.importe(p) };
            }
            const h = datos.herramientas.find(x => x.id === p.codHerramientas);
            return { tipo: 'Herramienta', articuloId: h.id, codigo: String(h.id), nombre: h.nombre, unidadOMarca: h.marca || null, cantidad: p.cantidad, costoUnitario: p.costoUnitario, importe: C.importe(p) };
        }

        const detalle = c => ({
            id: c.id, fechaRecepcion: c.fechaRecepcion + 'T00:00:00', proveedor: c.proveedor, numeroFactura: c.numeroFactura,
            numeroOrdenCompra: c.numeroOrdenCompra, numControl: c.numControl, observaciones: c.observaciones,
            registradaPor: c.registradaPor, fechaRegistro: c.fechaRegistro, partidas: c.partidas.map(partidaDetalle), total: C.total(c.partidas)
        });
        const resumen = c => ({
            id: c.id, fechaRecepcion: c.fechaRecepcion + 'T00:00:00', proveedor: c.proveedor, numeroFactura: c.numeroFactura,
            numeroOrdenCompra: c.numeroOrdenCompra, numControl: c.numControl, partidas: c.partidas.length, total: C.total(c.partidas)
        });
        const texto = v => (v ?? '').trim() || null;

        return {
            // CONECTAR: GET api/Compras?desde=&hasta=&texto=&pagina=&tamanoPagina=
            async listar({ desde = '', hasta = '', texto: buscado = '', pagina = 1, tamanoPagina = 10 } = {}) {
                if (desde && hasta && desde > hasta) throw fallo(400, 'La fecha inicial no puede ser posterior a la final.');
                const ordenadas = [...datos.compras].sort((a, b) => b.fechaRecepcion.localeCompare(a.fechaRecepcion) || b.id - a.id);
                const filtradas = C.filtrar(ordenadas.map(resumen), { desde, hasta, texto: buscado });
                const p = C.paginar(filtradas, pagina, tamanoPagina);
                return { pagina: p.pagina, tamanoPagina: Number.isInteger(tamanoPagina) && tamanoPagina >= 1 && tamanoPagina <= 50 ? tamanoPagina : 10, total: p.total, datos: p.datos };
            },

            // CONECTAR: GET api/Compras/{id}
            async obtener(id) {
                const c = datos.compras.find(x => x.id === id);
                if (!c) throw fallo(404, `No existe la compra ${id}.`);
                return detalle(c);
            },

            // Para el formulario. CONECTAR: GET api/Materiales y GET api/Herramientas (la compra recibe cualquiera de los dos)
            async articulos() { return structuredClone({ materiales: datos.materiales, herramientas: datos.herramientas }); },

            // CONECTAR: no hay una lista de órdenes "para ligar" en la API; GET api/Ordenes con los estados abiertos sirve
            async ordenes() { return structuredClone(datos.ordenes); },

            // Para sugerir proveedores ya usados. CONECTAR: no existe en la API; se arma con la lista de compras
            async proveedores() {
                return [...new Set(datos.compras.map(c => c.proveedor))].sort((a, b) => a.localeCompare(b, 'es'));
            },

            // CONECTAR: POST api/Compras (como la API: encabezado, forma de partidas, artículos y, al final, la factura repetida)
            async registrar(entrada) {
                const errEnc = C.validarEncabezado(entrada, { hoy: hoyLocal(), ordenes: datos.ordenes });
                if (errEnc) throw fallo(400, errEnc.mensaje, errEnc.campo);
                const errPar = C.validarPartidas(entrada.partidas ?? [], { materiales: datos.materiales, herramientas: datos.herramientas });
                if (errPar) throw fallo(400, errPar.mensaje);
                const repetida = C.facturaRepetida(datos.compras, entrada.proveedor, entrada.numeroFactura);
                if (repetida != null) throw fallo(409, `Esa factura de ese proveedor ya está registrada (compra ${repetida}).`, 'numeroFactura');

                for (const p of entrada.partidas) {
                    if (p.materialId != null) datos.materiales.find(m => m.id === p.materialId).cantidadDisponible += p.cantidad;
                    else datos.herramientas.find(h => h.id === p.codHerramientas).cantidad += p.cantidad;
                }
                const compra = {
                    id: Math.max(0, ...datos.compras.map(c => c.id)) + 1,
                    fechaRecepcion: entrada.fechaRecepcion, proveedor: entrada.proveedor.trim(), numeroFactura: entrada.numeroFactura.trim(),
                    numeroOrdenCompra: texto(entrada.numeroOrdenCompra), numControl: entrada.numControl ?? null, observaciones: texto(entrada.observaciones),
                    registradaPor: 'Mariana Ortiz Can (tú)', fechaRegistro: ahoraLocal(),
                    partidas: entrada.partidas.map(p => ({ materialId: p.materialId ?? null, codHerramientas: p.codHerramientas ?? null, cantidad: p.cantidad, costoUnitario: p.costoUnitario ?? null }))
                };
                datos.compras.push(compra);
                return detalle(compra);
            }
        };
    }

    const api = { crear, EJEMPLO, hoyLocal };
    if (typeof window !== 'undefined') window.FuenteCompras = api;
    if (typeof module !== 'undefined') module.exports = api;
})();
