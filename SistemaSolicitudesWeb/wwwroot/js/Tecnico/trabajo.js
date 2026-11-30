(function () {
    // Lógica pura de "Mis órdenes" del técnico: textos, qué panel toca y las validaciones que repiten los límites de la API para no
    // mandar nada inválido. No toca el DOM (salvo armar un FormData) para poder probarla con node:test. La API vuelve a validar todo.

    const MB = 1024 * 1024;
    const MAXIMO_FOTOS = 6;
    const MAXIMO_BYTES_FOTO = 5 * MB;
    const TIPOS_DE_FOTO = ['image/jpeg', 'image/png'];
    const MAXIMO_DESCRIPCION = 1000;
    const MAXIMO_REFACCIONES = 500;
    const MAXIMO_COSTO = 99999999.99; // el tope de la API (DictamenService.MaximoCosto)
    const MAXIMO_DIAS = 365;
    const MAXIMO_MOTIVO = 500;
    const MAXIMO_TRABAJO_REALIZADO = 1000;
    const MAXIMO_MATERIALES = 30;

    const ESTADOS = {
        Asignada: 'Por empezar',
        EnDiagnostico: 'En diagnóstico',
        EnProceso: 'En proceso',
        EnPausa: 'En pausa',
        FinalizadaTecnico: 'Esperando el cierre'
    };

    // Nunca el nombre del enum: un valor nuevo de la API sale con un texto neutro
    const textoEstado = estado => (Object.hasOwn(ESTADOS, estado) ? ESTADOS[estado] : 'En seguimiento');

    const AUTORIZACIONES = {
        PorValidar: 'Esperando la validación del jefe ejecutor',
        PorVoBo: 'Esperando el visto bueno del subdirector',
        PorPresupuesto: 'Esperando que Finanzas valide la partida',
        Autorizada: 'Gasto autorizado',
        Rechazada: 'El gasto fue rechazado: el jefe ejecutor decide cómo sigue',
        NoRequiere: 'No requiere gasto'
    };

    const textoAutorizacion = autorizacion => (Object.hasOwn(AUTORIZACIONES, autorizacion) ? AUTORIZACIONES[autorizacion] : 'En revisión');

    function textoOrdenes(cantidad) {
        if (cantidad === 0) return 'No tienes órdenes abiertas.';
        return cantidad === 1 ? '1 orden abierta' : cantidad + ' órdenes abiertas';
    }

    // Qué panel toca según el estado. En diagnóstico, con dictamen ya emitido solo queda esperar a que se resuelva el gasto
    function accionDe(estado, tieneDictamen) {
        switch (estado) {
            case 'Asignada': return 'empezar';
            case 'EnDiagnostico': return tieneDictamen ? 'esperarAutorizacion' : 'dictamen';
            case 'EnProceso': return 'ejecutar';
            case 'EnPausa': return 'reanudar';
            case 'FinalizadaTecnico': return 'esperarCierre';
            default: return 'ninguna';
        }
    }

    // El primer mensaje que impide enviar las fotos, o null
    function validarFotos(fotos) {
        if (fotos.length < 1) return 'Agrega al menos una foto del estado en que encontraste el equipo.';
        if (fotos.length > MAXIMO_FOTOS) return 'Un dictamen lleva como máximo ' + MAXIMO_FOTOS + ' fotos.';
        for (const foto of fotos) {
            if (foto.size < 1) return 'La foto "' + foto.name + '" está vacía.';
            if (!TIPOS_DE_FOTO.includes(foto.type)) return 'La foto "' + foto.name + '" no es JPG ni PNG.';
            if (foto.size > MAXIMO_BYTES_FOTO) return 'La foto "' + foto.name + '" pesa más de 5 MB.';
        }
        return null;
    }

    // El primer mensaje que impide enviar el dictamen, o null. El costo solo cuenta si requiere compra
    function validarDictamen(d) {
        const descripcion = (d.descripcion ?? '').trim();
        if (descripcion === '') return 'Describe el diagnóstico.';
        if (descripcion.length > MAXIMO_DESCRIPCION) return 'La descripción no puede pasar de ' + MAXIMO_DESCRIPCION + ' caracteres.';

        const dias = String(d.dias ?? '').trim();
        if (!/^\d+$/.test(dias) || Number(dias) < 1 || Number(dias) > MAXIMO_DIAS)
            return 'El tiempo estimado debe estar entre 1 y ' + MAXIMO_DIAS + ' días.';

        if (d.requiereCompra) {
            const costo = (d.costo ?? '').trim();
            if (!/^\d+(\.\d{1,2})?$/.test(costo) || Number(costo) <= 0)
                return 'Escribe el costo estimado mayor a cero, con punto decimal y máximo 2 decimales (por ejemplo 1500.50).';
            if (Number(costo) > MAXIMO_COSTO) return 'El costo estimado no puede pasar de ' + MAXIMO_COSTO + '.';
        }

        if ((d.refacciones ?? '').trim().length > MAXIMO_REFACCIONES)
            return 'Las refacciones no pueden pasar de ' + MAXIMO_REFACCIONES + ' caracteres.';
        return null;
    }

    // Los campos que espera POST api/Ordenes/{n}/Dictamen (multipart). El costo va como texto con punto decimal
    function formularioDictamen(d, fotos) {
        const datos = new FormData();
        datos.append('descripcion', (d.descripcion ?? '').trim());
        datos.append('requiereCompra', d.requiereCompra ? 'true' : 'false');
        datos.append('diasEstimados', String(d.dias ?? '').trim());
        // Las refacciones son del camino con compra: el campo va oculto sin ella y la API guardaría su texto igual
        const refacciones = (d.refacciones ?? '').trim();
        if (d.requiereCompra && refacciones !== '') datos.append('refacciones', refacciones);
        if (d.requiereCompra) datos.append('costoEstimado', (d.costo ?? '').trim());
        for (const foto of fotos) datos.append('fotos', foto);
        return datos;
    }

    // El cuerpo del PUT .../Pausa, o null si el motivo no es válido (entonces no se manda nada)
    function cuerpoPausa(motivo) {
        const limpio = (motivo ?? '').trim();
        return limpio === '' || limpio.length > MAXIMO_MOTIVO ? null : { motivo: limpio };
    }

    // El primer mensaje que impide terminar la orden, o null. Cada línea: { materialId, nombre, cantidad, disponible }
    function validarFinalizar(trabajo, lineas) {
        const texto = (trabajo ?? '').trim();
        if (texto === '') return 'Describe el trabajo realizado.';
        if (texto.length > MAXIMO_TRABAJO_REALIZADO) return 'El trabajo realizado no puede pasar de ' + MAXIMO_TRABAJO_REALIZADO + ' caracteres.';
        if (lineas.length > MAXIMO_MATERIALES) return 'Una orden no puede declarar más de ' + MAXIMO_MATERIALES + ' materiales.';
        if (lineas.some(l => !Number.isInteger(l.cantidad) || l.cantidad < 1)) return 'Cada material debe llevar una cantidad entera mayor a cero.';
        if (new Set(lineas.map(l => l.materialId)).size !== lineas.length) return 'No repitas el mismo material: suma sus cantidades en una sola línea.';
        const corta = lineas.find(l => l.cantidad > l.disponible);
        if (corta) return 'No hay suficiente ' + corta.nombre + ': hay ' + corta.disponible + '.';
        return null;
    }

    // El cuerpo del PUT .../Finalizar: el texto recortado y de cada línea solo lo que la API recibe
    function cuerpoFinalizar(trabajo, lineas) {
        return {
            trabajoRealizado: (trabajo ?? '').trim(),
            materiales: lineas.map(l => ({ materialId: l.materialId, cantidad: l.cantidad }))
        };
    }

    const api = { textoEstado, accionDe, textoAutorizacion, textoOrdenes, validarFotos, validarDictamen, formularioDictamen, cuerpoPausa, validarFinalizar, cuerpoFinalizar };
    if (typeof window !== 'undefined') window.Trabajo = api;
    if (typeof module !== 'undefined') module.exports = api;
})();
