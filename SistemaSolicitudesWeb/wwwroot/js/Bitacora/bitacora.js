(function () {
    // Lógica pura de "Bitácora" (SUPER_ADMIN): no toca el DOM para poder probarla con node:test.
    // Reglas y mensajes copiados de BitacoraService; entidades y acciones de EntidadBitacora y AccionBitacora.

    const MAXIMO_MOTIVO = 300;

    const ENTIDADES = Object.freeze([
        { valor: 'Solicitud', texto: 'Solicitud' }, { valor: 'Orden', texto: 'Orden' }, { valor: 'Usuario', texto: 'Usuario' },
        { valor: 'Herramienta', texto: 'Herramienta' }, { valor: 'Material', texto: 'Material' }, { valor: 'Compra', texto: 'Compra' },
        { valor: 'Catalogo', texto: 'Catálogo' }
    ]);
    const textoEntidad = valor => ENTIDADES.find(e => e.valor === valor)?.texto ?? valor;

    // Qué acción se anota en qué entidad (los préstamos de herramientas se anotan en la orden)
    const ACCIONES_POR_ENTIDAD = Object.freeze({
        Solicitud: ['Creada', 'Aprobada por el jefe de área', 'Aceptada', 'Rechazada', 'Cancelada'],
        Orden: ['Creada', 'Técnico asignado', 'Diagnóstico iniciado', 'Dictamen emitido', 'Reparación pausada', 'Reparación reanudada',
            'Trabajo finalizado', 'Autorización validada', 'Visto bueno dado', 'Orden autorizada', 'Autorización rechazada',
            'Autorización reabierta', 'Orden cancelada por rechazo', 'Orden cerrada', 'Orden cancelada', 'Cierre rechazado',
            'Herramienta solicitada', 'Herramienta prestada', 'Petición de herramienta rechazada', 'Herramienta devuelta',
            'Herramienta perdida', 'Herramienta cobrada'],
        Usuario: ['Usuario creado', 'Usuario actualizado', 'Usuario desactivado', 'Usuario reactivado', 'Contraseña restablecida',
            'Contraseña cambiada', 'Contraseña recuperada'],
        Herramienta: ['Herramienta creada', 'Herramienta actualizada', 'Piezas agregadas', 'Piezas dadas de baja'],
        Material: ['Material creado', 'Material actualizado', 'Entrada de material'],
        Compra: ['Compra registrada'],
        Catalogo: ['Catálogo: elemento creado', 'Catálogo: elemento cambiado', 'Catálogo: elemento eliminado']
    });
    // Sin entidad: todas, sin repetir y por orden alfabético
    const accionesDe = entidad => entidad
        ? ACCIONES_POR_ENTIDAD[entidad] ?? []
        : [...new Set(Object.values(ACCIONES_POR_ENTIDAD).flat())].sort((a, b) => a.localeCompare(b, 'es'));

    function validarFechas(desde, hasta) {
        return desde && hasta && desde > hasta ? 'La fecha inicial no puede ser posterior a la final.' : null;
    }
    function validarMotivo(motivo) {
        const texto = (motivo ?? '').trim();
        if (!texto) return 'Escribe el motivo de la purga.';
        if (texto.length > MAXIMO_MOTIVO) return `El motivo no puede pasar de ${MAXIMO_MOTIVO} caracteres.`;
        return null;
    }

    // Como ConsultarAsync: entidad, clave y acción exactas tras recortar; desde incluye el día; hasta, todo el día
    function filtrar(registros, { entidad = '', clave = '', accion = '', usuarioId = null, desde = '', hasta = '' } = {}) {
        const e = (entidad ?? '').trim(), c = (clave ?? '').trim(), a = (accion ?? '').trim();
        return registros.filter(r => {
            const dia = r.fecha.slice(0, 10);
            return (!e || r.entidad === e) && (!c || r.clave === c) && (!a || r.accion === a)
                && (usuarioId == null || r.usuarioId === usuarioId) && (!desde || dia >= desde) && (!hasta || dia <= hasta);
        });
    }

    // Como la API: página entre 1 y 100000; tamaño fuera de 1..100 usa 50; una página de más da la lista vacía
    function paginar(lista, pagina, tamano) {
        const p = Math.min(Math.max(Number.isInteger(pagina) ? pagina : 1, 1), 100000);
        const t = Number.isInteger(tamano) && tamano >= 1 && tamano <= 100 ? tamano : 50;
        return { pagina: p, tamanoPagina: t, total: lista.length, datos: lista.slice((p - 1) * t, p * t) };
    }

    function atajo(nombre, hoy) {
        if (nombre === 'hoy') return { desde: hoy, hasta: hoy };
        if (nombre === 'esteMes') return { desde: hoy.slice(0, 8) + '01', hasta: hoy };
        const [a, m, d] = hoy.split('-').map(Number);
        return { desde: new Date(Date.UTC(a, m - 1, d - 6)).toISOString().slice(0, 10), hasta: hoy };
    }

    // El procedimiento de la base borra lo anterior a "ahora menos 2 años" (DATEADD(YEAR, -2, SYSDATETIME()))
    function masAntiguosQue2Anios(registros, ahora) {
        const corte = new Date(ahora);
        const dia = corte.getDate();
        corte.setDate(1); // así el 29 de febrero no salta al 1 de marzo: DATEADD lo deja en el último día del mes
        corte.setFullYear(corte.getFullYear() - 2);
        corte.setDate(Math.min(dia, new Date(corte.getFullYear(), corte.getMonth() + 1, 0).getDate()));
        return registros.filter(r => new Date(r.fecha) < corte);
    }

    // CSV para Excel con las reglas de Inventario: BOM, CRLF, comillas y apóstrofo delante de lo que parece fórmula (OWASP)
    function celdaCsv(valor) {
        let texto = valor == null ? '' : String(valor);
        if (/^[=+\-@\t\r]/.test(texto)) texto = "'" + texto;
        return '"' + texto.replace(/"/g, '""') + '"';
    }
    const encabezadoCsv = texto => /[",\r\n]/.test(texto) ? '"' + texto.replace(/"/g, '""') + '"' : texto;
    function aCsv(columnas, filas) {
        return '﻿' + [columnas.map(encabezadoCsv).join(','), ...filas.map(f => f.map(celdaCsv).join(','))].join('\r\n');
    }

    const primeroVisible = (...candidatos) => candidatos.find(c => c?.isConnected && c.checkVisibility()) ?? null;
    const esClicSimple = evento => !(evento.detail > 1);

    const api = {
        ENTIDADES, ACCIONES_POR_ENTIDAD, accionesDe, validarFechas, validarMotivo, filtrar, paginar, atajo, masAntiguosQue2Anios, aCsv,
        textoEntidad, primeroVisible, esClicSimple, MAXIMO_MOTIVO
    };
    if (typeof window !== 'undefined') window.Bitacora = api;
    if (typeof module !== 'undefined') module.exports = api;
})();
