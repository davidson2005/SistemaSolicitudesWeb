(function () {
    // "Autorizaciones" (jefe ejecutor): por validar (validar el dictamen o rechazar) y rechazadas (reabrir o cancelar la orden).
    // El maestro-detalle lo hace bandeja.js; aquí solo van las pestañas y sus acciones. Datos de ejemplo de fuenteEncargado.js.
    if (!document.getElementById('vistaAutorizaciones')) return;
    const E = window.Encargado;
    const fuente = FuenteEncargado.crear();
    const motivo = (accion, etiqueta, ayuda, confirmar, clase, ejecutar) => ({
        id: accion, etiqueta, ayuda, confirmar, claseConfirmar: clase, maximo: E.MAXIMO_MOTIVO,
        validar: valor => E.validarMotivoAutorizacion(accion === 'cancelar' ? 'cancelar' : accion, valor), ejecutar
    });

    BandejaEncargado.iniciar({
        raiz: 'vistaAutorizaciones', cancelar: '__encAutorizacionesCancelar', fuente, pestanaInicial: 'porValidar',
        pestanas: {
            porValidar: {
                cargar: () => fuente.porValidar(),
                vacio: 'No hay dictámenes esperando tu validación.',
                resumen: n => (n === 1 ? '1 dictamen por validar' : n + ' dictámenes por validar'),
                acciones: [
                    { id: 'validar', texto: 'Validar y pasar al subdirector', clase: 'btn-primary', sinTexto: true, ejecutar: n => fuente.validar(n),
                      hecho: n => 'Dictamen de la orden ' + n + ' validado. Pasó al subdirector.' },
                    { ...motivo('rechazo', 'Motivo del rechazo', 'El técnico y tú podrán revisarlo; luego decides si se reabre o se cancela.', 'Sí, rechazar', 'btn-danger',
                        (n, v) => fuente.rechazarAutorizacion(n, v)), texto: 'Rechazar', clase: 'btn-outline-danger',
                      hecho: n => 'Autorización de la orden ' + n + ' rechazada.' }
                ]
            },
            rechazadas: {
                cargar: () => fuente.rechazadas(),
                vacio: 'No hay autorizaciones rechazadas esperando tu decisión.',
                resumen: n => (n === 1 ? '1 rechazada espera tu decisión' : n + ' rechazadas esperan tu decisión'),
                acciones: [
                    { ...motivo('reabrir', 'Nota para reabrir', 'Qué cambió desde el rechazo (por ejemplo, ya llegó la segunda cotización). La autorización vuelve a empezar.', 'Sí, reabrir', 'btn-primary',
                        (n, v) => fuente.reabrir(n, v)), texto: 'Reabrir', clase: 'btn-primary',
                      hecho: n => 'Autorización de la orden ' + n + ' reabierta.' },
                    { ...motivo('cancelar', 'Motivo de la cancelación', 'La orden se cancela y no se puede deshacer.', 'Sí, cancelar la orden', 'btn-danger',
                        (n, v) => fuente.cancelarOrden(n, v)), texto: 'Cancelar la orden', clase: 'btn-outline-danger',
                      hecho: n => 'Orden ' + n + ' cancelada.' }
                ]
            }
        }
    });
})();
