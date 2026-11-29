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
                return resultado(3, TEXTO_ORDEN[estadoOrden] ?? estadoOrden, 'info');
            default:
                return resultado(0, String(estado ?? ''), 'info');
        }
    }

    // Texto legible del estado de una orden (para el detalle): el mismo que ve la lista
    const textoOrden = estadoOrden => calcular('Aceptada', estadoOrden).texto;

    if (typeof window !== 'undefined') window.Avance = { calcular, textoOrden };
    if (typeof module !== 'undefined') module.exports = { calcular, textoOrden };
})();
