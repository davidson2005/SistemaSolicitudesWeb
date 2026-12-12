(function () {
    // Lógica pura de "Usuarios" (SUPER_ADMIN): no toca el DOM para poder probarla con node:test.
    // Los límites, los mensajes y el orden de las revisiones copian a UsuarioService de la API: al conectar, la vista y la API dicen lo mismo.

    // Ids fijos de la semilla de la base (RolConfiguracion); el texto es el de Roles.NombreLegible de la Web
    const ROLES = Object.freeze([
        { id: 1, clave: 'SUPER_ADMIN', texto: 'Super administrador' },
        { id: 2, clave: 'TECNICO', texto: 'Técnico' },
        { id: 3, clave: 'JEFE_EJECUTOR', texto: 'Jefe ejecutor' },
        { id: 4, clave: 'SOLICITANTE', texto: 'Solicitante' },
        { id: 5, clave: 'JEFE_AREA_SOLICITANTE', texto: 'Jefe de área' },
        { id: 6, clave: 'JEFE_OFICINA', texto: 'Jefe de oficina' },
        { id: 7, clave: 'SUBDIR_ADMIN', texto: 'Subdirector administrativo' },
        { id: 8, clave: 'FINANZAS', texto: 'Finanzas' }
    ]);
    const ROL_ADMIN = 1;

    const MAXIMO_NOMBRE = 25;
    const MAXIMO_APELLIDO = 50;
    const MAXIMO_CORREO = 50;
    const MINIMO_CONTRASENA = 8;
    const MAXIMO_CONTRASENA = 256;
    const MAXIMO_MOTIVO = 300;
    const ULTIMO_ADMIN = 'Es el único administrador activo. Crea otro antes de quitarle el acceso.';

    const textoRol = rolId => ROLES.find(r => r.id === rolId)?.texto ?? 'Sin rol';

    const nombreCompleto = usuario => usuario.nombre + ' ' + usuario.apellido;

    // Lo que muestra la lista: no modifica `lista`; ordena por apellido y luego por nombre, como se lee en español
    function filtrar(lista, { texto = '', rolId = null, estado = 'activos' } = {}) {
        const buscado = texto.trim().toLowerCase();
        return lista
            .filter(u => estado === 'todos' || (estado === 'activos') === u.activo)
            .filter(u => rolId == null || u.rolId === rolId)
            .filter(u => !buscado || [u.nombre, u.apellido, nombreCompleto(u), u.correo].some(c => c.toLowerCase().includes(buscado)))
            .sort((a, b) => a.apellido.localeCompare(b.apellido, 'es') || a.nombre.localeCompare(b.nombre, 'es'));
    }

    // La regla de la API es MailAddress.TryCreate con Address == correo. Comprobado contra .NET (2026-12-10): acepta "ana@itc",
    // "ab"@itc.mx entre comillas, a@[10.0.0.1], a!b@..., ñ y un punto al final del dominio; rechaza < > ( ) , ; : \ y corchetes en
    // la parte local, dos puntos seguidos y más de una @
    const ATOMO = '[^\\s@<>(),;:\\\\"\\[\\].]+';
    const LOCAL = '(?:"[^"\\\\\\s]*"|' + ATOMO + '(?:\\.' + ATOMO + ')*)';
    const DOMINIO = '(?:\\[[^\\s\\[\\]\\\\]*\\]|[^\\s@<>(),;:\\\\"\\[\\]]+)';
    const FORMATO_CORREO = new RegExp('^' + LOCAL + '@' + DOMINIO + '$');
    const correoValido = correo => FORMATO_CORREO.test(correo);

    // Devuelve { campo, mensaje } con el primer problema (en el orden de la API) o null si los datos sirven.
    // `areas` (opcional) permite revisar el área en su lugar: después del rol y antes del correo repetido
    function validarUsuario(datos, { lista, idActual = null, conContrasena, areas = null }) {
        const nombre = (datos.nombre ?? '').trim();
        const apellido = (datos.apellido ?? '').trim();
        const correo = (datos.correo ?? '').trim();
        const error = (campo, mensaje) => ({ campo, mensaje });

        if (!nombre) return error('nombre', 'Escribe el nombre.');
        if (nombre.length > MAXIMO_NOMBRE) return error('nombre', `El nombre no puede pasar de ${MAXIMO_NOMBRE} caracteres.`);
        if (!apellido) return error('apellido', 'Escribe el apellido.');
        if (apellido.length > MAXIMO_APELLIDO) return error('apellido', `El apellido no puede pasar de ${MAXIMO_APELLIDO} caracteres.`);
        if (!correo) return error('correo', 'Escribe el correo.');
        if (correo.length > MAXIMO_CORREO) return error('correo', `El correo no puede pasar de ${MAXIMO_CORREO} caracteres.`);
        if (!correoValido(correo)) return error('correo', 'El correo no tiene un formato válido.');
        if (!ROLES.some(r => r.id === datos.rolId)) return error('rolId', 'El rol elegido no existe.');
        if (areas && datos.areaId != null && !areas.some(a => a.id === datos.areaId))
            return error('areaId', 'El área elegida no existe.');

        const buscado = correo.toLowerCase();
        if (lista.some(u => u.id !== idActual && u.correo.toLowerCase() === buscado))
            return error('correo', 'Ya existe un usuario con ese correo.');

        // Como la API: [Required] del DTO para la vacía y luego PoliticaContrasena (largo y "solo espacios")
        if (conContrasena) {
            const contrasena = datos.contrasena ?? '';
            if (!contrasena) return error('contrasena', 'Escribe la contraseña inicial.');
            if (contrasena.length < MINIMO_CONTRASENA) return error('contrasena', `La contraseña debe tener al menos ${MINIMO_CONTRASENA} caracteres.`);
            if (contrasena.length > MAXIMO_CONTRASENA) return error('contrasena', `La contraseña no puede pasar de ${MAXIMO_CONTRASENA} caracteres.`);
            if (!contrasena.trim()) return error('contrasena', 'La contraseña no puede ser solo espacios.');
        }
        return null;
    }

    function validarMotivo(motivo) {
        const texto = (motivo ?? '').trim();
        if (!texto) return 'Escribe el motivo de la baja.';
        if (texto.length > MAXIMO_MOTIVO) return `El motivo no puede pasar de ${MAXIMO_MOTIVO} caracteres.`;
        return null;
    }

    const quedaOtroAdmin = (lista, excluirId) => lista.some(u => u.id !== excluirId && u.activo && u.rolId === ROL_ADMIN);

    // Orden de DesactivarAsync: ya inactivo, propia cuenta, último administrador activo
    function motivoParaNoDarDeBaja(usuario, { lista, miId }) {
        if (!usuario.activo) return 'El usuario ya está desactivado.';
        if (usuario.id === miId) return 'No puedes desactivar tu propia cuenta.';
        if (usuario.rolId === ROL_ADMIN && !quedaOtroAdmin(lista, usuario.id)) return ULTIMO_ADMIN;
        return null;
    }

    // Como ActualizarAsync: quitarle el rol al único administrador activo dejaría el sistema sin ninguno
    function motivoParaNoCambiarRol(usuario, nuevoRolId, { lista }) {
        const cambiaRol = usuario.rolId !== nuevoRolId;
        if (cambiaRol && usuario.rolId === ROL_ADMIN && usuario.activo && !quedaOtroAdmin(lista, usuario.id)) return ULTIMO_ADMIN;
        return null;
    }

    // El mismo alfabeto que la API para sus contraseñas temporales: sin 0/O ni 1/l/I, para dictarla sin confundirse
    const ALFABETO = 'abcdefghijkmnpqrstuvwxyzABCDEFGHJKLMNPQRSTUVWXYZ23456789';
    const LARGO_GENERADA = 12;
    // El alfabeto tiene 56 caracteres; 224 = 4 × 56: los bytes de 224 a 255 se descartan para que ningún carácter salga más seguido
    const LIMITE_SIN_SESGO = 256 - (256 % ALFABETO.length);

    function generarContrasena(llenar = bytes => crypto.getRandomValues(bytes)) {
        let resultado = '';
        while (resultado.length < LARGO_GENERADA) {
            for (const byte of llenar(new Uint8Array(24))) {
                if (byte >= LIMITE_SIN_SESGO) continue;
                resultado += ALFABETO[byte % ALFABETO.length];
                if (resultado.length === LARGO_GENERADA) break;
            }
        }
        return resultado;
    }

    // El primer destino de foco que la persona puede ver. En angosto la lista está oculta (display:none) y focus() sobre un nodo
    // oculto no hace nada: el foco caería a <body>
    const primeroVisible = (...candidatos) => candidatos.find(c => c?.isConnected && c.checkVisibility()) ?? null;

    const claveRol = rolId => ROLES.find(r => r.id === rolId)?.clave ?? '';

    // Un botón que cambia de lugar con otro (Reactivar y Dar de baja en la misma ranura) ignora el segundo clic de un doble clic.
    // El teclado manda detail 0 y siempre cuenta
    const esClicSimple = evento => !(evento.detail > 1);

    const api = {
        ROLES, textoRol, claveRol, nombreCompleto, filtrar, validarUsuario, validarMotivo,
        motivoParaNoDarDeBaja, motivoParaNoCambiarRol, generarContrasena, primeroVisible, esClicSimple
    };
    if (typeof window !== 'undefined') window.Usuarios = api;
    if (typeof module !== 'undefined') module.exports = api;
})();
