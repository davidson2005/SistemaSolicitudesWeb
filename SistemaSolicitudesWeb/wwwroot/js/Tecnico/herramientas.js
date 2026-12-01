(function () {
    // Lógica pura de "Mis herramientas" del técnico: textos de estado, opciones del modal y la validación del pedido, que repite los
    // límites de la API para no mandar nada inválido. No toca el DOM para poder probarla con node:test. La API vuelve a validar todo.

    // PrestamoService.MaximoPiezasPorPeticion
    const MAXIMO_CANTIDAD = 1000;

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
                disponibles: h.disponibles
            }));
    }

    function opcionesOrdenes(lista) {
        return (lista ?? []).map(o => ({ numControl: o.numControl, texto: '#' + o.numControl + (o.tipoServicio ? ' · ' + o.tipoServicio : '') }));
    }

    const esEnteroPositivo = valor => Number.isInteger(Number(valor)) && Number(valor) > 0;

    // `cantidad` llega como texto del input; `disponibles` son las piezas de la herramienta elegida. null = todo bien
    function validarPedido({ numControl, codHerramientas, cantidad, disponibles }) {
        if (!esEnteroPositivo(numControl ?? 0)) return 'Elige la orden para la que pides la herramienta.';
        if (!esEnteroPositivo(codHerramientas ?? 0)) return 'Elige la herramienta.';
        const texto = String(cantidad ?? '').trim();
        if (!/^\d+$/.test(texto) || Number(texto) < 1) return 'La cantidad debe ser un número entero mayor a cero.';
        if (Number(texto) > disponibles) return 'Solo hay ' + disponibles + ' pieza(s) disponibles.';
        if (Number(texto) > MAXIMO_CANTIDAD) return 'La cantidad no puede pasar de ' + MAXIMO_CANTIDAD + '.';
        return null;
    }

    // El cuerpo del POST api/Prestamos
    function cuerpoPedido({ numControl, codHerramientas, cantidad }) {
        return { numControl: Number(numControl), codHerramientas: Number(codHerramientas), cantidad: Number(String(cantidad).trim()) };
    }

    const api = { MAXIMO_CANTIDAD, textoEstado, notaDe, mensajeConMotivo, opcionesHerramientas, opcionesOrdenes, validarPedido, cuerpoPedido };
    if (typeof window !== 'undefined') window.Herramientas = api;
    if (typeof module !== 'undefined') module.exports = api;
})();
