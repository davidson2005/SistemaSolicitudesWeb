(function () {
    // Fuente de datos de ejemplo de "Áreas y jefes" mientras la vista no está conectada (decisión de David, 2026-12-10).
    // Misma forma que el cliente de la API: métodos async que devuelven AreaDto (camelCase) o lanzan un Error con .status (400, 404,
    // 409) y el mensaje de la API. Para conectar, se reemplaza por llamadas a /Proxy/... en cada lugar marcado con "CONECTAR:"
    // (grep "CONECTAR:"). Al conectar: la API responde solo { mensaje }, sin .campo (la pantalla lo muestra en el aviso del modal), y
    // conviene un tiempo límite por petición (AbortSignal.timeout). Recargar la página o salir de la pantalla vuelve al ejemplo.
    const A = typeof module !== 'undefined' ? require('./areas.js') : window.Areas;

    // Mismos edificios y personas que los ejemplos de Catálogos y Usuarios. jefeId siempre de su área o de una subárea
    const EJEMPLO = {
        edificios: [
            { id: 1, nombre: 'Edificio A' },
            { id: 2, nombre: 'Edificio B' },
            { id: 3, nombre: 'Edificio C' },
            { id: 4, nombre: 'Gimnasio' }
        ],
        areas: [
            { id: 1, nombre: 'Dirección General', edificioId: 1, areaPadreId: null, jefeId: 1 },
            { id: 2, nombre: 'Subdirección Administrativa', edificioId: 1, areaPadreId: 1, jefeId: 11 },
            { id: 3, nombre: 'Recursos Financieros', edificioId: 1, areaPadreId: 2, jefeId: 12 },
            { id: 4, nombre: 'Departamento de Sistemas', edificioId: 2, areaPadreId: 1, jefeId: 10 },
            { id: 5, nombre: 'Laboratorio de Redes', edificioId: 2, areaPadreId: 4, jefeId: null },
            { id: 6, nombre: 'Centro de Cómputo Principal', edificioId: 2, areaPadreId: 4, jefeId: null },
            { id: 7, nombre: 'Mantenimiento', edificioId: 3, areaPadreId: null, jefeId: 8 },
            { id: 8, nombre: 'Oficina de Electricidad', edificioId: 3, areaPadreId: 7, jefeId: null },
            { id: 9, nombre: 'Taller de Electrónica', edificioId: null, areaPadreId: 7, jefeId: null },
            // Área principal sin jefe: nadie aprueba sus solicitudes (lo muestra el atajo "Sin quien apruebe")
            { id: 10, nombre: 'Biblioteca', edificioId: 4, areaPadreId: null, jefeId: null }
        ],
        // Personas ficticias. Hugo (jefe de oficina) dirige Mantenimiento trabajando en una subárea: sirve para ver el 409 al mover
        usuarios: [
            { id: 1, nombre: 'Mariana', apellido: 'Ortiz Can', rolId: 1, areaId: 1, activo: true },
            { id: 2, nombre: 'Roberto', apellido: 'Sosa Pech', rolId: 1, areaId: 1, activo: true },
            { id: 3, nombre: 'Carlos', apellido: 'Vega Ruiz', rolId: 2, areaId: 8, activo: true },
            { id: 4, nombre: 'Ana', apellido: 'Álvarez Chi', rolId: 2, areaId: 8, activo: true },
            { id: 5, nombre: 'Jesús', apellido: 'Pineda May', rolId: 2, areaId: 8, activo: false },
            { id: 6, nombre: 'Luis', apellido: 'Ek Tun', rolId: 2, areaId: 9, activo: true },
            { id: 7, nombre: 'Marta', apellido: 'Olvera Cruz', rolId: 3, areaId: 7, activo: true },
            { id: 8, nombre: 'Hugo', apellido: 'Rangel Poot', rolId: 6, areaId: 8, activo: true },
            { id: 9, nombre: 'Laura', apellido: 'Méndez Kú', rolId: 4, areaId: 5, activo: true },
            { id: 10, nombre: 'Ricardo', apellido: 'Salas Uc', rolId: 5, areaId: 4, activo: true },
            { id: 11, nombre: 'Enrique', apellido: 'Cano Dzib', rolId: 7, areaId: 2, activo: true },
            { id: 12, nombre: 'Sofía', apellido: 'Herrera Canul', rolId: 8, areaId: 3, activo: true },
            { id: 13, nombre: 'Pedro', apellido: 'Chan Pool', rolId: 4, areaId: 6, activo: true },
            { id: 14, nombre: 'Rosa', apellido: 'Uc Canché', rolId: 4, areaId: 5, activo: true }
        ]
    };

    function fallo(status, mensaje, campo) {
        const error = new Error(mensaje);
        error.status = status;
        if (campo) error.campo = campo;
        return error;
    }

    function crear() {
        const datos = structuredClone(EJEMPLO);

        // AreaDto: jefe en texto y personas = activos que pertenecen directamente al área
        function dto(area) {
            const jefe = datos.usuarios.find(u => u.id === area.jefeId);
            return {
                id: area.id,
                nombre: area.nombre,
                edificioId: area.edificioId,
                edificio: datos.edificios.find(e => e.id === area.edificioId)?.nombre ?? null,
                areaPadreId: area.areaPadreId,
                jefeId: area.jefeId,
                jefe: jefe ? A.nombreCompleto(jefe) : null,
                personas: datos.usuarios.filter(u => u.activo && u.areaId === area.id).length
            };
        }

        const lista = () => datos.areas.map(dto).sort((a, b) => a.nombre.localeCompare(b.nombre, 'es'));

        function revisar(entrada, idActual) {
            const error = A.validar(entrada, { areas: lista(), edificios: datos.edificios, usuarios: datos.usuarios, idActual });
            if (error) throw fallo(error.status, error.mensaje, error.campo);
        }

        function buscar(id) {
            const area = datos.areas.find(a => a.id === id);
            if (!area) throw fallo(404, `No existe el área ${id}.`);
            return area;
        }

        return {
            // CONECTAR: GET api/Areas
            async listar() { return lista(); },

            // CONECTAR: GET api/CatalogosAdmin/edificios (SUPER_ADMIN; trae id y nombre de cada edificio)
            async edificios() { return structuredClone(datos.edificios); },

            // CONECTAR: GET api/Usuarios (para los candidatos a jefe: id, nombre, apellido, rolId, areaId, activo)
            async usuarios() { return structuredClone(datos.usuarios); },

            // CONECTAR: POST api/Areas { nombre, edificioId, areaPadreId }
            async crear(entrada) {
                revisar(entrada, null);
                const area = {
                    id: Math.max(0, ...datos.areas.map(a => a.id)) + 1,
                    nombre: entrada.nombre.trim(),
                    edificioId: entrada.edificioId ?? null,
                    areaPadreId: entrada.areaPadreId ?? null,
                    jefeId: null
                };
                datos.areas.push(area);
                return dto(area);
            },

            // CONECTAR: PUT api/Areas/{id} { nombre, edificioId, areaPadreId } (como la API: primero busca el área, luego valida)
            async actualizar(id, entrada) {
                const area = buscar(id);
                revisar(entrada, id);
                area.nombre = entrada.nombre.trim();
                area.edificioId = entrada.edificioId ?? null;
                area.areaPadreId = entrada.areaPadreId ?? null;
                return dto(area);
            },

            // CONECTAR: PUT api/Areas/{id}/Jefe { jefeId } (null quita al jefe)
            async asignarJefe(id, jefeId) {
                const area = buscar(id);
                const error = A.validarJefe(id, jefeId, { areas: lista(), usuarios: datos.usuarios });
                if (error) throw fallo(error.status, error.mensaje);
                area.jefeId = jefeId ?? null;
                return dto(area);
            }
        };
    }

    const api = { crear, EJEMPLO };
    if (typeof window !== 'undefined') window.FuenteAreas = api;
    if (typeof module !== 'undefined') module.exports = api;
})();
