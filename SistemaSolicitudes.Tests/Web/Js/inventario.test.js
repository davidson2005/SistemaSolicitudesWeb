// Pruebas de la lógica pura de "Inventario" (SUPER_ADMIN). Se corren con: node --test SistemaSolicitudes.Tests/Web/Js
const test = require('node:test');
const assert = require('node:assert/strict');
const {
    estadoMaterial, TEXTO_ESTADO_MATERIAL, filtrarHerramientas, filtrarMateriales, resumen, validarHerramienta, validarAjuste,
    validarMaterial, validarEntrada, aCsv, dinero, primeroVisible, esClicSimple,
    faltaRequerido, REQUERIDOS, filtrosDeTarjeta, textoPiezas, textoPiezasActuales, textoExistenciaActual, textoPreviaAjuste, textoPreviaEntrada
} = require('../../../SistemaSolicitudesWeb/wwwroot/js/Inventario/inventario.js');

const CATALOGOS = {
    areas: [{ id: 1, nombre: 'Mantenimiento' }, { id: 2, nombre: 'Departamento de Sistemas' }],
    categorias: [{ id: 1, nombre: 'Eléctrico' }],
    condiciones: [{ id: 1, nombre: 'Nueva' }, { id: 2, nombre: 'Buena' }],
    estados: [{ id: 1, nombre: 'Activa' }, { id: 2, nombre: 'En reparación' }]
};
const HOY = '2026-12-10';
const h = (id, nombre, extra = {}) => ({
    id, nombre, marca: 'Truper', numeroSerie: null, cantidad: 5, prestadas: 0, disponibles: 5, valorReposicion: 100,
    condicionId: 2, estadoId: 1, areaId: null, categoriaId: 1, ...extra
});
const m = (id, codigo, nombre, existencia, minima, extra = {}) => ({
    id, codigo, nombre, unidadMedida: 'pza', cantidadDisponible: existencia, cantidadMinima: minima, estado: estadoMaterial(existencia, minima), categoriaId: 1, ...extra
});

test('estado del material: agotado, por agotarse (igual o menos que la mínima) o disponible', () => {
    assert.equal(estadoMaterial(0, 5), 'Agotado');
    assert.equal(estadoMaterial(5, 5), 'PorAgotarse');
    assert.equal(estadoMaterial(6, 5), 'Disponible');
    assert.equal(estadoMaterial(0, 0), 'Agotado');
    assert.equal(TEXTO_ESTADO_MATERIAL.PorAgotarse, 'Por agotarse');
});

const HERRAMIENTAS = [
    h(1, 'Taladro', { marca: 'Bosch', areaId: 1, prestadas: 2, disponibles: 3 }),
    h(2, 'Multímetro', { numeroSerie: 'MX-77', cantidad: 1, disponibles: 1, estadoId: 2 }),
    h(3, 'Pinzas', { cantidad: 0, disponibles: 0 })
];

test('filtrarHerramientas por texto (nombre, marca o serie), área (0 = almacén general), estado y solo prestadas', () => {
    assert.deepEqual(filtrarHerramientas(HERRAMIENTAS, { texto: 'bosch' }).map(x => x.id), [1]);
    assert.deepEqual(filtrarHerramientas(HERRAMIENTAS, { texto: 'mx-7' }).map(x => x.id), [2]);
    assert.deepEqual(filtrarHerramientas(HERRAMIENTAS, { areaId: 0 }).map(x => x.id), [2, 3]);
    assert.deepEqual(filtrarHerramientas(HERRAMIENTAS, { areaId: 1 }).map(x => x.id), [1]);
    assert.deepEqual(filtrarHerramientas(HERRAMIENTAS, { estadoId: 2 }).map(x => x.id), [2]);
    assert.deepEqual(filtrarHerramientas(HERRAMIENTAS, { soloPrestadas: true }).map(x => x.id), [1]);
    assert.equal(filtrarHerramientas(HERRAMIENTAS, {}).length, 3);
});

const MATERIALES = [m(1, 'CAB-12', 'Cable THW 12', 0, 10), m(2, 'FOC-60', 'Foco LED 60W', 4, 5), m(3, 'TOR-14', 'Tornillo 1/4', 200, 50)];

test('filtrarMateriales por texto (código o nombre) y estado', () => {
    assert.deepEqual(filtrarMateriales(MATERIALES, { texto: 'foc' }).map(x => x.id), [2]);
    assert.deepEqual(filtrarMateriales(MATERIALES, { texto: 'cable' }).map(x => x.id), [1]);
    assert.deepEqual(filtrarMateriales(MATERIALES, { estado: 'Agotado' }).map(x => x.id), [1]);
    assert.deepEqual(filtrarMateriales(MATERIALES, { estado: 'PorAgotarse' }).map(x => x.id), [2]);
    assert.equal(filtrarMateriales(MATERIALES, {}).length, 3);
});

test('resumen: por agotarse, agotados, piezas prestadas y valor de reposición (valor × piezas)', () => {
    assert.deepEqual(resumen(HERRAMIENTAS, MATERIALES), { porAgotarse: 1, agotados: 1, piezasPrestadas: 2, valorReposicion: 600 });
});

const herr = extra => ({ nombre: 'Taladro', marca: 'Bosch', numeroSerie: '', cantidad: 3, valorReposicion: 1500, condicionId: 2, estadoId: 1, areaId: null, categoriaId: 1, fechaAdquisicion: '2026-01-15', ...extra });
const ctxH = extra => ({ catalogos: CATALOGOS, creando: true, cantidadActual: 0, hoy: HOY, ...extra });

test('validarHerramienta: textos con sus largos (recortados) y en el orden de la API', () => {
    assert.deepEqual(validarHerramienta(herr({ nombre: ' ' }), ctxH()), { campo: 'nombre', mensaje: 'Escribe el nombre de la herramienta.', status: 400 });
    assert.deepEqual(validarHerramienta(herr({ nombre: 'a'.repeat(21) }), ctxH()), { campo: 'nombre', mensaje: 'El nombre no puede pasar de 20 caracteres.', status: 400 });
    assert.deepEqual(validarHerramienta(herr({ marca: 'a'.repeat(21) }), ctxH()), { campo: 'marca', mensaje: 'La marca no puede pasar de 20 caracteres.', status: 400 });
    assert.deepEqual(validarHerramienta(herr({ numeroSerie: 'a'.repeat(21) }), ctxH()), { campo: 'numeroSerie', mensaje: 'El número de serie no puede pasar de 20 caracteres.', status: 400 });
    assert.equal(validarHerramienta(herr({ nombre: '  ' + 'a'.repeat(20) + '  ' }), ctxH()), null);
});

test('validarHerramienta: cantidad, serie con varias piezas y valor de reposición', () => {
    assert.deepEqual(validarHerramienta(herr({ cantidad: -1 }), ctxH()), { campo: 'cantidad', mensaje: 'La cantidad debe estar entre 0 y 100000.', status: 400 });
    assert.deepEqual(validarHerramienta(herr({ cantidad: 100001 }), ctxH()), { campo: 'cantidad', mensaje: 'La cantidad debe estar entre 0 y 100000.', status: 400 });
    assert.deepEqual(validarHerramienta(herr({ numeroSerie: 'S1', cantidad: 2 }), ctxH()),
        { campo: 'numeroSerie', mensaje: 'El número de serie solo se registra cuando hay una sola pieza.', status: 400 });
    assert.deepEqual(validarHerramienta(herr({ valorReposicion: -1 }), ctxH()), { campo: 'valorReposicion', mensaje: 'El valor de reposición no es válido.', status: 400 });
    assert.deepEqual(validarHerramienta(herr({ valorReposicion: 100000000 }), ctxH()), { campo: 'valorReposicion', mensaje: 'El valor de reposición no es válido.', status: 400 });
    assert.equal(validarHerramienta(herr({ cantidad: 0 }), ctxH()), null); // sin serie puede nacer con 0 piezas
});

test('validarHerramienta: catálogos que existan (condición, estado, área, categoría)', () => {
    assert.deepEqual(validarHerramienta(herr({ condicionId: 9 }), ctxH()), { campo: 'condicionId', mensaje: 'La condición elegida no existe.', status: 400 });
    assert.deepEqual(validarHerramienta(herr({ estadoId: 9 }), ctxH()), { campo: 'estadoId', mensaje: 'El estado elegido no existe.', status: 400 });
    assert.deepEqual(validarHerramienta(herr({ areaId: 9 }), ctxH()), { campo: 'areaId', mensaje: 'El área elegida no existe.', status: 400 });
    assert.deepEqual(validarHerramienta(herr({ categoriaId: 9 }), ctxH()), { campo: 'categoriaId', mensaje: 'La categoría elegida no existe.', status: 400 });
});

test('validarHerramienta al crear: con serie exactamente 1 pieza; fecha de adquisición presente y no futura', () => {
    assert.deepEqual(validarHerramienta(herr({ numeroSerie: 'S1', cantidad: 0 }), ctxH()),
        { campo: 'numeroSerie', mensaje: 'Una herramienta con número de serie se da de alta con su única pieza.', status: 400 });
    assert.equal(validarHerramienta(herr({ numeroSerie: 'S1', cantidad: 1 }), ctxH()), null);
    const fecha = { campo: 'fechaAdquisicion', mensaje: 'La fecha de adquisición no es válida.', status: 400 };
    assert.deepEqual(validarHerramienta(herr({ fechaAdquisicion: '2026-12-11' }), ctxH()), fecha);
    assert.deepEqual(validarHerramienta(herr({ fechaAdquisicion: '' }), ctxH()), fecha);
    assert.equal(validarHerramienta(herr({ fechaAdquisicion: HOY }), ctxH()), null);
});

test('validarHerramienta al editar: usa la cantidad actual y no pide fecha', () => {
    assert.deepEqual(validarHerramienta(herr({ numeroSerie: 'S1', fechaAdquisicion: undefined }), ctxH({ creando: false, cantidadActual: 4 })),
        { campo: 'numeroSerie', mensaje: 'El número de serie solo se registra cuando hay una sola pieza.', status: 400 });
    assert.equal(validarHerramienta(herr({ numeroSerie: 'S1', fechaAdquisicion: undefined }), ctxH({ creando: false, cantidadActual: 0 })), null);
});

test('validarAjuste: tipo, cantidad, motivo y las reglas de la serie, el tope y las prestadas', () => {
    const taladro = HERRAMIENTAS[0];
    assert.deepEqual(validarAjuste(taladro, { tipo: 'Otro', cantidad: 1, motivo: 'x' }), { campo: 'tipo', mensaje: 'El tipo debe ser Entrada (altas) o Salida (bajas).', status: 400 });
    assert.deepEqual(validarAjuste(taladro, { tipo: 'Entrada', cantidad: 0, motivo: 'x' }), { campo: 'cantidad', mensaje: 'La cantidad debe estar entre 1 y 100000.', status: 400 });
    assert.deepEqual(validarAjuste(taladro, { tipo: 'Entrada', cantidad: 1, motivo: '  ' }), { campo: 'motivo', mensaje: 'Escribe el motivo.', status: 400 });
    assert.deepEqual(validarAjuste(taladro, { tipo: 'Entrada', cantidad: 1, motivo: 'a'.repeat(201) }), { campo: 'motivo', mensaje: 'El motivo no puede pasar de 200 caracteres.', status: 400 });
    assert.deepEqual(validarAjuste(HERRAMIENTAS[1], { tipo: 'Entrada', cantidad: 1, motivo: 'Compra' }),
        { campo: 'tipo', mensaje: 'Una herramienta con número de serie es una sola pieza. Da de alta otra herramienta.', status: 409 });
    assert.deepEqual(validarAjuste(taladro, { tipo: 'Entrada', cantidad: 99996, motivo: 'x' }), { campo: 'cantidad', mensaje: 'No puede haber más de 100000 piezas.', status: 400 });
    assert.deepEqual(validarAjuste(taladro, { tipo: 'Salida', cantidad: 4, motivo: 'Rotas' }),
        { campo: 'cantidad', mensaje: 'Solo hay 3 pieza(s) sin prestar; las prestadas no se pueden dar de baja.', status: 409 });
    assert.equal(validarAjuste(taladro, { tipo: 'salida', cantidad: 3, motivo: 'Rotas' }), null);
});

const mat = extra => ({ codigo: 'CIN-01', nombre: 'Cinta aislante', unidadMedida: 'rollo', cantidadMinima: 5, categoriaId: 1, cantidadInicial: 10, ...extra });
const ctxM = extra => ({ materiales: MATERIALES, catalogos: CATALOGOS, creando: true, idActual: null, ...extra });

test('validarMaterial: código (solo al crear), nombre, unidad, mínima, categoría, inicial y repetido, en orden', () => {
    assert.deepEqual(validarMaterial(mat({ codigo: ' ' }), ctxM()), { campo: 'codigo', mensaje: 'Escribe el código del material.', status: 400 });
    assert.deepEqual(validarMaterial(mat({ codigo: 'a'.repeat(21) }), ctxM()), { campo: 'codigo', mensaje: 'El código no puede pasar de 20 caracteres.', status: 400 });
    assert.deepEqual(validarMaterial(mat({ nombre: '' }), ctxM()), { campo: 'nombre', mensaje: 'Escribe el nombre del material.', status: 400 });
    assert.deepEqual(validarMaterial(mat({ nombre: 'a'.repeat(51) }), ctxM()), { campo: 'nombre', mensaje: 'El nombre no puede pasar de 50 caracteres.', status: 400 });
    assert.deepEqual(validarMaterial(mat({ unidadMedida: ' ' }), ctxM()), { campo: 'unidadMedida', mensaje: 'Escribe la unidad de medida.', status: 400 });
    assert.deepEqual(validarMaterial(mat({ unidadMedida: 'a'.repeat(21) }), ctxM()), { campo: 'unidadMedida', mensaje: 'La unidad de medida no puede pasar de 20 caracteres.', status: 400 });
    assert.deepEqual(validarMaterial(mat({ cantidadMinima: -1 }), ctxM()), { campo: 'cantidadMinima', mensaje: 'La cantidad mínima debe estar entre 0 y 1000000.', status: 400 });
    assert.deepEqual(validarMaterial(mat({ categoriaId: 9 }), ctxM()), { campo: 'categoriaId', mensaje: 'La categoría elegida no existe.', status: 400 });
    assert.deepEqual(validarMaterial(mat({ cantidadInicial: 1000001 }), ctxM()), { campo: 'cantidadInicial', mensaje: 'La cantidad inicial debe estar entre 0 y 1000000.', status: 400 });
    assert.deepEqual(validarMaterial(mat({ codigo: 'foc-60' }), ctxM()), { campo: 'codigo', mensaje: 'Ya existe un material con ese código.', status: 409 });
    assert.equal(validarMaterial(mat(), ctxM()), null);
    // Al editar no hay código ni cantidad inicial
    assert.equal(validarMaterial(mat({ codigo: undefined, cantidadInicial: undefined }), ctxM({ creando: false, idActual: 2 })), null);
});

test('validarEntrada: cantidad, observaciones (recortadas) y el tope de la existencia', () => {
    const foco = MATERIALES[1];
    assert.deepEqual(validarEntrada(foco, { cantidad: 0 }), { campo: 'cantidad', mensaje: 'La cantidad debe estar entre 1 y 1000000.', status: 400 });
    assert.deepEqual(validarEntrada(foco, { cantidad: 1, observaciones: 'a'.repeat(301) }), { campo: 'observaciones', mensaje: 'Las observaciones no pueden pasar de 300 caracteres.', status: 400 });
    assert.equal(validarEntrada(foco, { cantidad: 1, observaciones: '  ' + 'a'.repeat(300) + '  ' }), null);
    assert.deepEqual(validarEntrada(foco, { cantidad: 999997 }), { campo: 'cantidad', mensaje: 'La existencia no puede pasar de 1000000.', status: 400 });
});

test('aCsv: BOM, encabezados, comillas y comas escapadas, y fórmulas neutralizadas', () => {
    const csv = aCsv(['Código', 'Nombre'], [['=SUMA(A1)', 'Cable, "THW"'], ['-5', '@x'], ['+1', 'normal']]);
    assert.ok(csv.startsWith('\uFEFF'));
    const lineas = csv.slice(1).split('\r\n');
    assert.equal(lineas[0], 'Código,Nombre');
    assert.equal(lineas[1], '"\'=SUMA(A1)","Cable, ""THW"""');
    assert.equal(lineas[2], '"\'-5","\'@x"');
    assert.equal(lineas[3], '"\'+1","normal"');
});

test('dinero, primeroVisible y esClicSimple', () => {
    assert.equal(dinero(1234.5), '$1,234.50');
    const nodo = (visible, conectado = true) => ({ isConnected: conectado, checkVisibility: () => visible });
    const bueno = nodo(true);
    assert.equal(primeroVisible(nodo(false), bueno), bueno);
    assert.equal(esClicSimple({ detail: 2 }), false);
});

test('validarMaterial: los obligatorios vacíos van antes que los largos (como [Required] de la API)', () => {
    const datos = { codigo: 'C'.repeat(21), nombre: '', unidadMedida: 'pieza', cantidadMinima: 0, cantidadInicial: 0, categoriaId: null };
    assert.deepEqual(validarMaterial(datos, { materiales: [], catalogos: CATALOGOS, creando: true }), { campo: 'nombre', mensaje: 'Escribe el nombre del material.', status: 400 });
});

test('faltaRequerido: el primer [Required] vacío o con solo espacios, en el orden del DTO', () => {
    assert.deepEqual(faltaRequerido({ codigo: 'A', nombre: '  ', unidadMedida: '' }, REQUERIDOS.crearMaterial), { campo: 'nombre', mensaje: 'Escribe el nombre del material.', status: 400 });
    assert.deepEqual(faltaRequerido({ nombre: 'x', unidadMedida: '' }, REQUERIDOS.actualizarMaterial), { campo: 'unidadMedida', mensaje: 'Escribe la unidad de medida.', status: 400 });
    assert.deepEqual(faltaRequerido({}, REQUERIDOS.herramienta), { campo: 'nombre', mensaje: 'Escribe el nombre de la herramienta.', status: 400 });
    assert.equal(faltaRequerido({ nombre: 'Taladro' }, REQUERIDOS.herramienta), null);
});

test('filtrosDeTarjeta: cada tarjeta deja solo su filtro (sin texto, área ni estado de antes)', () => {
    assert.deepEqual(filtrosDeTarjeta('porAgotarse'), { pestana: 'materiales', filtrosM: { texto: '', estado: 'PorAgotarse' } });
    assert.deepEqual(filtrosDeTarjeta('agotados'), { pestana: 'materiales', filtrosM: { texto: '', estado: 'Agotado' } });
    assert.deepEqual(filtrosDeTarjeta('prestadas'), { pestana: 'herramientas', filtrosH: { texto: '', areaId: null, estadoId: null, soloPrestadas: true } });
});

test('textos de contexto de los modales: piezas y existencia de hoy', () => {
    assert.equal(textoPiezasActuales({ cantidad: 6, disponibles: 4, prestadas: 2 }), 'Hoy: 6 pieza(s), 4 disponible(s) y 2 prestada(s).');
    assert.equal(textoPiezasActuales({ cantidad: 6, disponibles: 4, prestadas: 2, pedidas: 3 }),
        'Hoy: 6 pieza(s), 4 disponible(s) y 2 prestada(s); 3 pedida(s) sin entregar.');
    assert.equal(textoExistenciaActual({ cantidadDisponible: 1200, unidadMedida: 'metro', cantidadMinima: 50, estado: 'Disponible' }), 'Hoy hay 1,200 metro (mínimo 50): Disponible.');
});

test('vistas previas: avisan del tope en lugar de prometer un total que la validación rechaza', () => {
    const h = { cantidad: 99999, disponibles: 3 };
    assert.equal(textoPreviaAjuste(h, 'Entrada', 1), 'Quedarán 100000 pieza(s), 4 disponible(s).');
    assert.equal(textoPreviaAjuste(h, 'Entrada', 6), 'No puede haber más de 100000 piezas.');
    assert.equal(textoPreviaAjuste(h, 'Salida', 4), 'Solo hay 3 pieza(s) sin prestar.');
    assert.equal(textoPreviaAjuste(h, 'Salida', 0), '');
    const m = { cantidadDisponible: 999990, cantidadMinima: 10, unidadMedida: 'pieza' };
    assert.equal(textoPreviaEntrada(m, 10), 'Quedarán 1,000,000 pieza: Disponible.');
    assert.equal(textoPreviaEntrada(m, 11), 'La existencia no puede pasar de 1000000.');
});

test('la búsqueda no distingue acentos', () => {
    assert.equal(filtrarHerramientas([{ nombre: 'Multímetro', marca: 'Fluke', numeroSerie: null, prestadas: 0 }], { texto: 'multimetro' }).length, 1);
    assert.equal(filtrarMateriales([{ codigo: 'X', nombre: 'Cinta teflón', estado: 'Disponible' }], { texto: 'TEFLON' }).length, 1);
});

test('textoPiezas dice disponibles de total, prestadas y pedidas sin entregar solo cuando las hay', () => {
    assert.equal(textoPiezas({ cantidad: 3, prestadas: 0, disponibles: 3 }), '3 de 3 disponibles');
    assert.equal(textoPiezas({ cantidad: 3, prestadas: 1, disponibles: 2, pedidas: 0 }), '2 de 3 disponibles · 1 prestada');
    assert.equal(textoPiezas({ cantidad: 10, prestadas: 4, disponibles: 6, pedidas: 2 }), '6 de 10 disponibles · 4 prestadas · 2 pedidas sin entregar');
    assert.equal(textoPiezas({ cantidad: 3, prestadas: 1, disponibles: 2, pedidas: 1 }), '2 de 3 disponibles · 1 prestada · 1 pedida sin entregar');
});

test('textoPreviaAjuste avisa si la baja deja menos piezas disponibles que las pedidas sin entregar', () => {
    const h = { cantidad: 6, disponibles: 4, prestadas: 2, pedidas: 2 };
    assert.equal(textoPreviaAjuste(h, 'Salida', 2), 'Quedarán 4 pieza(s), 2 disponible(s).');
    assert.equal(textoPreviaAjuste(h, 'Salida', 3),
        'Quedarán 3 pieza(s), 1 disponible(s). Hay 2 pedida(s) sin entregar: no alcanzarían para todas.');
    assert.equal(textoPreviaAjuste({ ...h, pedidas: 0 }, 'Salida', 3), 'Quedarán 3 pieza(s), 1 disponible(s).');
});
