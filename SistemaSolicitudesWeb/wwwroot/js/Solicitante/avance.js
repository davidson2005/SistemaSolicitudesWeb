(function () {
    // Avance de una solicitud en 4 pasos: 1 Enviada, 2 Visto bueno, 3 En atención, 4 Cerrada.
    // Se calcula solo con el estado de la solicitud y el de su orden (nombres de los enum de la API).
    const PASOS = 4;

    const TEXTO_ORDEN = {
        PorAsignar: 'Esperando técnico',
        Asignada: 'Técnico asignado',
        EnDiagnostico: 'Técnico en revisión',
        EnProceso: 'En reparación',
        EnPausa: 'En pausa',
        FinalizadaTecnico: 'Trabajo terminado, falta el cierre'
    };

    // Un valor nuevo del enum de la API que aquí aún no tenga texto: nunca se muestra su nombre técnico ni "undefined"
    const TEXTO_SOLICITUD_DESCONOCIDA = 'En seguimiento';
    const TEXTO_ORDEN_DESCONOCIDA = 'En atención';

    const resultado = (actual, texto, tono) => ({ pasos: PASOS, actual, texto, tono });

    function calcular(estado, estadoOrden) {
        switch (estado) {
            case 'PorAprobar':
                return resultado(1, 'Esperando visto bueno de tu jefe de área', 'espera');
            case 'Pendiente':
                return resultado(2, 'Esperando a mantenimiento', 'espera');
            // Una solicitud muerta no avanza, aunque su orden haya llegado a algún estado
            case 'Rechazada':
                return resultado(0, 'Rechazada', 'alto');
            case 'Cancelada':
                return resultado(0, 'Cancelada', 'alto');
            case 'Aceptada':
                if (!estadoOrden) return resultado(2, 'Aceptada, falta generar la orden', 'info');
                if (estadoOrden === 'Cerrada') return resultado(4, 'Terminada', 'ok');
                if (estadoOrden === 'Cancelada') return resultado(0, 'Orden cancelada', 'alto');
                // hasOwn: "constructor" o "toString" no son estados y no deben salir como texto
                return resultado(3, Object.hasOwn(TEXTO_ORDEN, estadoOrden) ? TEXTO_ORDEN[estadoOrden] : TEXTO_ORDEN_DESCONOCIDA, 'info');
            default:
                return resultado(0, TEXTO_SOLICITUD_DESCONOCIDA, 'info');
        }
    }

    // Texto legible del estado de una orden (para el detalle): el mismo que ve la lista
    const textoOrden = estadoOrden => calcular('Aceptada', estadoOrden).texto;

    // "1 día", "2 días"; sin valor, vacío
    const textoDias = dias => (dias == null ? '' : dias + (dias === 1 ? ' día' : ' días'));

    if (typeof window !== 'undefined') window.Avance = { calcular, textoOrden, textoDias };
    if (typeof module !== 'undefined') module.exports = { calcular, textoOrden, textoDias };
})();
