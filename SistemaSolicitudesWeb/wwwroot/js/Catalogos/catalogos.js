(function () {
    // Lógica pura de "Catálogos" (SUPER_ADMIN): no toca el DOM para poder probarla con node:test.
    // Límites, mensajes y orden de las revisiones copiados de CatalogoAdminService de la API.

    // En el orden de las pestañas. clave = la de la ruta api/CatalogosAdmin/{clave}
    const CATALOGOS = Object.freeze([
        { clave: 'edificios', titulo: 'Edificios', singular: 'edificio', maximoNombre: 50, tieneActivo: false, tieneUbicacion: true, tieneEdificio: false },
        { clave: 'lugares', titulo: 'Lugares', singular: 'lugar', maximoNombre: 100, tieneActivo: true, tieneUbicacion: false, tieneEdificio: true },
        { clave: 'tipos-servicio', titulo: 'Tipos de servicio', singular: 'tipo de servicio', maximoNombre: 50, tieneActivo: true, tieneUbicacion: false, tieneEdificio: false },
        { clave: 'categorias', titulo: 'Categorías', singular: 'categoría', maximoNombre: 50, tieneActivo: true, tieneUbicacion: false, tieneEdificio: false },
        { clave: 'condiciones', titulo: 'Condiciones de herramienta', singular: 'condición', maximoNombre: 20, tieneActivo: false, tieneUbicacion: false, tieneEdificio: false },
        { clave: 'estados', titulo: 'Estados de herramienta', singular: 'estado', maximoNombre: 20, tieneActivo: false, tieneUbicacion: false, tieneEdificio: false }
    ].map(Object.freeze));

    const MAXIMO_UBICACION = 100;
    const ACTIVA = 'Activa'; // Herramienta.EstadoActiva: el estado que deja prestar una herramienta

    const definicion = clave => CATALOGOS.find(c => c.clave === clave) ?? null;

    const esActiva = nombre => (nombre ?? '').trim().toLowerCase() === ACTIVA.toLowerCase();

    function filtrar(items, { texto = '', edificioId = null } = {}) {
        const buscado = texto.trim().toLowerCase();
        return items
            .filter(i => edificioId == null || i.edificioId === edificioId)
            .filter(i => !buscado || i.nombre.toLowerCase().includes(buscado));
    }

    const error = (campo, mensaje, status = 400) => ({ campo, mensaje, status });

    // El orden de ValidarAsync (nombre, largo, ubicación, descripción, edificio del lugar, repetido) y luego las reglas de
    // ActualizarAsync (renombrar Activa, lugar en uso que cambia de edificio). Devuelve el primer problema o null
    function validar(clave, datos, { items, edificios, idActual = null }) {
        const def = definicion(clave);
        const nombre = (datos.nombre ?? '').trim();
        if (!nombre) return error('nombre', 'Escribe el nombre.');
        if (nombre.length > def.maximoNombre) return error('nombre', `El nombre no puede pasar de ${def.maximoNombre} caracteres.`);
        if ((datos.ubicacion ?? '').trim().length > MAXIMO_UBICACION)
            return error('ubicacion', `La ubicación no puede pasar de ${MAXIMO_UBICACION} caracteres.`);
        if ((datos.descripcion ?? '').trim().length > MAXIMO_UBICACION)
            return error('descripcion', `La descripción no puede pasar de ${MAXIMO_UBICACION} caracteres.`);

        const actual = idActual == null ? null : items.find(i => i.id === idActual) ?? null;

        // Un lugar vive en un edificio: al crear hay que decir cuál; al editar, sin él se queda el actual
        let edificioDelLugar = null;
        if (def.tieneEdificio) {
            if (datos.edificioId != null) {
                if (!edificios.some(e => e.id === datos.edificioId)) return error('edificioId', 'El edificio seleccionado no existe.');
                edificioDelLugar = datos.edificioId;
            } else if (idActual == null) {
                return error('edificioId', 'Selecciona el edificio del lugar.');
            } else {
                edificioDelLugar = actual?.edificioId ?? null;
            }
        }

        const buscado = nombre.toLowerCase();
        const repetido = items.some(i => i.id !== idActual && i.nombre.toLowerCase() === buscado
            && (!def.tieneEdificio || i.edificioId === edificioDelLugar));
        if (repetido) return error('nombre', 'Ya existe un elemento con ese nombre.', 409);

        if (actual) {
            if (clave === 'estados' && esActiva(actual.nombre) && actual.nombre !== nombre)
                return error('nombre', `El estado "${ACTIVA}" no se puede renombrar: los préstamos dependen de él.`, 409);
            if (def.tieneEdificio && datos.edificioId != null && datos.edificioId !== actual.edificioId && actual.enUso > 0)
                return error('edificioId',
                    `Lo usan ${actual.enUso} solicitud(es): no puede cambiar de edificio. Desactívalo y crea uno nuevo en el otro edificio.`, 409);
        }
        return null;
    }

    function motivoParaNoEliminar(clave, item) {
        if (clave === 'estados' && esActiva(item.nombre)) return `El estado "${ACTIVA}" no se puede eliminar: los préstamos dependen de él.`;
        if (item.enUso > 0) {
            if (definicion(clave).tieneActivo) return `Lo usan ${item.enUso} registro(s). Desactívalo en lugar de eliminarlo.`;
            if (clave === 'edificios') return `Lo usan ${item.enUso} registro(s) entre áreas, solicitudes y lugares. Cámbialos o elimínalos antes de eliminarlo.`;
            return `Lo usan ${item.enUso} registro(s). Cámbialos antes de eliminarlo.`;
        }
        return null;
    }

    // Qué ofrece cada fila. protegido: el estado Activa, que nunca se elimina aunque nadie lo use
    function acciones(clave, item) {
        const def = definicion(clave);
        return {
            editar: true,
            alternar: def.tieneActivo ? (item.activo ? 'Desactivar' : 'Activar') : null,
            eliminar: motivoParaNoEliminar(clave, item) === null,
            enUso: item.enUso,
            protegido: clave === 'estados' && esActiva(item.nombre)
        };
    }

    // Copiados de usuarios.js: la pantalla no carga scripts de otra pantalla
    const primeroVisible = (...candidatos) => candidatos.find(c => c?.isConnected && c.checkVisibility()) ?? null;
    const esClicSimple = evento => !(evento.detail > 1);

    // "4 de 10 lugares": el lector de pantalla anuncia el resumen solo, sin la tabla a la vista
    const textoResumen = (visibles, total, titulo) => visibles + ' de ' + total + ' ' + titulo.toLowerCase();

    const api = { CATALOGOS, definicion, esActiva, filtrar, validar, motivoParaNoEliminar, acciones, primeroVisible, esClicSimple, textoResumen };
    if (typeof window !== 'undefined') window.Catalogos = api;
    if (typeof module !== 'undefined') module.exports = api;
})();
