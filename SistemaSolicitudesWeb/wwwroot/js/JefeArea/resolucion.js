(function () {
    // Lógica pura de "Por aprobar": no toca el DOM para poder probarla con node:test.

    // El motivo de un rechazo lo exige la API y no puede pasar de 250 caracteres (RechazarSolicitudDto)
    const MAXIMO_MOTIVO = 250;

    // El cuerpo del PUT .../Rechazar, o null si el motivo no es válido (entonces no se manda nada)
    function cuerpoRechazo(motivo) {
        const limpio = (motivo ?? '').trim();
        return limpio === '' || limpio.length > MAXIMO_MOTIVO ? null : { motivo: limpio };
    }

    function textoResultado(accion, folio) {
        return accion === 'aprobar'
            ? 'Solicitud ' + folio + ' aprobada. Ya pasó a mantenimiento.'
            : 'Solicitud ' + folio + ' rechazada. La persona verá tu motivo.';
    }

    // Folio que queda seleccionado al quitar el resuelto: el que ocupa su lugar, el último si era el último, null si no queda ninguno
    function siguienteFolio(folios, resuelto) {
        const restantes = folios.filter(f => f !== resuelto);
        if (restantes.length === 0) return null;
        const indice = folios.indexOf(resuelto);
        if (indice === -1) return restantes[0];
        return restantes[Math.min(indice, restantes.length - 1)];
    }

    function textoPendientes(total) {
        if (total === 0) return 'No hay solicitudes por aprobar.';
        return total === 1 ? '1 solicitud por aprobar' : total + ' solicitudes por aprobar';
    }

    // 404 (ya no existe para este jefe) y 409 (otra persona ya la resolvió): se muestra el mensaje y se recarga la lista
    const debeRecargar = status => status === 404 || status === 409;

    // Mientras la llamada anterior no termina (bien o mal), las demás se ignoran: un doble clic manda una sola petición
    function unaALaVez(accion) {
        let enCurso = false;
        return async () => {
            if (enCurso) return undefined;
            enCurso = true;
            try {
                return await accion();
            } finally {
                enCurso = false;
            }
        };
    }

    const api = { cuerpoRechazo, textoResultado, siguienteFolio, textoPendientes, debeRecargar, unaALaVez };
    if (typeof window !== 'undefined') window.Resolucion = api;
    if (typeof module !== 'undefined') module.exports = api;
})();
