(function () {
    // Lógica pura de "Cancelar solicitud" en "Mis solicitudes": no toca el DOM para poder probarla con node:test.

    // La API solo deja cancelar mientras nadie la ha aceptado (SolicitudService.CancelarAsync); llegan nombres exactos del enum
    const ESTADOS_CANCELABLES = ['PorAprobar', 'Pendiente'];

    const sePuedeCancelar = estado => ESTADOS_CANCELABLES.includes(estado);

    const textoCancelada = folio => 'Solicitud ' + folio + ' cancelada.';

    const rutaCancelar = folio => '/Proxy/Solicitudes/' + encodeURIComponent(folio) + '/Cancelar';

    // A dónde vuelve el foco al cerrar el detalle. Si las filas se volvieron a dibujar (cancelada, o 409/404 al cancelar), el botón que
    // abrió el modal ya no está: se busca el del mismo folio y, si tampoco, el respaldo (la tabla), nunca <body>.
    // Solo el aviso de éxito mueve la vista: está arriba y la persona pudo haber bajado en la lista
    function focoAlCerrar({ disparador, aviso, folios, folio, respaldo }) {
        if (disparador?.isConnected) return { elemento: disparador, preventScroll: disparador !== aviso };
        const mismo = folio ? folios.find(b => b.textContent === folio) : undefined;
        return { elemento: mismo ?? respaldo, preventScroll: true };
    }

    // Mientras sale la petición: el botón lo dice y, si el servidor no contesta en 30 s, se deja de esperar (apiClient no tiene límite)
    const TEXTO_ENVIANDO = 'Cancelando…';
    const TIEMPO_LIMITE_MS = 30000;

    const vencioElTiempo = error => error?.name === 'TimeoutError';

    // 404 (ya no existe), 409 (alguien la aceptó) o tiempo vencido (la cancelación pudo haber llegado): se muestra su estado real
    const debeRecargar = error => error?.status === 404 || error?.status === 409 || vencioElTiempo(error);

    function mensajeDeFallo(error) {
        if (vencioElTiempo(error)) return 'El servidor no respondió a tiempo. Revisa abajo si la solicitud quedó cancelada.';
        return error?.message || 'No se pudo cancelar la solicitud.';
    }

    // Separa el resultado de la petición de lo que la pantalla hace después: un fallo de alExito no se informa como
    // "no se pudo cancelar" (la solicitud sí se canceló), y si la persona ya salió de la pantalla no se toca nada
    async function ejecutar({ enviar, vigente, alExito, alFallo }) {
        let error = null;
        let fallo = false;
        try {
            await enviar();
        } catch (e) {
            error = e;
            fallo = true;
        }
        if (!vigente()) return;
        if (fallo) alFallo(error);
        else alExito();
    }

    const api = {
        sePuedeCancelar, textoCancelada, rutaCancelar, focoAlCerrar,
        TEXTO_ENVIANDO, TIEMPO_LIMITE_MS, debeRecargar, mensajeDeFallo, ejecutar
    };
    if (typeof window !== 'undefined') window.Cancelacion = api;
    if (typeof module !== 'undefined') module.exports = api;
})();
