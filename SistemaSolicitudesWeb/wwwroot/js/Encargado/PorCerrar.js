(function () {
    // "Por cerrar" (jefe ejecutor): órdenes que el técnico terminó. Cerrar con la contraseña (en la vista de muestra NO se revisa ni
    // se guarda: bandeja.js vacía el campo al terminar, al volver y al cambiar de orden) o regresarla con un motivo.
    // Muestra lo que hizo el técnico, los materiales y las herramientas: con una sin devolver no se deja cerrar (la API da 409).
    if (!document.getElementById('vistaPorCerrar')) return;
    const E = window.Encargado;
    const VB = window.VistoBueno;
    const fuente = FuenteEncargado.crear();
    const SIN_DEVOLVER = 'La orden tiene herramientas prestadas sin devolver. Recíbelas o repórtalas como perdidas antes de cerrarla.';

    function lineas(lista, texto) {
        return lista.length
            ? lista.map(x => Object.assign(document.createElement('li'), { textContent: texto(x) }))
            : [Object.assign(document.createElement('li'), { textContent: 'Ninguno.' })];
    }

    BandejaEncargado.iniciar({
        raiz: 'vistaPorCerrar', cancelar: '__encPorCerrarCancelar', fuente, pestanaInicial: 'porCerrar',
        // Lo que hizo el técnico, materiales y préstamos. Deja en el contexto si hay herramientas sin devolver
        extra: async n => {
            const [materiales, prestamos] = await Promise.all([fuente.materiales(n), fuente.prestamosDeOrden(n)]);
            return ($, detalle) => {
                $('cieRealizado').textContent = detalle.trabajoRealizado || 'El técnico no escribió qué hizo.';
                // CONECTAR: OrdenMaterialDto trae unidadMedida y no trae codigo (ver fuenteEncargado.materiales)
                $('cieMateriales').replaceChildren(...lineas(materiales, m => m.cantidad + ' ' + m.unidad + ' · ' + m.nombre + ' (' + m.codigo + ')'));
                $('ciePrestamos').replaceChildren(...lineas(prestamos, p => p.herramienta + ' · ' + p.cantidad + ' pieza(s) · '
                    + (p.estado === 'Prestada' ? 'sin devolver desde ' + VB.textoFecha(p.fechaPrestamo) : p.estado.toLowerCase())));
                const sinDevolver = prestamos.filter(p => p.estado === 'Prestada');
                $('cieAlerta').hidden = sinDevolver.length === 0;
                $('cieAlerta').textContent = sinDevolver.length ? SIN_DEVOLVER + ' Hazlo en "Préstamos".' : '';
                return { sinDevolver: sinDevolver.length };
            };
        },
        pestanas: {
            porCerrar: {
                cargar: () => fuente.porCerrar(),
                vacio: 'No hay órdenes terminadas esperando que las cierres.',
                resumen: n => (n === 1 ? '1 orden por cerrar' : n + ' órdenes por cerrar'),
                acciones: [
                    { id: 'cerrar', texto: 'Cerrar la orden', clase: 'btn-primary', clave: true, confirmar: 'Sí, cerrar la orden',
                      validar: E.validarCierre, ejecutar: (n, clave) => fuente.cerrar(n, clave),
                      bloqueo: ctx => (ctx.sinDevolver ? SIN_DEVOLVER : null),
                      hecho: n => 'Orden ' + n + ' cerrada.' },
                    { id: 'noCerrar', texto: 'No cerrar', clase: 'btn-outline-danger', etiqueta: 'Motivo por el que no la cierras',
                      ayuda: 'La orden vuelve a En proceso y el técnico verá tu motivo.', confirmar: 'Sí, regresarla al técnico', claseConfirmar: 'btn-danger',
                      maximo: E.MAXIMO_MOTIVO, validar: E.validarNoCierre, ejecutar: (n, v) => fuente.noCerrar(n, v),
                      hecho: n => 'Orden ' + n + ' regresada al técnico.' }
                ]
            }
        }
    });
})();
