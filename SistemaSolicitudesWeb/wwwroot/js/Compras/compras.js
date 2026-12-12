(function () {
    // Lógica pura de "Compras recibidas": no toca el DOM para poder probarla con node:test.
    // Límites, mensajes y orden copiados de CompraService de la API.

    const MAX_PROVEEDOR = 100;
    const MAX_FACTURA = 30;
    const MAX_OBSERVACIONES = 300;
    const MAX_PARTIDAS = 50;
    const MAX_CANTIDAD = 1000000;
    const MAX_PIEZAS = 100000;
    const MAX_COSTO = 9999999999.99;
    const DIAS_ATRAS = 365;
    const DADA_DE_BAJA = 'dada de baja';

    // 'AAAA-MM-DD' menos n días, sin pasar por zonas horarias
    function fechaMenosDias(fecha, dias) {
        const [a, m, d] = fecha.split('-').map(Number);
        const f = new Date(Date.UTC(a, m - 1, d - dias));
        return f.toISOString().slice(0, 10);
    }

    const recortado = v => (v ?? '').trim();
    const error = (campo, mensaje) => ({ campo, mensaje });

    // ValidarEncabezadoAsync de la API. hoy: 'AAAA-MM-DD' en la hora local
    function validarEncabezado(datos, { hoy, ordenes }) {
        const fecha = datos.fechaRecepcion ?? '';
        if (!/^\d{4}-\d{2}-\d{2}$/.test(fecha)) return error('fechaRecepcion', 'Indica la fecha de recepción.');
        if (fecha > hoy) return error('fechaRecepcion', 'La fecha de recepción no puede ser futura.');
        if (fecha < fechaMenosDias(hoy, DIAS_ATRAS)) return error('fechaRecepcion', 'La fecha de recepción no puede ser de hace más de un año.');

        const proveedor = recortado(datos.proveedor);
        if (!proveedor) return error('proveedor', 'Escribe el proveedor.');
        if (proveedor.length > MAX_PROVEEDOR) return error('proveedor', `El proveedor no puede pasar de ${MAX_PROVEEDOR} caracteres.`);
        const factura = recortado(datos.numeroFactura);
        if (!factura) return error('numeroFactura', 'Escribe el número de factura o remisión.');
        if (factura.length > MAX_FACTURA) return error('numeroFactura', `La factura no puede pasar de ${MAX_FACTURA} caracteres.`);
        if (recortado(datos.numeroOrdenCompra).length > MAX_FACTURA) return error('numeroOrdenCompra', `La orden de compra no puede pasar de ${MAX_FACTURA} caracteres.`);
        if (recortado(datos.observaciones).length > MAX_OBSERVACIONES) return error('observaciones', `Las observaciones no pueden pasar de ${MAX_OBSERVACIONES} caracteres.`);

        if (datos.numControl != null) {
            const orden = ordenes.find(o => o.numControl === datos.numControl);
            if (!orden) return error('numControl', `La orden de trabajo ${datos.numControl} no existe.`);
            if (orden.estado === 'Cancelada') return error('numControl', `La orden de trabajo ${datos.numControl} está cancelada.`);
        }
        return null;
    }

    // Redondear a dos decimales no lo cambia (n * 100 da falsos rechazos en montos grandes por la coma flotante)
    const conDosDecimales = n => Number(n.toFixed(2)) === n;
    const partidaError = (indice, campo, mensaje) => ({ indice, campo, mensaje });

    // ValidarFormaDePartidas y ValidarArticulos de la API, en su orden. indice: la partida a señalar (null = la compra entera)
    function validarPartidas(partidas, { materiales, herramientas }) {
        if (partidas.length === 0) return partidaError(null, null, 'Agrega al menos una partida.');
        if (partidas.length > MAX_PARTIDAS) return partidaError(null, null, `Una compra lleva como máximo ${MAX_PARTIDAS} partidas.`);
        for (const [i, p] of partidas.entries()) {
            if ((p.materialId == null) === (p.codHerramientas == null)) return partidaError(i, 'articulo', 'Cada partida es de un material o de una herramienta.');
            if (!Number.isInteger(p.cantidad) || p.cantidad < 1 || p.cantidad > MAX_CANTIDAD)
                return partidaError(i, 'cantidad', `La cantidad de cada partida debe estar entre 1 y ${MAX_CANTIDAD}.`);
            if (p.costoUnitario != null) {
                if (Number.isNaN(p.costoUnitario) || p.costoUnitario <= 0) return partidaError(i, 'costoUnitario', 'El costo unitario debe ser mayor a cero.');
                if (!conDosDecimales(p.costoUnitario) || p.costoUnitario > MAX_COSTO)
                    return partidaError(i, 'costoUnitario', `El costo unitario no puede tener más de dos decimales ni pasar de ${MAX_COSTO}.`);
            }
        }

        const material = id => materiales.find(m => m.id === id);
        const herramienta = id => herramientas.find(h => h.id === id);
        for (const [i, p] of partidas.entries()) {
            if (p.materialId != null && !material(p.materialId)) return partidaError(i, 'articulo', `El material ${p.materialId} no existe.`);
            if (p.codHerramientas != null && !herramienta(p.codHerramientas)) return partidaError(i, 'articulo', `La herramienta ${p.codHerramientas} no existe.`);
        }

        const vistos = new Set();
        for (const [i, p] of partidas.entries()) {
            const clave = (p.materialId ?? '') + '|' + (p.codHerramientas ?? '');
            if (!vistos.has(clave)) { vistos.add(clave); continue; }
            if (p.materialId != null) {
                const m = material(p.materialId);
                return partidaError(i, 'articulo', `El material ${m.codigo} ${m.nombre} se repite: júntalo en una sola partida.`);
            }
            return partidaError(i, 'articulo', `La herramienta ${herramienta(p.codHerramientas).nombre} se repite: júntala en una sola partida.`);
        }

        for (const [i, p] of partidas.entries()) {
            if (p.materialId == null) continue;
            const m = material(p.materialId);
            if (m.cantidadDisponible + p.cantidad > MAX_CANTIDAD) return partidaError(i, 'cantidad', `El material ${m.codigo} ${m.nombre} pasaría de ${MAX_CANTIDAD} de existencia.`);
        }
        for (const [i, p] of partidas.entries()) {
            if (p.codHerramientas == null) continue;
            const h = herramienta(p.codHerramientas);
            if (h.numeroSerie) return partidaError(i, 'articulo', `La herramienta ${h.nombre} tiene número de serie: es una pieza única y se da de alta sola, no por compra.`);
            if ((h.estado ?? '').trim().toLowerCase() === DADA_DE_BAJA) return partidaError(i, 'articulo', `La herramienta ${h.nombre} está dada de baja: no recibe piezas.`);
            if (h.cantidad + p.cantidad > MAX_PIEZAS) return partidaError(i, 'cantidad', `La herramienta ${h.nombre} pasaría de ${MAX_PIEZAS} piezas.`);
        }
        return null;
    }

    const redondear = n => Math.round(n * 100) / 100;
    const importe = p => p.costoUnitario != null && Number.isFinite(p.costoUnitario) && Number.isFinite(p.cantidad) ? redondear(p.cantidad * p.costoUnitario) : null;

    // Suma de las partidas con costo; null si ninguna lo trae (como la API)
    function total(partidas) {
        const importes = partidas.map(importe).filter(i => i != null);
        return importes.length ? redondear(importes.reduce((a, b) => a + b, 0)) : null;
    }

    // Lo que se puede comprar: todos los materiales; herramientas sin número de serie que no estén dadas de baja
    const articulosValidos = ({ materiales, herramientas }) => ({
        materiales,
        herramientas: herramientas.filter(h => !h.numeroSerie && (h.estado ?? '').trim().toLowerCase() !== DADA_DE_BAJA)
    });

    // Aviso anticipado: la misma factura del mismo proveedor (la base las compara sin distinguir mayúsculas)
    function facturaRepetida(compras, proveedor, factura) {
        const p = recortado(proveedor).toLowerCase();
        const f = recortado(factura).toLowerCase();
        if (!p || !f) return null;
        return compras.find(c => c.proveedor.trim().toLowerCase() === p && c.numeroFactura.trim().toLowerCase() === f)?.id ?? null;
    }

    function filtrar(compras, { desde = '', hasta = '', texto = '' } = {}) {
        const buscado = recortado(texto).toLowerCase();
        return compras.filter(c => {
            const fecha = c.fechaRecepcion.slice(0, 10);
            return (!desde || fecha >= desde) && (!hasta || fecha <= hasta)
                && (!buscado || [c.proveedor, c.numeroFactura, c.numeroOrdenCompra].some(v => (v ?? '').toLowerCase().includes(buscado)));
        });
    }

    // Como la API: tamaño fuera de 1..50 usa 10; una página de más devuelve la última
    function paginar(lista, pagina, tamano) {
        const t = Number.isInteger(tamano) && tamano >= 1 && tamano <= 50 ? tamano : 10;
        const totalPaginas = Math.max(1, Math.ceil(lista.length / t));
        const p = Math.min(Math.max(1, pagina || 1), totalPaginas);
        return { datos: lista.slice((p - 1) * t, p * t), pagina: p, totalPaginas, total: lista.length };
    }

    function existenciaQueQuedara(partida, { materiales, herramientas }) {
        if (partida.materialId != null) {
            const m = materiales.find(x => x.id === partida.materialId);
            return m ? { cantidad: m.cantidadDisponible + (partida.cantidad || 0), unidad: m.unidadMedida } : null;
        }
        const h = herramientas.find(x => x.id === partida.codHerramientas);
        return h ? { cantidad: h.cantidad + (partida.cantidad || 0), unidad: 'pieza(s)' } : null;
    }

    const dinero = n => n.toLocaleString('es-MX', { style: 'currency', currency: 'MXN', minimumFractionDigits: 2 });
    const primeroVisible = (...candidatos) => candidatos.find(c => c?.isConnected && c.checkVisibility()) ?? null;
    const esClicSimple = evento => !(evento.detail > 1);

    const api = {
        validarEncabezado, validarPartidas, facturaRepetida, total, importe, articulosValidos, filtrar, paginar,
        existenciaQueQuedara, fechaMenosDias, dinero, primeroVisible, esClicSimple, MAX_PARTIDAS
    };
    if (typeof window !== 'undefined') window.Compras = api;
    if (typeof module !== 'undefined') module.exports = api;
})();
