(function () {
    // Lógica pura de "Mis herramientas" del técnico: textos de estado, opciones del modal y la validación del pedido, que repite los
    // límites de la API para no mandar nada inválido. No toca el DOM para poder probarla con node:test. La API vuelve a validar todo.

    // PrestamoService.MaximoPiezasPorPeticion
    const MAXIMO_CANTIDAD = 1000;
    // Como el material de "Terminar trabajo"
    const MAXIMO_LINEAS = 30;

    const ESTADOS = {
        Solicitada: 'Pedida, esperando al almacén',
        Prestada: 'En uso',
        Devuelta: 'Devuelta',
        Rechazada: 'Rechazada',
        Perdida: 'Perdida',
        Cobrada: 'Cobrada'
    };

    // Nunca el nombre del enum: un valor nuevo de la API sale con un texto neutro
    function textoEstado(estado) {
        return Object.hasOwn(ESTADOS, estado) ? ESTADOS[estado] : 'En seguimiento';
    }

    // Lo que el Encargado dejó dicho: el motivo de un rechazo o el monto de una pérdida o un cobro
    function notaDe(prestamo) {
        const motivo = (prestamo.observaciones ?? '').trim();
        if (prestamo.estado === 'Rechazada' && motivo) return 'Motivo: ' + motivo;
        if ((prestamo.estado === 'Perdida' || prestamo.estado === 'Cobrada') && prestamo.montoCobrado != null)
            return 'Cobrado: ' + Number(prestamo.montoCobrado).toLocaleString('es-MX', { style: 'currency', currency: 'MXN' });
        return '';
    }

    // Un aviso nuevo no debe borrar por qué falló el envío anterior (por ejemplo el 409 de la API)
    function mensajeConMotivo(motivo, mensaje) {
        const previo = (motivo ?? '').trim();
        return previo ? previo + ' ' + mensaje : mensaje;
    }

    // Solo se pide lo que el almacén puede entregar: activa y con piezas sin prestar
    function opcionesHerramientas(lista) {
        return (lista ?? [])
            .filter(h => h.estado === 'Activa' && h.disponibles > 0)
            .map(h => ({
                id: h.id,
                texto: h.nombre + (h.marca ? ' (' + h.marca + ')' : '') + ' · ' + h.disponibles + (h.disponibles === 1 ? ' disponible' : ' disponibles'),
                disponibles: h.disponibles,
                pedidas: h.pedidas ?? 0
            }));
    }

    // Lo que se ve bajo la herramienta elegida. Las pedidas (peticiones de cualquier técnico, incluidas las propias, que el Encargado
    // aún no entrega) no apartan piezas: solo la entrega las descuenta. Si las pedidas más lo que se va a pedir (1 mientras no haya
    // una cantidad válida) pasan lo disponible, la entrega de esta petición puede fallar
    function textoDisponibles(opcion, cantidad) {
        if (!opcion) return '';
        const texto = opcion.disponibles + (opcion.disponibles === 1 ? ' pieza disponible' : ' piezas disponibles');
        const pedidas = opcion.pedidas ?? 0;
        if (pedidas <= 0) return texto;
        const pide = Number.isInteger(cantidad) && cantidad > 0 ? cantidad : 1;
        return texto + ' · ' + pedidas + (pedidas === 1 ? ' ya pedida' : ' ya pedidas') + ', sin entregar'
            + (pedidas + pide > opcion.disponibles ? (pedidas === 1 ? ': si se entrega' : ': si se entregan') + ' antes, puede no alcanzar.' : '.');
    }

    function opcionesOrdenes(lista) {
        return (lista ?? []).map(o => ({ numControl: o.numControl, texto: '#' + o.numControl + (o.tipoServicio ? ' · ' + o.tipoServicio : '') }));
    }

    const esEnteroPositivo = valor => Number.isInteger(Number(valor)) && Number(valor) > 0;

    // El entero si el texto son solo dígitos; NaN si no (vacío, negativo, decimal, notación científica...)
    function leerCantidad(texto) {
        const limpio = String(texto ?? '').trim();
        return /^\d+$/.test(limpio) ? Number(limpio) : NaN;
    }

    // Las líneas de un pedido: { codHerramientas, nombre, cantidad (número), disponibles }. null = todo bien (la lista vacía la rechaza validarPedido)
    function validarLineas(lineas) {
        if (lineas.length > MAXIMO_LINEAS) return 'Un pedido no puede llevar más de ' + MAXIMO_LINEAS + ' herramientas.';
        if (lineas.some(l => !Number.isInteger(l.cantidad) || l.cantidad < 1)) return 'La cantidad debe ser un número entero mayor a cero.';
        if (new Set(lineas.map(l => l.codHerramientas)).size !== lineas.length) return 'No repitas la misma herramienta: suma sus piezas en una sola línea.';
        const corta = lineas.find(l => l.cantidad > l.disponibles);
        if (corta) return 'Solo hay ' + corta.disponibles + ' pieza(s) disponibles de ' + corta.nombre + '.';
        if (lineas.some(l => l.cantidad > MAXIMO_CANTIDAD)) return 'La cantidad no puede pasar de ' + MAXIMO_CANTIDAD + '.';
        return null;
    }

    function validarPedido(numControl, lineas) {
        if (!esEnteroPositivo(numControl ?? 0)) return 'Elige la orden para la que pides la herramienta.';
        if (lineas.length === 0) return 'Agrega al menos una herramienta.';
        return validarLineas(lineas);
    }

    // Lo que oye quien usa un lector de pantalla cuando una línea entra o sale del pedido (el foco vuelve al select y no dice nada)
    function anuncioDeLinea(accion, nombre, total) {
        const que = accion === 'agregada' ? 'Agregaste ' + nombre + ' al pedido.' : 'Quitaste ' + nombre + ' del pedido.';
        const cuantas = total === 0 ? 'El pedido está vacío.' : 'Llevas ' + total + (total === 1 ? ' herramienta.' : ' herramientas.');
        return que + ' ' + cuantas;
    }

    // resultados: una entrada por línea enviada, { nombre, error } con error null si salió bien
    function resumenDelEnvio(resultados) {
        const fallos = resultados.filter(r => r.error !== null);
        if (fallos.length === 0) {
            return {
                todasOk: true,
                texto: resultados.length === 1
                    ? 'Petición enviada. El Encargado la entregará.'
                    : resultados.length + ' peticiones enviadas. El Encargado las entregará.'
            };
        }
        const salieron = resultados.length - fallos.length;
        const prefijo = salieron > 0 ? salieron + ' de ' + resultados.length + ' peticiones enviadas. ' : '';
        const motivos = fallos.map(f => 'No se pudo pedir ' + f.nombre + ': ' + f.error + (f.error.endsWith('.') ? '' : '.'));
        return { todasOk: false, texto: prefijo + motivos.join(' ') };
    }

    // El cuerpo del POST api/Prestamos
    function cuerpoPedido({ numControl, codHerramientas, cantidad }) {
        return { numControl: Number(numControl), codHerramientas: Number(codHerramientas), cantidad: Number(String(cantidad).trim()) };
    }

    const api = { MAXIMO_CANTIDAD, MAXIMO_LINEAS, textoEstado, notaDe, mensajeConMotivo, opcionesHerramientas, textoDisponibles, opcionesOrdenes, leerCantidad, validarLineas, validarPedido, anuncioDeLinea, resumenDelEnvio, cuerpoPedido };
    if (typeof window !== 'undefined') window.Herramientas = api;
    if (typeof module !== 'undefined') module.exports = api;
})();
