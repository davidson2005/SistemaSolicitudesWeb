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

    // Valor de la opción "Otro (escríbelo)" de la lista de lugares: no es un id, así que nunca choca con uno
    const VALOR_OTRO = 'otro';

    // Opciones de "Aula, laboratorio o lugar" con los lugares del edificio ({ id, nombre }). Con lugares, la primera pide elegir
    // (valor vacío: required la marca inválida); sin lugares queda solo "Otro", que al ser la primera opción queda elegida
    function opcionesDeLugar(lista) {
        const otro = { texto: 'Otro (escríbelo)', valor: VALOR_OTRO };
        if (!lista.length) return [otro];
        return [
            { texto: 'Selecciona el lugar', valor: '' },
            ...lista.map(l => ({ texto: l.nombre, valor: String(l.id) })),
            otro
        ];
    }

    // Lo que se manda a la API: el id del lugar de la lista (la API guarda su nombre) o, con "Otro", el texto escrito
    function datosDelLugar(valorElegido, textoOtro) {
        if (valorElegido === VALOR_OTRO) return { lugarId: null, lugarFalla: (textoOtro ?? '').trim() };
        // Sin nada elegido no va un id 0 (la API diría "no existe"): va sin lugar y la API pide escribirlo
        return { lugarId: Number(valorElegido) || null, lugarFalla: '' };
    }

    // Los rechazos de la API porque el lugar elegido ya no está o no es del edificio (mensajes de SolicitudService.CrearAsync):
    // después de uno, la lista de lugares se recarga para que no se vuelva a elegir el mismo
    function esErrorDeLugar(mensaje) {
        return typeof mensaje === 'string' && mensaje.startsWith('El lugar seleccionado ');
    }

    const exportar = { urlTrasCrear, exigirTexto, opcionesDeLugar, datosDelLugar, esErrorDeLugar, VALOR_OTRO };
    if (typeof window !== 'undefined') window.FormularioSolicitud = exportar;
    if (typeof module !== 'undefined') module.exports = exportar;
})();
