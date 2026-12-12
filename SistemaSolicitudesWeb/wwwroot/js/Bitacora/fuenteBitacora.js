(function () {
    // Fuente de datos de ejemplo de "Bitácora" mientras la vista no está conectada (decisión de David, 2026-12-10).
    // Misma forma que la API: PaginaDto<RegistroBitacoraDto> (camelCase) o Error con .status 400 y el mensaje de la API.
    // Para conectar, se reemplaza por GET /Proxy/Bitacora?entidad=&clave=&accion=&usuarioId=&desde=&hasta=&pagina=&tamanoPagina= y
    // POST /Proxy/Bitacora/Purga { motivo } en cada lugar marcado con "CONECTAR:".
    const B = typeof module !== 'undefined' ? require('./bitacora.js') : window.Bitacora;

    const USUARIOS = [
        { id: 1, nombre: 'Carlos Méndez Ruiz' }, { id: 2, nombre: 'Ana García López' }, { id: 3, nombre: 'Luis Pech Uc' },
        { id: 4, nombre: 'Mariana Ortiz Can' }, { id: 5, nombre: 'Roberto Sosa Cab' }, { id: 6, nombre: 'Jorge Canul May' }
    ];

    // [fecha, usuarioId, entidad, clave, acción, detalle]
    const BASE = [
        ['2026-12-10T09:12:00', 2, 'Solicitud', 'SOL-2026-0028', 'Creada', null],
        ['2026-12-10T08:40:00', 1, 'Usuario', '14', 'Usuario creado', 'Correo jmay@campeche.tecnm.mx, rol TECNICO'],
        ['2026-12-09T17:55:00', 5, 'Orden', '12', 'Orden cerrada', null],
        ['2026-12-09T13:20:00', 3, 'Orden', '12', 'Trabajo finalizado', 'Se cambiaron 4 luminarias y el balastro del pasillo.'],
        ['2026-12-09T09:05:00', 3, 'Orden', '12', 'Herramienta devuelta', 'Escalera tijera 6 (1 pieza).'],
        ['2026-12-08T16:00:00', 4, 'Compra', '6', 'Compra registrada', 'Eléctrica Peninsular, factura EP-4410, 2 partida(s)'],
        ['2026-12-08T11:30:00', 5, 'Orden', '12', 'Herramienta prestada', 'Escalera tijera 6 (1 pieza).'],
        ['2026-12-08T10:10:00', 6, 'Orden', '12', 'Técnico asignado', 'Luis Pech Uc.'],
        ['2026-12-07T12:45:00', 5, 'Solicitud', 'SOL-2026-0026', 'Aceptada', null],
        ['2026-12-07T09:30:00', 2, 'Solicitud', 'SOL-2026-0026', 'Aprobada por el jefe de área', null],
        ['2026-12-06T18:10:00', 1, 'Catalogo', 'lugares:12', 'Catálogo: elemento creado', 'Laboratorio de Redes (Edificio C).'],
        ['2026-12-05T15:00:00', 5, 'Orden', '9', 'Autorización validada', null],
    ['2026-12-05T12:30:00', 1, 'Usuario', '6', 'Usuario actualizado', 'Cambió: correo de jcanul@campeche.tecnm.mx a jorge.canul@campeche.tecnm.mx, área de Mantenimiento a Departamento de Recursos Materiales y Servicios, rol de TECNICO a JEFE_OFICINA'],
        ['2026-12-05T10:40:00', 1, 'Usuario', '7', 'Contraseña restablecida', null],
        ['2026-12-04T14:22:00', 5, 'Orden', '11', 'Orden cancelada', 'El área consiguió el servicio por otro medio.'],
        ['2026-12-04T09:00:00', 4, 'Material', '2', 'Entrada de material', '20 pieza(s). Donación de la sociedad de padres.'],
        ['2026-12-03T13:15:00', 1, 'Herramienta', '10', 'Piezas dadas de baja', '1 pieza(s). Motor quemado, sin reparación.'],
        ['2026-12-02T16:35:00', 3, 'Orden', '9', 'Dictamen emitido', 'Fuga en la tubería de alimentación: se necesita cambiar 3 m de PVC.'],
        ['2026-12-02T08:50:00', 3, 'Orden', '9', 'Diagnóstico iniciado', null],
        ['2026-12-01T11:05:00', 2, 'Solicitud', 'SOL-2026-0021', 'Creada', null],
        ['2026-11-30T17:40:00', 5, 'Orden', '8', 'Cierre rechazado', 'Falta probar los contactos del lado norte.'],
        ['2026-11-28T10:00:00', 1, 'Usuario', '9', 'Usuario desactivado', 'Dejó de laborar en el instituto.'],
        ['2026-11-26T12:30:00', 6, 'Orden', '8', 'Herramienta prestada', 'Taladro percutor (2 piezas).'],
        ['2026-11-25T09:15:00', 6, 'Orden', '8', 'Técnico asignado', 'Ana Chi Ku.'],
        ['2026-11-14T16:50:00', 3, 'Orden', '2', 'Herramienta perdida', 'Taladro percutor: se quedó en el techo del Edificio C.'],
        ['2026-11-15T09:30:00', 5, 'Orden', '2', 'Herramienta cobrada', 'Se cobraron $2,350.00 al responsable.']
    ];
    // Lo de más de 2 años (lo que borraría la purga)
    const VIEJOS = [
        ['2024-03-11T10:00:00', 1, 'Usuario', '3', 'Usuario creado', 'Correo lpech@campeche.tecnm.mx, rol TECNICO'],
        ['2024-06-20T12:00:00', 5, 'Orden', '1', 'Orden cerrada', null],
        ['2024-09-02T09:30:00', 2, 'Solicitud', 'SOL-2024-0040', 'Creada', null],
        ['2024-10-15T15:45:00', 4, 'Material', '1', 'Entrada de material', '500 metro(s).']
    ];
    // Movimiento de todo 2026 para que haya varias páginas: cambios de contraseña e inicios del semestre
    const RELLENO = Array.from({ length: 40 }, (_, i) => {
        const mes = String(1 + (i % 10)).padStart(2, '0');
        const dia = String(3 + (i % 20)).padStart(2, '0');
        const usuario = USUARIOS[i % USUARIOS.length].id;
        return i % 2
            ? [`2026-${mes}-${dia}T1${i % 8}:15:00`, usuario, 'Usuario', String(usuario), 'Contraseña cambiada', null]
            : [`2026-${mes}-${dia}T0${8 + (i % 2)}:20:00`, 2, 'Solicitud', `SOL-2026-${String(100 + i).padStart(4, '0')}`, 'Creada', null];
    });

    const EJEMPLO = {
        usuarios: USUARIOS,
        registros: [...BASE, ...RELLENO, ...VIEJOS].map(([fecha, usuarioId, entidad, clave, accion, detalle], i) =>
            ({ id: i + 1, fecha, usuarioId, entidad, clave, accion, detalle }))
    };

    function fallo(mensaje) {
        const error = new Error(mensaje);
        error.status = 400;
        return error;
    }

    function crear() {
        const datos = structuredClone(EJEMPLO);
        const nombre = id => datos.usuarios.find(u => u.id === id)?.nombre ?? String(id);

        return {
            // CONECTAR: GET api/Bitacora?entidad=&clave=&accion=&usuarioId=&desde=&hasta=&pagina=&tamanoPagina=
            async consultar({ pagina = 1, tamanoPagina = 50, ...filtro } = {}) {
                const error = B.validarFechas(filtro.desde, filtro.hasta);
                if (error) throw fallo(error);
                const ordenados = B.filtrar(datos.registros, filtro).sort((a, b) => b.fecha.localeCompare(a.fecha) || b.id - a.id);
                const p = B.paginar(ordenados, pagina, tamanoPagina);
                return { ...p, datos: p.datos.map(r => ({ ...r, usuario: nombre(r.usuarioId) })) };
            },

            // Para el filtro. CONECTAR: GET /Proxy/Usuarios (todos, también los desactivados: aparecen en la bitácora). UsuarioDto trae
            // nombre y apellido por separado: armar nombre = nombre + ' ' + apellido (como RegistroBitacoraDto.Usuario) y ordenar por él
            async usuarios() {
                return structuredClone(datos.usuarios).sort((a, b) => a.nombre.localeCompare(b.nombre, 'es'));
            },

            // CONECTAR: POST api/Bitacora/Purga { motivo } → { filas }
            async purgar(motivo) {
                const error = B.validarMotivo(motivo);
                if (error) throw fallo(error);
                const viejos = new Set(B.masAntiguosQue2Anios(datos.registros, new Date()).map(r => r.id));
                datos.registros = datos.registros.filter(r => !viejos.has(r.id));
                return { filas: viejos.size };
            }
        };
    }

    const api = { crear, EJEMPLO };
    if (typeof window !== 'undefined') window.FuenteBitacora = api;
    if (typeof module !== 'undefined') module.exports = api;
})();
