// Pruebas de la lógica pura del jefe ejecutor (Encargado). Se corren con: node --test SistemaSolicitudes.Tests/Web/Js
const test = require('node:test');
const assert = require('node:assert/strict');
const {
    validarRechazoSolicitud, validarOrden, validarMotivoAutorizacion, validarCierre, validarNoCierre, validarPrestamo, montoACobrar,
    textoResultado, textoCarga, GESTIONES, PROGRAMAS
} = require('../../../SistemaSolicitudesWeb/wwwroot/js/Encargado/encargado.js');

test('rechazar una solicitud: motivo obligatorio y de hasta 250', () => {
    assert.equal(validarRechazoSolicitud('  '), 'El motivo del rechazo es obligatorio.');
    assert.equal(validarRechazoSolicitud('a'.repeat(251)), 'El motivo no puede pasar de 250 caracteres.');
    assert.equal(validarRechazoSolicitud('  No es del área de Mantenimiento.  '), null);
    // RechazarSolicitudDto mide con [StringLength(250)] el texto tal como llega (sin recortar)
    assert.equal(validarRechazoSolicitud('  ' + 'a'.repeat(250) + '  '), 'El motivo no puede pasar de 250 caracteres.');
    assert.equal(validarRechazoSolicitud('a'.repeat(250)), null);
});

const CAT = {
    tiposServicio: [{ id: 1, nombre: 'Electricidad', activo: true }, { id: 2, nombre: 'Pintura', activo: false }],
    tecnicos: [{ id: 3, nombre: 'Luis Pech Uc', activo: true, carga: 2 }, { id: 9, nombre: 'Ex técnico', activo: false, carga: 0 }]
};
const orden = extra => ({ tipoServicioId: 1, trabajo: 'Cambiar luminarias', tipoGestion: 'Correctivo', programa: '', prioridad: 'Normal', ejecucion: 'Interno', tecnicoId: null, proveedor: '', contacto: '', ...extra });

test('validarOrden: primero los atributos del DTO, en el orden REAL de ModelState (por largo de la clave y luego alfabético)', () => {
    // Comprobado contra la API local (2026-12-11): Ejecucion, TipoGestion, TipoServicioId, ProveedorExterno, TrabajoARealizar, ContactoProveedor
    assert.deepEqual(validarOrden(orden({ tipoServicioId: 0, trabajo: '', tipoGestion: '', ejecucion: '' }), CAT), { campo: 'ejecucion', mensaje: 'Selecciona si la orden es interna o externa.' });
    assert.deepEqual(validarOrden(orden({ tipoServicioId: 0, tipoGestion: '' }), CAT), { campo: 'tipoGestion', mensaje: 'Selecciona el tipo de mantenimiento.' });
    assert.deepEqual(validarOrden(orden({ tipoServicioId: 0, trabajo: '' }), CAT), { campo: 'tipoServicioId', mensaje: 'Selecciona el tipo de servicio.' });
    assert.deepEqual(validarOrden(orden({ trabajo: 'a'.repeat(201), ejecucion: 'Externo', proveedor: 'p'.repeat(101), contacto: 'x' }), CAT), { campo: 'proveedor', mensaje: 'El proveedor no puede pasar de 100 caracteres.' });
    assert.deepEqual(validarOrden(orden({ trabajo: '', ejecucion: 'Externo', proveedor: 'p', contacto: 'c'.repeat(101) }), CAT), { campo: 'trabajo', mensaje: 'Describe el trabajo a realizar.' });
    assert.deepEqual(validarOrden(orden({ trabajo: '   ', tipoGestion: 'Correctivo' }), CAT), { campo: 'trabajo', mensaje: 'Describe el trabajo a realizar.' });
    // La longitud del DTO mide el texto sin recortar
    assert.deepEqual(validarOrden(orden({ trabajo: ' ' + 'a'.repeat(199) + ' ' }), CAT), { campo: 'trabajo', mensaje: 'El trabajo a realizar no puede pasar de 200 caracteres.' });
    assert.deepEqual(validarOrden(orden({ tipoGestion: '' }), CAT), { campo: 'tipoGestion', mensaje: 'Selecciona el tipo de mantenimiento.' });
    assert.deepEqual(validarOrden(orden({ ejecucion: '' }), CAT), { campo: 'ejecucion', mensaje: 'Selecciona si la orden es interna o externa.' });
    assert.deepEqual(validarOrden(orden({ ejecucion: 'Externo', proveedor: 'p'.repeat(101), contacto: '' }), CAT), { campo: 'proveedor', mensaje: 'El proveedor no puede pasar de 100 caracteres.' });
    assert.deepEqual(validarOrden(orden({ ejecucion: 'Externo', proveedor: 'Herrería', contacto: 'c'.repeat(101) }), CAT), { campo: 'contacto', mensaje: 'El contacto del proveedor no puede pasar de 100 caracteres.' });
});

test('validarOrden: luego el servicio (programa, prioridad, técnico, proveedor, tipo de servicio)', () => {
    assert.deepEqual(validarOrden(orden({ tipoGestion: 'Inventado' }), CAT), { campo: 'tipoGestion', mensaje: 'Selecciona el tipo de mantenimiento.' });
    assert.deepEqual(validarOrden(orden({ tipoGestion: 'Programada', programa: '' }), CAT), { campo: 'programa', mensaje: 'Selecciona el programa de mantenimiento.' });
    assert.equal(validarOrden(orden({ tipoGestion: 'Programada', programa: 'Trimestral' }), CAT), null);
    assert.deepEqual(validarOrden(orden({ prioridad: 'Altísima' }), CAT), { campo: 'prioridad', mensaje: 'La prioridad no es válida.' });
    assert.deepEqual(validarOrden(orden({ tecnicoId: 9 }), CAT), { campo: 'tecnicoId', mensaje: 'Selecciona un técnico activo.' });
    assert.equal(validarOrden(orden({ tecnicoId: 3 }), CAT), null);
    assert.equal(validarOrden(orden({ tecnicoId: null }), CAT), null, 'sin técnico la orden nace Por asignar');
    assert.deepEqual(validarOrden(orden({ ejecucion: 'Externo', proveedor: '  ', contacto: 'x' }), CAT), { campo: 'proveedor', mensaje: 'Escribe el nombre del proveedor externo.' });
    assert.deepEqual(validarOrden(orden({ ejecucion: 'Externo', proveedor: 'Herrería Hernández', contacto: ' ' }), CAT), { campo: 'contacto', mensaje: 'Escribe un teléfono o correo de contacto del proveedor.' });
    assert.equal(validarOrden(orden({ ejecucion: 'Externo', proveedor: 'Herrería Hernández', contacto: '981 123 4567' }), CAT), null);
    assert.deepEqual(validarOrden(orden({ tipoServicioId: 2 }), CAT), { campo: 'tipoServicioId', mensaje: 'El tipo de servicio seleccionado no existe.' });
    assert.ok(GESTIONES.some(g => g.valor === 'Programada') && PROGRAMAS.length === 4);
});

test('motivos de la autorización, del cierre y del rechazo del cierre', () => {
    assert.equal(validarMotivoAutorizacion('rechazo', ' '), 'Escribe el motivo del rechazo.');
    assert.equal(validarMotivoAutorizacion('reabrir', ''), 'Escribe la nota para reabrir la autorización.');
    assert.equal(validarMotivoAutorizacion('cancelar', ''), 'Escribe el motivo de la cancelación.');
    assert.equal(validarMotivoAutorizacion('cancelar', 'a'.repeat(501)), 'El motivo no puede pasar de 500 caracteres.');
    assert.equal(validarMotivoAutorizacion('reabrir', 'Ya llegó la segunda cotización.'), null);
    assert.equal(validarCierre(''), 'Escribe tu contraseña para cerrar la orden.');
    assert.equal(validarCierre('x'), null);
    assert.equal(validarNoCierre(' '), 'Escribe el motivo por el que no cierras la orden.');
    assert.equal(validarNoCierre('a'.repeat(501)), 'El motivo no puede pasar de 500 caracteres.');
});

const CONDICIONES = [{ id: 1, nombre: 'Buena' }, { id: 3, nombre: 'Dañada' }];
const prestamo = extra => ({ id: 5, cantidad: 2, valorReposicion: 2350, valorReposicionAlPerder: null, ...extra });

test('validarPrestamo: con los textos de la API (tal cual) y en su orden', () => {
    const ctx = { condiciones: CONDICIONES, prestamo: prestamo() };
    assert.equal(validarPrestamo('rechazo', { texto: '' }, ctx), 'Escribe el motivo.');
    assert.equal(validarPrestamo('rechazo', { texto: 'a'.repeat(201) }, ctx), 'El motivo no puede pasar de 200 caracteres.');
    assert.equal(validarPrestamo('devolucion', { texto: '' }, ctx), null);
    assert.equal(validarPrestamo('devolucion', { texto: 'a'.repeat(201), condicionId: 99 }, ctx), 'Las observaciones no puede pasar de 200 caracteres.');
    assert.equal(validarPrestamo('devolucion', { texto: '', condicionId: 99 }, ctx), 'La condición elegida no existe.');
    assert.equal(validarPrestamo('devolucion', { texto: 'Regresó con el mango roto.', condicionId: 3 }, ctx), null);
    assert.equal(validarPrestamo('perdida', { texto: '' }, ctx), 'Escribe la observación.');
    assert.equal(validarPrestamo('perdida', { texto: 'a'.repeat(201) }, ctx), 'La observación no puede pasar de 200 caracteres.');
    assert.equal(validarPrestamo('perdida', { texto: 'Se quedó en la azotea.' }, { ...ctx, prestamo: prestamo({ valorReposicion: 0 }) }),
        'La herramienta no tiene valor de reposición. Captúralo en la herramienta antes de reportar la pérdida.');
    assert.equal(validarPrestamo('cobro', { texto: '' }, { ...ctx, prestamo: prestamo({ valorReposicion: 0 }) }),
        'La herramienta no tiene valor de reposición. Captúralo en la herramienta antes de cobrar.');
    assert.equal(validarPrestamo('cobro', { texto: '' }, { ...ctx, prestamo: prestamo({ valorReposicion: 0, valorReposicionAlPerder: 1800 }) }), null);
});

test('montoACobrar: valor de reposición (el de cuando se perdió, si lo hay) por piezas', () => {
    assert.equal(montoACobrar(prestamo()), 4700);
    assert.equal(montoACobrar(prestamo({ valorReposicionAlPerder: 1800 })), 3600);
    assert.equal(montoACobrar(prestamo({ valorReposicion: 0 })), null);
});

test('textos: resultado sin conectar y carga de cada técnico', () => {
    assert.equal(textoResultado('aceptar', 'SOL-26-040', false), 'Pendiente de conectar: aquí se aceptaría la solicitud SOL-26-040.');
    assert.equal(textoResultado('cerrar', 12, false), 'Pendiente de conectar: aquí se cerraría la orden 12.');
    assert.equal(textoResultado('entregar', 5, false), 'Pendiente de conectar: aquí se entregaría la herramienta del préstamo 5.');
    assert.equal(textoCarga({ nombre: 'Luis Pech Uc', carga: 0 }), 'Luis Pech Uc · sin órdenes abiertas');
    assert.equal(textoCarga({ nombre: 'Luis Pech Uc', carga: 1 }), 'Luis Pech Uc · 1 orden abierta');
    assert.equal(textoCarga({ nombre: 'Luis Pech Uc', carga: 3 }), 'Luis Pech Uc · 3 órdenes abiertas');
});

test('pérdida: el monto (valor × piezas) no puede pasar del máximo que se registra', () => {
    const ctx = { condiciones: CONDICIONES, prestamo: prestamo({ valorReposicion: 60000000, cantidad: 2 }) };
    assert.equal(validarPrestamo('perdida', { texto: 'Se perdió.' }, ctx), 'El monto a cobrar por estas piezas pasa del máximo que se puede registrar. Ajusta el valor de reposición.');
    assert.equal(validarPrestamo('perdida', { texto: 'Se perdió.' }, { ...ctx, prestamo: prestamo({ valorReposicion: 49999999.99, cantidad: 2 }) }), null);
});
