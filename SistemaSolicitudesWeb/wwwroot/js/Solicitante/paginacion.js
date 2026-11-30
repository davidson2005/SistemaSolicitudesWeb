(function () {
    // Pie de "Mis solicitudes": texto y botones a partir de la página que devolvió la API (no de la que se pidió).
    // sustantivo: lo que se cuenta en el texto ("solicitudes" por defecto; "órdenes" en las pantallas de órdenes)
    function estado(respuesta, sustantivo = 'solicitudes') {
        const hasta = (respuesta.pagina - 1) * respuesta.tamanoPagina + respuesta.datos.length;
        return {
            texto: 'Mostrando ' + hasta + ' de ' + respuesta.total + ' ' + sustantivo,
            hayAnterior: respuesta.pagina > 1,
            haySiguiente: hasta < respuesta.total,
            visible: respuesta.total > 0
        };
    }

    if (typeof window !== 'undefined') window.Paginacion = { estado };
    if (typeof module !== 'undefined') module.exports = { estado };
})();
