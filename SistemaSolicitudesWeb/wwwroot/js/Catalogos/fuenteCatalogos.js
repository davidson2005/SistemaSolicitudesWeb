(function () {
    // Fuente de datos de ejemplo de "Catálogos" mientras la vista no está conectada (decisión de David, 2026-12-10).
    // Misma forma que el cliente de la API: métodos async que devuelven CatalogoItemDto (camelCase) o lanzan un Error con .status
    // (400 con .campo, 404, 409) y el mensaje de la API. Para conectar, se reemplaza por llamadas a /Proxy/CatalogosAdmin/... en cada
    // lugar marcado con "CONECTAR:" (grep "CONECTAR:"). Recargar la página o salir de la pantalla vuelve al ejemplo.
    // Al conectar: (1) la API responde solo { mensaje }, sin .campo: el cliente real debe deducir el campo del mensaje o dejar que la
    // pantalla lo muestre en el aviso general del modal; (2) poner un tiempo límite a cada petición (AbortSignal.timeout, como en
    // "Cancelar solicitud"), porque la confirmación de eliminar no se cierra mientras espera.
    const C = typeof module !== 'undefined' ? require('./catalogos.js') : window.Catalogos;

    // enUso: registros que lo usan y que esta vista no tiene (solicitudes, órdenes, herramientas, áreas...). En los edificios NO
    // incluye sus lugares: esos se cuentan en vivo, como hace la API, para que agregar o eliminar un lugar se note
    const EJEMPLO = {
        edificios: [
            { id: 1, nombre: 'Edificio A', ubicacion: 'Junto a la entrada principal', descripcion: 'Dirección y aulas', enUso: 6 },
            { id: 2, nombre: 'Edificio B', ubicacion: 'Frente a la cancha', descripcion: 'Laboratorios de cómputo', enUso: 9 },
            { id: 3, nombre: 'Edificio C', ubicacion: null, descripcion: 'Talleres', enUso: 2 },
            { id: 4, nombre: 'Gimnasio', ubicacion: 'Al fondo del campus', descripcion: null, enUso: 0 }
        ],
        lugares: [
            { id: 1, nombre: 'Aula 1', edificioId: 1, activo: true, enUso: 3 },
            { id: 2, nombre: 'Aula 2', edificioId: 1, activo: true, enUso: 0 },
            { id: 3, nombre: 'Dirección', edificioId: 1, activo: true, enUso: 1 },
            { id: 4, nombre: 'Laboratorio de Redes', edificioId: 2, activo: true, enUso: 5 },
            { id: 5, nombre: 'Centro de Cómputo', edificioId: 2, activo: true, enUso: 2 },
            { id: 6, nombre: 'Aula 1', edificioId: 2, activo: true, enUso: 0 },
            { id: 7, nombre: 'Taller de Electrónica', edificioId: 3, activo: true, enUso: 2 },
            { id: 8, nombre: 'Bodega', edificioId: 3, activo: false, enUso: 0 },
            { id: 9, nombre: 'Cancha', edificioId: 4, activo: true, enUso: 0 },
            { id: 10, nombre: 'Vestidores', edificioId: 4, activo: false, enUso: 1 }
        ],
        'tipos-servicio': [
            { id: 1, nombre: 'Electricidad', activo: true, enUso: 7 },
            { id: 2, nombre: 'Plomería', activo: true, enUso: 3 },
            { id: 3, nombre: 'Aire acondicionado', activo: true, enUso: 5 },
            { id: 4, nombre: 'Carpintería', activo: true, enUso: 0 },
            { id: 5, nombre: 'Pintura', activo: false, enUso: 1 },
            { id: 6, nombre: 'Herrería', activo: true, enUso: 0 }
        ],
        categorias: [
            { id: 1, nombre: 'Eléctrico', activo: true, enUso: 8 },
            { id: 2, nombre: 'Plomería', activo: true, enUso: 4 },
            { id: 3, nombre: 'Herramienta manual', activo: true, enUso: 6 },
            { id: 4, nombre: 'Limpieza', activo: false, enUso: 0 },
            { id: 5, nombre: 'Pintura', activo: true, enUso: 2 }
        ],
        condiciones: [
            { id: 1, nombre: 'Nueva', enUso: 3 },
            { id: 2, nombre: 'Buena', enUso: 7 },
            { id: 3, nombre: 'Regular', enUso: 2 },
            { id: 4, nombre: 'Para reparar', enUso: 0 }
        ],
        estados: [
            { id: 1, nombre: 'Activa', enUso: 10 },
            { id: 2, nombre: 'En reparación', enUso: 1 },
            { id: 3, nombre: 'Dada de baja', enUso: 1 },
            { id: 4, nombre: 'Extraviada', enUso: 0 }
        ]
    };

    function fallo(status, mensaje, campo) {
        const error = new Error(mensaje);
        error.status = status;
        if (campo) error.campo = campo;
        return error;
    }

    const NO_CATALOGO = 'El catálogo debe ser edificios, lugares, tipos-servicio, categorias, condiciones o estados.';
    const textoOpcional = texto => (texto ?? '').trim() || null;
    const porNombre = (a, b) => a.nombre.localeCompare(b.nombre, 'es');

    function crear() {
        const datos = structuredClone(EJEMPLO);

        function definicionDe(clave) {
            const def = C.definicion(clave);
            if (!def) throw fallo(404, NO_CATALOGO);
            return def;
        }

        // CatalogoItemDto con los campos que tiene cada catálogo (los demás en null, como la API)
        function dto(def, item) {
            const edificio = def.tieneEdificio ? datos.edificios.find(e => e.id === item.edificioId) : null;
            const lugares = def.clave === 'edificios' ? datos.lugares.filter(l => l.edificioId === item.id).length : 0;
            return {
                id: item.id,
                nombre: item.nombre,
                activo: def.tieneActivo ? item.activo : null,
                ubicacion: def.tieneUbicacion ? item.ubicacion : null,
                descripcion: def.tieneUbicacion ? item.descripcion : null,
                edificioId: def.tieneEdificio ? item.edificioId : null,
                edificio: edificio?.nombre ?? null,
                enUso: item.enUso + lugares
            };
        }

        function lista(def) {
            const items = datos[def.clave].map(i => dto(def, i));
            return def.tieneEdificio
                ? items.sort((a, b) => a.edificio.localeCompare(b.edificio, 'es') || porNombre(a, b))
                : items.sort(porNombre);
        }

        function revisar(def, entrada, idActual) {
            const error = C.validar(def.clave, entrada, { items: lista(def), edificios: datos.edificios, idActual });
            if (error) throw fallo(error.status, error.mensaje, error.campo);
        }

        function aplicar(def, item, entrada) {
            item.nombre = entrada.nombre.trim();
            if (def.tieneUbicacion) {
                item.ubicacion = textoOpcional(entrada.ubicacion);
                item.descripcion = textoOpcional(entrada.descripcion);
            }
            if (def.tieneEdificio && entrada.edificioId != null) item.edificioId = entrada.edificioId;
            if (def.tieneActivo && entrada.activo != null) item.activo = entrada.activo;
        }

        return {
            // CONECTAR: GET api/CatalogosAdmin/{catalogo}
            async listar(clave) {
                return lista(definicionDe(clave));
            },

            // CONECTAR: POST api/CatalogosAdmin/{catalogo} { nombre, activo, ubicacion, descripcion, edificioId }
            async crear(clave, entrada) {
                const def = definicionDe(clave);
                revisar(def, entrada, null);
                const id = Math.max(0, ...datos[def.clave].map(i => i.id)) + 1;
                const item = { id, enUso: 0 };
                if (def.tieneActivo) item.activo = entrada.activo ?? true;
                aplicar(def, item, entrada);
                datos[def.clave].push(item);
                return dto(def, item);
            },

            // CONECTAR: PUT api/CatalogosAdmin/{catalogo}/{id} (como la API: primero valida los datos y después busca el elemento)
            async actualizar(clave, id, entrada) {
                const def = definicionDe(clave);
                revisar(def, entrada, id);
                const item = datos[def.clave].find(i => i.id === id);
                if (!item) throw fallo(404, `No existe el elemento ${id}.`);
                aplicar(def, item, entrada);
                return dto(def, item);
            },

            // CONECTAR: DELETE api/CatalogosAdmin/{catalogo}/{id}
            async eliminar(clave, id) {
                const def = definicionDe(clave);
                const item = datos[def.clave].find(i => i.id === id);
                if (!item) throw fallo(404, `No existe el elemento ${id}.`);
                const motivo = C.motivoParaNoEliminar(def.clave, dto(def, item));
                if (motivo) throw fallo(409, motivo);
                datos[def.clave] = datos[def.clave].filter(i => i.id !== id);
                return undefined;
            }
        };
    }

    const api = { crear, EJEMPLO };
    if (typeof window !== 'undefined') window.FuenteCatalogos = api;
    if (typeof module !== 'undefined') module.exports = api;
})();
