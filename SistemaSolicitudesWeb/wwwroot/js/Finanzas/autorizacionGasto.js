(function () {
    // Lógica pura de las pantallas de Finanzas: no toca el DOM para poder probarla con node:test.
    // Reglas, mensajes y orden copiados del controlador (POST api/Ordenes/{n}/Autorizacion/Autorizar) y de AutorizacionService.
    // Lo común con el subdirector (pasos, decisiones, en qué va la orden) sale de vistoBueno.js.
    const VB = typeof module !== 'undefined' && typeof require === 'function' ? require('../Subdirector/vistoBueno.js') : window.VistoBueno;

    const MAXIMO_BYTES = 5 * 1024 * 1024;          // CotizacionOrden.MaximoBytes
    const MAXIMO_MONTO = 99999999.99;
    const MAXIMO_MOTIVO = 500;                     // DecisionAutorizacion.MaximoMotivo
    const TIPOS = ['application/pdf', 'image/jpeg', 'image/png'];
    const EXTENSIONES = /\.(pdf|jpe?g|png)$/i;

    // Como decimal.TryParse(..., AllowDecimalPoint, InvariantCulture) tras Trim: sin signo, sin miles, sin exponente
    // decimal guarda hasta 28-29 dígitos: con más, TryParse falla y el controlador dice "no es un número válido"
    const MAXIMO_DIGITOS = 28;
    function partesDelMonto(texto) {
        const limpio = (texto ?? '').trim();
        const m = /^(\d*)(?:\.(\d*))?$/.exec(limpio);
        if (!m || (m[1] === '' && !m[2])) return null;
        return { entera: m[1].replace(/^0+(?=\d)/, ''), decimales: (m[2] ?? '').replace(/0+$/, '') };
    }
    function leerMonto(texto) {
        const limpio = (texto ?? '').trim();
        if (limpio === '') return null;
        const p = partesDelMonto(limpio);
        if (!p || p.entera.length + p.decimales.length > MAXIMO_DIGITOS) return NaN;
        return Number(limpio);
    }
    // La regla del servicio, decidida con el TEXTO (como decimal): Number redondea "1850.0000000000001" a 1850
    function montoAceptable(texto) {
        const valor = leerMonto(texto);
        if (valor == null || Number.isNaN(valor)) return false;
        return partesDelMonto(texto).decimales.length <= 2 && valor > 0 && valor <= MAXIMO_MONTO;
    }
    const error = (campo, mensaje) => ({ campo, mensaje });

    // El tipo se juzga con los datos del archivo (la API lo detecta por su contenido, y decide): basta el tipo o la extensión.
    // El archivo no se lee ni se guarda aquí
    const tipoValido = archivo => TIPOS.includes(archivo.type) || EXTENSIONES.test(archivo.name ?? '');

    function validarAutorizacion({ partida, monto, motivo, archivo }, { costoEstimado }) {
        // El controlador: cotización presente, su peso y el monto legible
        if (!archivo) return error('cotizacion', 'Adjunta la cotización (PDF, JPG o PNG).');
        if (archivo.size > MAXIMO_BYTES) return error('cotizacion', 'La cotización debe pesar como máximo 5 MB.');
        const valor = leerMonto(monto);
        if (Number.isNaN(valor)) return error('monto', 'El monto autorizado no es un número válido (usa punto decimal, por ejemplo 1500.50).');

        // El servicio: partida, monto, motivo del cambio y la cotización
        const p = (partida ?? '').trim();
        if (!/^[0-9]{5}$/.test(p)) return error('partida', 'La partida debe tener exactamente 5 dígitos, por ejemplo 35101.');
        if (!montoAceptable(monto))
            return error('monto', 'Escribe el monto autorizado (mayor a cero y con máximo 2 decimales).');
        if (costoEstimado != null && valor !== costoEstimado) {
            const texto = (motivo ?? '').trim();
            if (!texto) return error('motivo', `El monto es distinto al costo estimado (${costoEstimado.toFixed(2)}). Escribe el motivo del cambio.`);
            if (texto.length > MAXIMO_MOTIVO) return error('motivo', `El motivo no puede pasar de ${MAXIMO_MOTIVO} caracteres.`);
        }
        if (archivo.size === 0) return error('cotizacion', 'La cotización debe pesar entre 1 byte y 5 MB.');
        if (!tipoValido(archivo)) return error('cotizacion', 'La cotización no es un PDF, JPG o PNG válido.');
        return null;
    }

    // El motivo solo se pide (y se muestra) si hay costo estimado y el monto escrito es otro
    // Con un monto que no pasaría la regla no se pide motivo ni se dice diferencia (el error del monto lo explica)
    function necesitaMotivo(costoEstimado, montoTexto) {
        return costoEstimado != null && montoAceptable(montoTexto) && leerMonto(montoTexto) !== costoEstimado;
    }

    const MONEDA = new Intl.NumberFormat('es-MX', { minimumFractionDigits: 2, maximumFractionDigits: 2 });
    function textoDiferencia(costoEstimado, montoTexto) {
        if (costoEstimado == null || !montoAceptable(montoTexto)) return '';
        const valor = leerMonto(montoTexto);
        const diferencia = Math.round((valor - costoEstimado) * 100) / 100;
        if (diferencia === 0) return 'Igual al costo estimado.';
        return '$' + MONEDA.format(Math.abs(diferencia)) + (diferencia > 0 ? ' más' : ' menos') + ' que lo estimado.';
    }

    // Los campos del multipart que espera la API (más el archivo "cotizacion"). Al conectar: FormData con estos y el archivo
    const cuerpoAutorizacion = ({ partida, monto, motivo }) =>
        ({ partida: (partida ?? '').trim(), montoAutorizado: (monto ?? '').trim(), motivoCambioMonto: (motivo ?? '').trim() });

    function textoPendientes(total) {
        if (total === 0) return 'No hay gastos esperando tu autorización.';
        return total === 1 ? '1 orden espera la autorización del gasto' : total + ' órdenes esperan la autorización del gasto';
    }

    function textoResultado(accion, n, conectado) {
        if (!conectado) {
            return accion === 'autorizar'
                ? 'Pendiente de conectar: aquí se autorizaría el gasto de la orden ' + n + '.'
                : 'Pendiente de conectar: aquí se rechazaría la orden ' + n + ' con tu motivo.';
        }
        return accion === 'autorizar'
            ? 'Gasto de la orden ' + n + ' autorizado. La orden pasó a En proceso.'
            : 'Orden ' + n + ' rechazada. El jefe ejecutor verá tu motivo.';
    }

    // Una fila por orden con la última decisión de Finanzas (de quien sea: también SUPER_ADMIN)
    function filasHistorial(items) {
        return items.flatMap(({ orden, autorizacion }) => {
            const d = VB.ultimaDecisionDelPaso(autorizacion?.decisiones, 'PorPresupuesto');
            if (!d) return [];
            return [{
                numControl: orden.numControl, tipoServicio: orden.tipoServicio, resolucion: d.resolucion, fecha: d.fecha, usuario: d.usuario,
                partida: d.partida, montoAutorizado: d.montoAutorizado, motivo: d.motivo,
                dondeVa: VB.textoDondeVa(autorizacion.autorizacion, orden.estado)
            }];
        });
    }

    const totalAutorizado = filas => Math.round(filas.filter(f => f.resolucion === 'Aprobada')
        .reduce((suma, f) => suma + (f.montoAutorizado ?? 0), 0) * 100) / 100;

    function filtrarPorPartida(filas, texto) {
        const buscada = (texto ?? '').trim();
        return buscada ? filas.filter(f => (f.partida ?? '').startsWith(buscada)) : [...filas];
    }

    const api = {
        MAXIMO_BYTES, MAXIMO_MONTO, MAXIMO_MOTIVO, leerMonto, validarAutorizacion, necesitaMotivo, textoDiferencia, cuerpoAutorizacion,
        textoPendientes, textoResultado, filasHistorial, totalAutorizado, filtrarPorPartida
    };
    if (typeof window !== 'undefined') window.AutorizacionGasto = api;
    if (typeof module !== 'undefined') module.exports = api;
})();
