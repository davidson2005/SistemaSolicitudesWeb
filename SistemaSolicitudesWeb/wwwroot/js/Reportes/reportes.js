(function () {
    // Lógica pura de "Reportes" (SUPER_ADMIN): no toca el DOM para poder probarla con node:test.
    // Reglas y mensajes copiados de ReporteService de la API.

    const MAXIMO_FILAS = 2000;
    const MAXIMO_DIAS = 366;
    const DIAS_POR_OMISION = 30;

    // Nombres de los enum de la API (lo que viaja en ?estado=), su número (la API ordena los totales por él) y su texto para la lista
    const ESTADOS_ORDEN = Object.freeze([
        { valor: 'PorAsignar', numero: 7, texto: 'Por asignar' }, { valor: 'EnDiagnostico', numero: 8, texto: 'En diagnóstico' }, { valor: 'Asignada', numero: 1, texto: 'Asignada' },
        { valor: 'EnProceso', numero: 2, texto: 'En proceso' }, { valor: 'EnPausa', numero: 3, texto: 'En pausa' }, { valor: 'FinalizadaTecnico', numero: 4, texto: 'Finalizada por el técnico' },
        { valor: 'Cerrada', numero: 5, texto: 'Cerrada' }, { valor: 'Cancelada', numero: 6, texto: 'Cancelada' }
    ]);
    const ESTADOS_PRESTAMO = Object.freeze([
        { valor: 'Solicitada', numero: 5, texto: 'Solicitada' }, { valor: 'Prestada', numero: 1, texto: 'Prestada' }, { valor: 'Devuelta', numero: 2, texto: 'Devuelta' },
        { valor: 'Perdida', numero: 3, texto: 'Perdida' }, { valor: 'Cobrada', numero: 4, texto: 'Cobrada' }, { valor: 'Rechazada', numero: 6, texto: 'Rechazada' }
    ]);
    const estadosDe = tipo => tipo === 'prestamos' ? ESTADOS_PRESTAMO : ESTADOS_ORDEN;

    // Fechas 'AAAA-MM-DD' en UTC para no depender de la zona horaria
    const aFecha = texto => { const [a, m, d] = texto.split('-').map(Number); return new Date(Date.UTC(a, m - 1, d)); };
    const aTexto = fecha => fecha.toISOString().slice(0, 10);
    const masDias = (texto, dias) => { const f = aFecha(texto); f.setUTCDate(f.getUTCDate() + dias); return aTexto(f); };
    const diasEntre = (desde, hasta) => Math.round((aFecha(hasta) - aFecha(desde)) / 86400000);

    // Como Rango() de la API: sin hasta, hoy; sin desde, 30 días antes de hasta
    function rangoEfectivo({ desde = '', hasta = '' } = {}, hoy) {
        const h = hasta || hoy;
        return { desde: desde || masDias(h, -DIAS_POR_OMISION), hasta: h };
    }

    // Rango, estado y ubicación, en el orden de la API. Devuelve el mensaje o null
    const FECHA = /^\d{4}-\d{2}-\d{2}$/;
    function validarFiltro(filtro, { hoy, lugares, estados }) {
        // Un año de 5 dígitos compararía mal como texto; la API tampoco acepta una fecha final fuera de rango
        if (filtro.hasta && !FECHA.test(filtro.hasta)) return 'La fecha final no es válida.';
        if (filtro.desde && !FECHA.test(filtro.desde)) return 'La fecha inicial no es válida.';
        const { desde, hasta } = rangoEfectivo(filtro, hoy);
        if (desde > hasta) return 'La fecha inicial no puede ser posterior a la final.';
        if (diasEntre(desde, hasta) > MAXIMO_DIAS) return `El rango no puede pasar de ${MAXIMO_DIAS} días.`;
        const estado = (filtro.estado ?? '').trim().toLowerCase();
        if (estado && !estados.some(e => e.valor.toLowerCase() === estado)) return 'El estado no es válido.';
        if (filtro.edificioId != null && filtro.lugarId != null) {
            const lugar = lugares.find(l => l.id === filtro.lugarId);
            if (lugar && lugar.edificioId !== filtro.edificioId) return 'El lugar no es de ese edificio.';
        }
        return null;
    }

    // Atajos de rango que un administrador usa a diario
    function atajo(nombre, hoy) {
        const [a, m] = hoy.split('-').map(Number);
        const dosDigitos = n => String(n).padStart(2, '0');
        if (nombre === 'esteMes') return { desde: `${a}-${dosDigitos(m)}-01`, hasta: hoy };
        if (nombre === 'esteAnio') return { desde: `${a}-01-01`, hasta: hoy };
        if (nombre === 'mesPasado') {
            const inicio = new Date(Date.UTC(a, m - 2, 1));
            const fin = new Date(Date.UTC(a, m - 1, 0));
            return { desde: aTexto(inicio), hasta: aTexto(fin) };
        }
        return { desde: masDias(hoy, -DIAS_POR_OMISION), hasta: hoy };
    }

    const lugaresDe = (lugares, edificioId) => edificioId == null ? [] : lugares.filter(l => l.edificioId === edificioId);

    const normalizar = valor => (valor ?? '').normalize('NFD').replace(/\p{Diacritic}/gu, '').toLowerCase();
    function filtrarFilas(filas, texto) {
        const buscado = normalizar(texto.trim());
        return buscado ? filas.filter(f => f.some(celda => normalizar(celda).includes(buscado))) : filas;
    }

    // Normalizar() de la API: sin acentos, minúsculas, lo que no es letra o dígito pasa a '-', y sin "reporte-de-"
    function nombreArchivo(titulo, desde, hasta, extension) {
        const limpio = normalizar(titulo).replace(/[^\p{L}\p{N}]/gu, '-').replace('reporte-de-', '');
        return 'reporte-' + limpio + '-' + desde.replaceAll('-', '') + '-' + hasta.replaceAll('-', '') + '.' + extension;
    }

    // CSV para Excel, con las mismas reglas que Inventario: BOM, CRLF, comillas y apóstrofo delante de lo que parece fórmula (OWASP)
    function celdaCsv(valor) {
        let texto = valor == null ? '' : String(valor);
        if (/^[=+\-@\t\r]/.test(texto)) texto = "'" + texto;
        return '"' + texto.replace(/"/g, '""') + '"';
    }
    const encabezadoCsv = texto => /[",\r\n]/.test(texto) ? '"' + texto.replace(/"/g, '""') + '"' : texto;
    function aCsv(columnas, filas) {
        return '﻿' + [columnas.map(encabezadoCsv).join(','), ...filas.map(f => f.map(celdaCsv).join(','))].join('\r\n');
    }

    const demasiadas = total => `El reporte tiene ${total} filas y el máximo es ${MAXIMO_FILAS}. Acota el rango de fechas o agrega un filtro.`;

    // El limitador "pdf" de la API también frena el JSON de reportes (2 a la vez por usuario): su 429 habla de PDF
    function mensajeDeFallo(error) {
        if (error?.status === 429) return 'Hay demasiados reportes generándose a la vez. Espera unos segundos y vuelve a intentar.';
        return error?.message || 'No se pudo generar el reporte.';
    }

    // Para la consulta al conectar: sin vacíos (un "null" en ?estado= daría "El estado no es válido.")
    const aConsulta = filtro => new URLSearchParams(Object.entries(filtro).filter(([, v]) => v !== '' && v != null).map(([k, v]) => [k, String(v)])).toString();

    const primeroVisible = (...candidatos) => candidatos.find(c => c?.isConnected && c.checkVisibility()) ?? null;
    const esClicSimple = evento => !(evento.detail > 1);

    const api = {
        rangoEfectivo, validarFiltro, atajo, ESTADOS_ORDEN, ESTADOS_PRESTAMO, estadosDe, lugaresDe, filtrarFilas, nombreArchivo, aCsv,
        demasiadas, MAXIMO_FILAS, primeroVisible, esClicSimple, masDias, mensajeDeFallo, aConsulta
    };
    if (typeof window !== 'undefined') window.Reportes = api;
    if (typeof module !== 'undefined') module.exports = api;
})();
