(function () {
    // Lógica pura de "Áreas y jefes" (SUPER_ADMIN): no toca el DOM para poder probarla con node:test.
    // Mensajes, orden y algoritmos (ciclos, niveles, jefes que quedarían fuera) copiados de AreaService de la API.

    const ROLES = { 1: 'Super administrador', 2: 'Técnico', 3: 'Jefe ejecutor', 4: 'Solicitante', 5: 'Jefe de área', 6: 'Jefe de oficina', 7: 'Subdirector administrativo', 8: 'Finanzas' };
    const ROL_JEFE_AREA = 5;
    const MAXIMO_NIVELES = 20;
    const MAXIMO_NOMBRE = 50;

    const textoRol = rolId => ROLES[rolId] ?? 'Sin rol';
    const porNombre = (a, b) => a.nombre.localeCompare(b.nombre, 'es');
    const nombreCompleto = u => u.nombre + ' ' + u.apellido;

    // id → id del área superior (null si es raíz). Un padre que no existe cuenta como null al recorrer
    const padresDe = areas => new Map(areas.map(a => [a.id, a.areaPadreId ?? null]));

    // Recorrido en profundidad, hermanos por nombre. Las huérfanas (padre inexistente) son raíces; si quedan áreas sin visitar
    // (un ciclo en los datos), se recorren como raíces también: nada se repite ni cuelga la pantalla
    function ordenarArbol(areas) {
        const ids = new Set(areas.map(a => a.id));
        const hijos = new Map();
        for (const a of areas) {
            const padre = a.areaPadreId != null && ids.has(a.areaPadreId) ? a.areaPadreId : null;
            if (!hijos.has(padre)) hijos.set(padre, []);
            hijos.get(padre).push(a);
        }
        for (const lista of hijos.values()) lista.sort(porNombre);

        const filas = [];
        const visitadas = new Set();
        function visitar(area, nivel, ruta) {
            if (visitadas.has(area.id)) return;
            visitadas.add(area.id);
            filas.push({ area, nivel, ruta });
            for (const hijo of hijos.get(area.id) ?? []) visitar(hijo, nivel + 1, [...ruta, area.nombre]);
        }
        for (const raiz of hijos.get(null) ?? []) visitar(raiz, 1, []);
        for (const resto of [...areas].sort(porNombre)) visitar(resto, 1, []);
        return filas;
    }

    // El área y todas sus subáreas (corta ciclos)
    function subarbol(areas, id) {
        const resultado = new Set([id]);
        let crecio = true;
        while (crecio) {
            crecio = false;
            for (const a of areas) {
                if (a.areaPadreId != null && resultado.has(a.areaPadreId) && !resultado.has(a.id)) {
                    resultado.add(a.id);
                    crecio = true;
                }
            }
        }
        return resultado;
    }

    // Quién aprueba las solicitudes del área: su jefe o, si no tiene, el del área superior más cercana que lo tenga
    // (AmbitoDeAreas.AreasQueDirigeAsync de la API: el jefe de un área dirige también sus subáreas). null si nadie
    function quienAprueba(areas, id) {
        const porId = new Map(areas.map(a => [a.id, a]));
        const visitadas = new Set();
        let actual = porId.get(id);
        while (actual && !visitadas.has(actual.id)) {
            visitadas.add(actual.id);
            if (actual.jefeId != null) return { area: actual, jefe: actual.jefe ?? null };
            actual = actual.areaPadreId != null ? porId.get(actual.areaPadreId) : null;
        }
        return null;
    }

    // Sin acentos ni mayúsculas: "computo" encuentra "Cómputo"
    const normalizar = texto => (texto ?? '').normalize('NFD').replace(/\p{Diacritic}/gu, '').toLowerCase();

    // soloSinQuienApruebe: áreas cuyas solicitudes nadie puede aprobar (ni ellas ni ninguna superior tienen jefe); lo primero
    // que un administrador querría corregir. Necesita la lista completa de áreas
    function filtrar(filas, texto, { soloSinQuienApruebe = false, areas = [] } = {}) {
        const buscado = normalizar(texto).trim();
        return filas
            .filter(f => !soloSinQuienApruebe || quienAprueba(areas, f.area.id) === null)
            .filter(f => !buscado || normalizar(f.area.nombre).includes(buscado) || normalizar(f.area.jefe).includes(buscado));
    }

    // Lo que se ofrece como "Área superior": todo menos el área que se edita y sus subáreas
    function opcionesDePadre(areas, idActual) {
        const fuera = idActual == null ? new Set() : subarbol(areas, idActual);
        return ordenarArbol(areas).filter(f => !fuera.has(f.area.id));
    }

    // true si "area" es "contenedor" o una de sus subáreas (EstaDentroDe de la API)
    function estaDentroDe(area, contenedor, padres) {
        const visitadas = new Set();
        while (area != null && !visitadas.has(area)) {
            visitadas.add(area);
            if (area === contenedor) return true;
            area = padres.get(area) ?? null;
        }
        return false;
    }

    // Niveles debajo del área (AlturaDelSubarbol de la API)
    function alturaDelSubarbol(area, padres) {
        const hijos = new Map();
        for (const [id, padre] of padres) {
            if (!hijos.has(padre)) hijos.set(padre, []);
            hijos.get(padre).push(id);
        }
        const visitadas = new Set([area]);
        const altura = nodo => {
            let maxima = 0;
            for (const hijo of hijos.get(nodo) ?? [])
                if (!visitadas.has(hijo)) {
                    visitadas.add(hijo);
                    maxima = Math.max(maxima, 1 + altura(hijo));
                }
            return maxima;
        };
        return altura(area);
    }

    const error = (campo, mensaje, status) => ({ campo, mensaje, status });

    // ValidarJefesTrasMoverAsync: al mover un área sus subáreas se van con ella; el jefe de un área que hoy la contiene no puede
    // quedar fuera del área que dirige
    function jefesTrasMover(movida, nuevoPadre, { areas, usuarios }) {
        if (movida == null) return null;
        const antes = padresDe(areas);
        if ((antes.get(movida) ?? null) === nuevoPadre) return null;
        const despues = new Map(antes);
        despues.set(movida, nuevoPadre);

        for (const a of areas.filter(x => x.jefeId != null)) {
            const jefe = usuarios.find(u => u.id === a.jefeId);
            const areaDelJefe = jefe?.areaId ?? null;
            if (estaDentroDe(areaDelJefe, a.id, antes) && !estaDentroDe(areaDelJefe, a.id, despues)) {
                const nombre = jefe ? nombreCompleto(jefe) : a.jefe;
                return error(null, `Con este cambio ${nombre} dejaría de pertenecer a «${a.nombre}», de la que es jefe. ` +
                    'Cambia o quita primero al jefe de esa área.', 409);
            }
        }
        return null;
    }

    // ValidarAsync de la API, en su orden. idActual = null al crear
    function validar(datos, { areas, edificios, usuarios, idActual = null }) {
        const nombre = (datos.nombre ?? '').trim();
        if (!nombre) return error('nombre', 'Escribe el nombre del área.', 400);
        if (nombre.length > MAXIMO_NOMBRE) return error('nombre', `El nombre no puede pasar de ${MAXIMO_NOMBRE} caracteres.`, 400);
        if (datos.edificioId != null && !edificios.some(e => e.id === datos.edificioId))
            return error('edificioId', 'El edificio elegido no existe.', 400);

        const padreId = datos.areaPadreId ?? null;
        if (padreId == null) return jefesTrasMover(idActual, null, { areas, usuarios });

        const padres = padresDe(areas);
        if (!padres.has(padreId)) return error('areaPadreId', 'El área superior no existe.', 400);
        // Si el área superior no cambia no hay nada que revalidar del árbol
        if (idActual != null && (padres.get(idActual) ?? null) === padreId) return null;

        const visitadas = new Set();
        let actual = padreId;
        while (actual != null) {
            if (actual === idActual || visitadas.has(actual))
                return error('areaPadreId', 'Un área no puede quedar dentro de ella misma ni de sus subáreas.', 409);
            visitadas.add(actual);
            actual = padres.get(actual) ?? null;
        }

        const altura = idActual != null ? alturaDelSubarbol(idActual, padres) : 0;
        if (visitadas.size + 1 + altura > MAXIMO_NIVELES)
            return error('areaPadreId', `La jerarquía no puede tener más de ${MAXIMO_NIVELES} niveles.`, 409);

        return jefesTrasMover(idActual, padreId, { areas, usuarios });
    }

    // Quiénes pueden ser jefes: personas activas del área o de sus subáreas, por apellido y nombre
    function candidatos(areaId, { areas, usuarios }) {
        const dentro = subarbol(areas, areaId);
        return usuarios
            .filter(u => u.activo && u.areaId != null && dentro.has(u.areaId))
            .sort((a, b) => a.apellido.localeCompare(b.apellido, 'es') || a.nombre.localeCompare(b.nombre, 'es'));
    }

    // AsignarJefeAsync de la API: null quita al jefe
    function validarJefe(areaId, jefeId, { areas, usuarios }) {
        if (jefeId == null) return null;
        const usuario = usuarios.find(u => u.id === jefeId);
        if (!usuario) return { mensaje: 'El usuario elegido no existe.', status: 400 };
        if (!usuario.activo) return { mensaje: 'El usuario elegido está inactivo.', status: 400 };
        if (!estaDentroDe(usuario.areaId ?? null, areaId, padresDe(areas)))
            return { mensaje: 'El jefe debe pertenecer al área o a una de sus subáreas.', status: 409 };
        return null;
    }

    const textoResumen = (visibles, total) => visibles + ' de ' + total + ' áreas';

    // Copiados de catalogos.js: la pantalla no carga scripts de otra pantalla
    const primeroVisible = (...candidatosFoco) => candidatosFoco.find(c => c?.isConnected && c.checkVisibility()) ?? null;
    const esClicSimple = evento => !(evento.detail > 1);

    const api = {
        textoRol, ROL_JEFE_AREA, MAXIMO_NIVELES, ordenarArbol, subarbol, filtrar, opcionesDePadre, validar, candidatos, validarJefe,
        nombreCompleto, quienAprueba, textoResumen, primeroVisible, esClicSimple
    };
    if (typeof window !== 'undefined') window.Areas = api;
    if (typeof module !== 'undefined') module.exports = api;
})();
