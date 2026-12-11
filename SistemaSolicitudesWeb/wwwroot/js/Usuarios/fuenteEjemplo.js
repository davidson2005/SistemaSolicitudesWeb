(function () {
    // Fuente de datos de ejemplo de "Usuarios" mientras la vista no está conectada (decisión de David, 2026-12-10).
    // Tiene la MISMA forma que tendrá el cliente de la API: métodos async que devuelven UsuarioDto (camelCase, fechas ISO) o lanzan
    // un Error con .status (400 con .campo, 404, 409) y el mensaje de la API. Para conectar, se reemplaza este archivo por uno que
    // llame a /Proxy/... en cada lugar marcado con "CONECTAR:" (se buscan con grep "CONECTAR:"). Recargar la página vuelve al ejemplo.
    const U = typeof module !== 'undefined' ? require('./usuarios.js') : window.Usuarios;

    const AREAS = [
        { id: 1, nombre: 'Dirección General' },
        { id: 2, nombre: 'Laboratorio de Redes' },
        { id: 3, nombre: 'Centro de Cómputo Principal' },
        { id: 4, nombre: 'Taller de Electrónica' },
        { id: 5, nombre: 'Mantenimiento' },
        { id: 6, nombre: 'Recursos Financieros' }
    ];

    // [id, nombre, apellido, usuario del correo, rolId, areaId, activo, fecha de alta]. Personas ficticias
    const FILAS = [
        [1, 'Mariana', 'Ortiz Can', 'mariana.ortiz', 1, 1, true, '2026-01-12'],
        [2, 'Roberto', 'Sosa Pech', 'roberto.sosa', 1, 1, true, '2026-02-03'],
        [3, 'Carlos', 'Vega Ruiz', 'carlos.vega', 2, 5, true, '2026-02-17'],
        [4, 'Ana', 'Álvarez Chi', 'ana.alvarez', 2, 5, true, '2026-03-02'],
        [5, 'Jesús', 'Pineda May', 'jesus.pineda', 2, 5, false, '2026-03-09'],
        [6, 'Luis', 'Ek Tun', 'luis.ek', 2, 5, true, '2026-04-21'],
        [7, 'Marta', 'Olvera Cruz', 'marta.olvera', 3, 5, true, '2026-01-20'],
        [8, 'Hugo', 'Rangel Poot', 'hugo.rangel', 6, 5, true, '2026-01-27'],
        [9, 'Laura', 'Méndez Kú', 'laura.mendez', 4, 2, true, '2026-05-06'],
        [10, 'Ricardo', 'Salas Uc', 'ricardo.salas', 5, 2, true, '2026-05-06'],
        [11, 'Enrique', 'Cano Dzib', 'enrique.cano', 7, 1, true, '2026-06-15'],
        [12, 'Sofía', 'Herrera Canul', 'sofia.herrera', 8, 6, true, '2026-06-15']
    ];

    const areaDe = (areas, areaId) => areas.find(a => a.id === areaId)?.nombre ?? null;

    // UsuarioDto: nunca lleva la contraseña. `rol` es la clave (RolNombre), como la manda la API; el texto lo pone la pantalla
    const dto = (id, nombre, apellido, correo, rolId, areaId, activo, fechaCreacion, areas) => ({
        id, nombre, apellido, correo, activo, fechaCreacion, rolId, rol: U.claveRol(rolId), areaId, area: areaDe(areas, areaId)
    });

    const EJEMPLO = {
        miId: 1, // el administrador de ejemplo que "inició sesión"
        areas: AREAS,
        usuarios: FILAS.map(([id, nombre, apellido, usuario, rolId, areaId, activo, fecha]) =>
            dto(id, nombre, apellido, usuario + '@itcampeche.edu.mx', rolId, areaId, activo, fecha + 'T09:00:00', AREAS))
    };

    function fallo(status, mensaje, campo) {
        const error = new Error(mensaje);
        error.status = status;
        if (campo) error.campo = campo;
        return error;
    }

    function crear() {
        const datos = structuredClone(EJEMPLO);
        const copia = valor => structuredClone(valor);

        function buscar(id) {
            const usuario = datos.usuarios.find(u => u.id === id);
            if (!usuario) throw fallo(404, `No existe el usuario ${id}.`);
            return usuario;
        }

        function revisarDatos(entrada, { idActual, conContrasena }) {
            // El área se revisa dentro de validarUsuario, en su lugar: después del rol y antes del correo repetido (orden de la API)
            const error = U.validarUsuario(entrada, { lista: datos.usuarios, idActual, conContrasena, areas: datos.areas });
            if (error) throw fallo(error.mensaje === 'Ya existe un usuario con ese correo.' ? 409 : 400, error.mensaje, error.campo);
        }

        function aplicar(usuario, entrada) {
            Object.assign(usuario, {
                nombre: entrada.nombre.trim(),
                apellido: entrada.apellido.trim(),
                correo: entrada.correo.trim(),
                rolId: entrada.rolId,
                rol: U.claveRol(entrada.rolId),
                areaId: entrada.areaId ?? null,
                area: areaDe(datos.areas, entrada.areaId ?? null)
            });
        }

        return {
            miId: datos.miId,

            // CONECTAR: GET api/Usuarios (todos: la vista filtra en el cliente; la API también acepta ?texto=&activo=&rolId=)
            async listar() { return copia(datos.usuarios); },

            // CONECTAR: GET api/Catalogos/Areas
            async areas() { return copia(datos.areas); },

            // CONECTAR: POST api/Usuarios { nombre, apellido, correo, contrasena, rolId, areaId }
            async crear(entrada) {
                revisarDatos(entrada, { idActual: null, conContrasena: true });
                const id = Math.max(0, ...datos.usuarios.map(u => u.id)) + 1;
                const usuario = dto(id, '', '', '', entrada.rolId, null, true, new Date().toISOString(), datos.areas);
                aplicar(usuario, entrada);
                datos.usuarios.push(usuario);
                return copia(usuario);
            },

            // CONECTAR: PUT api/Usuarios/{id} { nombre, apellido, correo, rolId, areaId }
            async actualizar(id, entrada) {
                const usuario = buscar(id);
                revisarDatos(entrada, { idActual: id, conContrasena: false });
                const motivo = U.motivoParaNoCambiarRol(usuario, entrada.rolId, { lista: datos.usuarios });
                if (motivo) throw fallo(409, motivo);
                aplicar(usuario, entrada);
                return copia(usuario);
            },

            // CONECTAR: PUT api/Usuarios/{id}/Desactivacion { motivo }
            async desactivar(id, motivoBaja) {
                const errorMotivo = U.validarMotivo(motivoBaja);
                if (errorMotivo) throw fallo(400, errorMotivo, 'motivo');
                const usuario = buscar(id);
                const motivo = U.motivoParaNoDarDeBaja(usuario, { lista: datos.usuarios, miId: datos.miId });
                if (motivo) throw fallo(409, motivo);
                usuario.activo = false;
                return copia(usuario);
            },

            // CONECTAR: PUT api/Usuarios/{id}/Reactivacion
            async reactivar(id) {
                const usuario = buscar(id);
                if (usuario.activo) throw fallo(409, 'El usuario ya está activo.');
                usuario.activo = true;
                return copia(usuario);
            },

            // CONECTAR: PUT api/Usuarios/{id}/Contrasena → { contrasenaTemporal } (se muestra una sola vez)
            async restablecer(id) {
                buscar(id);
                return { contrasenaTemporal: U.generarContrasena() };
            }
        };
    }

    const api = { crear, EJEMPLO };
    if (typeof window !== 'undefined') window.FuenteUsuarios = api;
    if (typeof module !== 'undefined') module.exports = api;
})();
