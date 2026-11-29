(function () {
    // Ayudas del formulario de "Nueva solicitud", separadas del DOM para poder probarlas.

    // Adónde ir tras crear. La solicitud ya existe: sin folio en la respuesta no es un error, solo se omite el aviso
    function urlTrasCrear(base, respuesta) {
        const folio = respuesta?.folio;
        return folio ? base + '?creada=' + encodeURIComponent(folio) : base;
    }

    // `required` acepta "   "; este campo se marca inválido mientras solo tenga espacios (revisa también el valor inicial)
    function exigirTexto(campo, mensaje) {
        const revisar = () => campo.setCustomValidity(campo.value.trim() === '' ? mensaje : '');
        campo.addEventListener('input', revisar);
        revisar();
    }

    if (typeof window !== 'undefined') window.FormularioSolicitud = { urlTrasCrear, exigirTexto };
    if (typeof module !== 'undefined') module.exports = { urlTrasCrear, exigirTexto };
})();
