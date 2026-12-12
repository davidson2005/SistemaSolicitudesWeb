(function () {
    // Lógica pura de "Inventario" (SUPER_ADMIN): no toca el DOM para poder probarla con node:test.
    // Límites, mensajes y orden copiados de HerramientaService y MaterialService de la API.

    const MAX_TEXTO_HERRAMIENTA = 20;
    const MAX_PIEZAS = 100000;
    const MAX_VALOR = 99999999.99;
    const MAX_MOTIVO = 200;
    const MAX_CODIGO = 20;
    const MAX_NOMBRE_MATERIAL = 50;
    const MAX_UNIDAD = 20;
    const MAX_CANTIDAD_MATERIAL = 1000000;
    const MAX_OBSERVACIONES = 300;

    const TEXTO_ESTADO_MATERIAL = Object.freeze({ Disponible: 'Disponible', PorAgotarse: 'Por agotarse', Agotado: 'Agotado' });

    // Material.Estado de la API: agotado sin existencia; por agotarse con igual o menos que la mínima
    const estadoMaterial = (existencia, minima) => existencia <= 0 ? 'Agotado' : existencia <= minima ? 'PorAgotarse' : 'Disponible';

    // Sin acentos ni mayúsculas: "multimetro" encuentra "Multímetro"
    const normalizar = valor => (valor ?? '').normalize('NFD').replace(/\p{Diacritic}/gu, '').toLowerCase();
    const contiene = (valor, buscado) => normalizar(valor).includes(buscado);

    // areaId: null = todas; 0 = almacén general (sin área)
    function filtrarHerramientas(lista, { texto = '', areaId = null, estadoId = null, soloPrestadas = false } = {}) {
        const buscado = normalizar(texto.trim());
        return lista.filter(h =>
            (!buscado || contiene(h.nombre, buscado) || contiene(h.marca, buscado) || contiene(h.numeroSerie, buscado))
            && (areaId == null || (areaId === 0 ? h.areaId == null : h.areaId === areaId))
            && (estadoId == null || h.estadoId === estadoId)
            && (!soloPrestadas || h.prestadas > 0));
    }

    function filtrarMateriales(lista, { texto = '', estado = null } = {}) {
        const buscado = normalizar(texto.trim());
        return lista.filter(m =>
            (!buscado || contiene(m.codigo, buscado) || contiene(m.nombre, buscado))
            && (!estado || m.estado === estado));
    }

    // Lo que un administrador quiere ver de un vistazo
    function resumen(herramientas, materiales) {
        return {
            porAgotarse: materiales.filter(m => m.estado === 'PorAgotarse').length,
            agotados: materiales.filter(m => m.estado === 'Agotado').length,
            piezasPrestadas: herramientas.reduce((suma, h) => suma + h.prestadas, 0),
            valorReposicion: Math.round(herramientas.reduce((suma, h) => suma + h.valorReposicion * h.cantidad, 0) * 100) / 100
        };
    }

    const error = (campo, mensaje, status = 400) => ({ campo, mensaje, status });
    const entero = n => typeof n === 'number' && Number.isInteger(n);
    const existe = (lista, id) => lista.some(x => x.id === id);

    // ValidarAsync de HerramientaService y, al crear, las reglas de la serie y de la fecha. hoy: 'AAAA-MM-DD'
    function validarHerramienta(datos, { catalogos, creando, cantidadActual = 0, hoy }) {
        const nombre = (datos.nombre ?? '').trim();
        if (!nombre) return error('nombre', 'Escribe el nombre de la herramienta.');
        if (nombre.length > MAX_TEXTO_HERRAMIENTA) return error('nombre', `El nombre no puede pasar de ${MAX_TEXTO_HERRAMIENTA} caracteres.`);
        if ((datos.marca ?? '').trim().length > MAX_TEXTO_HERRAMIENTA) return error('marca', `La marca no puede pasar de ${MAX_TEXTO_HERRAMIENTA} caracteres.`);
        const serie = (datos.numeroSerie ?? '').trim();
        if (serie.length > MAX_TEXTO_HERRAMIENTA) return error('numeroSerie', `El número de serie no puede pasar de ${MAX_TEXTO_HERRAMIENTA} caracteres.`);
        const cantidad = creando ? datos.cantidad : cantidadActual;
        if (!entero(cantidad) || cantidad < 0 || cantidad > MAX_PIEZAS) return error('cantidad', `La cantidad debe estar entre 0 y ${MAX_PIEZAS}.`);
        if (serie && cantidad > 1) return error('numeroSerie', 'El número de serie solo se registra cuando hay una sola pieza.');
        const valor = datos.valorReposicion;
        if (typeof valor !== 'number' || Number.isNaN(valor) || valor < 0 || valor > MAX_VALOR) return error('valorReposicion', 'El valor de reposición no es válido.');
        if (!existe(catalogos.condiciones, datos.condicionId)) return error('condicionId', 'La condición elegida no existe.');
        if (!existe(catalogos.estados, datos.estadoId)) return error('estadoId', 'El estado elegido no existe.');
        if (datos.areaId != null && !existe(catalogos.areas, datos.areaId)) return error('areaId', 'El área elegida no existe.');
        if (datos.categoriaId != null && !existe(catalogos.categorias, datos.categoriaId)) return error('categoriaId', 'La categoría elegida no existe.');
        if (creando) {
            if (serie && cantidad !== 1) return error('numeroSerie', 'Una herramienta con número de serie se da de alta con su única pieza.');
            const fecha = datos.fechaAdquisicion ?? '';
            if (!/^\d{4}-\d{2}-\d{2}$/.test(fecha) || Number.isNaN(Date.parse(fecha)) || fecha > hoy)
                return error('fechaAdquisicion', 'La fecha de adquisición no es válida.');
        }
        return null;
    }

    // AjustarPiezas: altas (Entrada) y bajas (Salida) con motivo
    function validarAjuste(herramienta, { tipo, cantidad, motivo }) {
        const clave = (tipo ?? '').trim().toLowerCase();
        if (clave !== 'entrada' && clave !== 'salida') return error('tipo', 'El tipo debe ser Entrada (altas) o Salida (bajas).');
        if (!entero(cantidad) || cantidad < 1 || cantidad > MAX_PIEZAS) return error('cantidad', `La cantidad debe estar entre 1 y ${MAX_PIEZAS}.`);
        const texto = (motivo ?? '').trim();
        if (!texto) return error('motivo', 'Escribe el motivo.');
        if (texto.length > MAX_MOTIVO) return error('motivo', `El motivo no puede pasar de ${MAX_MOTIVO} caracteres.`);
        if (clave === 'entrada') {
            if (herramienta.numeroSerie) return error('tipo', 'Una herramienta con número de serie es una sola pieza. Da de alta otra herramienta.', 409);
            if (herramienta.cantidad + cantidad > MAX_PIEZAS) return error('cantidad', `No puede haber más de ${MAX_PIEZAS} piezas.`);
        } else if (cantidad > herramienta.disponibles) {
            return error('cantidad', `Solo hay ${herramienta.disponibles} pieza(s) sin prestar; las prestadas no se pueden dar de baja.`, 409);
        }
        return null;
    }

    // Los [Required] de los DTO, en su orden: la API los revisa (ModelState) antes de buscar el registro y antes del servicio
    const REQUERIDOS = Object.freeze({
        herramienta: [['nombre', 'Escribe el nombre de la herramienta.']],
        crearMaterial: [['codigo', 'Escribe el código del material.'], ['nombre', 'Escribe el nombre del material.'], ['unidadMedida', 'Escribe la unidad de medida.']],
        actualizarMaterial: [['nombre', 'Escribe el nombre del material.'], ['unidadMedida', 'Escribe la unidad de medida.']]
    });
    function faltaRequerido(datos, requeridos) {
        const vacio = requeridos.find(([campo]) => !(datos[campo] ?? '').trim());
        return vacio ? error(vacio[0], vacio[1]) : null;
    }

    // CrearAsync / ActualizarAsync de MaterialService. Al editar no hay código ni cantidad inicial
    function validarMaterial(datos, { materiales, catalogos, creando, idActual = null }) {
        const requerido = faltaRequerido(datos, creando ? REQUERIDOS.crearMaterial : REQUERIDOS.actualizarMaterial);
        if (requerido) return requerido;
        const codigo = (datos.codigo ?? '').trim();
        if (creando && codigo.length > MAX_CODIGO) return error('codigo', `El código no puede pasar de ${MAX_CODIGO} caracteres.`);
        const nombre = datos.nombre.trim();
        if (nombre.length > MAX_NOMBRE_MATERIAL) return error('nombre', `El nombre no puede pasar de ${MAX_NOMBRE_MATERIAL} caracteres.`);
        const unidad = datos.unidadMedida.trim();
        if (unidad.length > MAX_UNIDAD) return error('unidadMedida', `La unidad de medida no puede pasar de ${MAX_UNIDAD} caracteres.`);
        if (!entero(datos.cantidadMinima) || datos.cantidadMinima < 0 || datos.cantidadMinima > MAX_CANTIDAD_MATERIAL)
            return error('cantidadMinima', `La cantidad mínima debe estar entre 0 y ${MAX_CANTIDAD_MATERIAL}.`);
        if (datos.categoriaId != null && !existe(catalogos.categorias, datos.categoriaId)) return error('categoriaId', 'La categoría elegida no existe.');
        if (creando) {
            if (!entero(datos.cantidadInicial) || datos.cantidadInicial < 0 || datos.cantidadInicial > MAX_CANTIDAD_MATERIAL)
                return error('cantidadInicial', `La cantidad inicial debe estar entre 0 y ${MAX_CANTIDAD_MATERIAL}.`);
            const buscado = codigo.toLowerCase();
            if (materiales.some(m => m.id !== idActual && m.codigo.toLowerCase() === buscado))
                return error('codigo', 'Ya existe un material con ese código.', 409);
        }
        return null;
    }

    function validarEntrada(material, { cantidad, observaciones }) {
        if (!entero(cantidad) || cantidad < 1 || cantidad > MAX_CANTIDAD_MATERIAL) return error('cantidad', `La cantidad debe estar entre 1 y ${MAX_CANTIDAD_MATERIAL}.`);
        if ((observaciones ?? '').trim().length > MAX_OBSERVACIONES) return error('observaciones', `Las observaciones no pueden pasar de ${MAX_OBSERVACIONES} caracteres.`);
        if (material.cantidadDisponible + cantidad > MAX_CANTIDAD_MATERIAL) return error('cantidad', `La existencia no puede pasar de ${MAX_CANTIDAD_MATERIAL}.`);
        return null;
    }

    // CSV para Excel: BOM (acentos), coma, fin de línea CRLF, cada celda entre comillas con las comillas dobladas, y las que
    // empiezan como fórmula (= + - @, tabulador o retorno) con un apóstrofo delante: abrir el archivo no ejecuta nada (OWASP)
    function celdaCsv(valor) {
        let texto = valor == null ? '' : String(valor);
        if (/^[=+\-@\t\r]/.test(texto)) texto = "'" + texto;
        return '"' + texto.replace(/"/g, '""') + '"';
    }
    const encabezadoCsv = texto => /[",\r\n]/.test(texto) ? '"' + texto.replace(/"/g, '""') + '"' : texto;

    function aCsv(columnas, filas) {
        return '\uFEFF' + [columnas.map(encabezadoCsv).join(','), ...filas.map(f => f.map(celdaCsv).join(','))].join('\r\n');
    }

    const dinero = n => n.toLocaleString('es-MX', { style: 'currency', currency: 'MXN', minimumFractionDigits: 2 });
    const numero = n => n.toLocaleString('es-MX');

    // Lo que deja cada tarjeta: solo su filtro, sin el texto, el área o el estado que hubiera antes
    function filtrosDeTarjeta(tarjeta) {
        if (tarjeta === 'prestadas') return { pestana: 'herramientas', filtrosH: { texto: '', areaId: null, estadoId: null, soloPrestadas: true } };
        return { pestana: 'materiales', filtrosM: { texto: '', estado: tarjeta === 'agotados' ? 'Agotado' : 'PorAgotarse' } };
    }

    // Columna "Piezas" de la tabla. Las pedidas (peticiones que el Encargado aún no entrega) no se restan: solo la entrega descuenta
    function textoPiezas(h) {
        const partes = [h.disponibles + ' de ' + h.cantidad + ' disponibles'];
        if (h.prestadas) partes.push(h.prestadas + (h.prestadas === 1 ? ' prestada' : ' prestadas'));
        if (h.pedidas) partes.push(h.pedidas + (h.pedidas === 1 ? ' pedida' : ' pedidas') + ' sin entregar');
        return partes.join(' · ');
    }

    // Contexto de los modales (se repinta si la lista se recarga con el modal abierto)
    const textoPiezasActuales = h => 'Hoy: ' + h.cantidad + ' pieza(s), ' + h.disponibles + ' disponible(s) y ' + h.prestadas + ' prestada(s)'
        + (h.pedidas ? '; ' + h.pedidas + ' pedida(s) sin entregar.' : '.');
    const textoExistenciaActual = m => 'Hoy hay ' + numero(m.cantidadDisponible) + ' ' + m.unidadMedida + ' (mínimo ' + numero(m.cantidadMinima) + '): '
        + (TEXTO_ESTADO_MATERIAL[m.estado] ?? m.estado) + '.';

    // Vistas previas: '' sin cantidad válida; el tope o la falta de piezas en lugar de un total imposible
    function textoPreviaAjuste(h, tipo, cantidad) {
        if (!entero(cantidad) || cantidad < 1) return '';
        if (tipo === 'Entrada') {
            if (h.cantidad + cantidad > MAX_PIEZAS) return `No puede haber más de ${MAX_PIEZAS} piezas.`;
            return 'Quedarán ' + (h.cantidad + cantidad) + ' pieza(s), ' + (h.disponibles + cantidad) + ' disponible(s).';
        }
        if (cantidad > h.disponibles) return 'Solo hay ' + h.disponibles + ' pieza(s) sin prestar.';
        const quedan = 'Quedarán ' + (h.cantidad - cantidad) + ' pieza(s), ' + (h.disponibles - cantidad) + ' disponible(s).';
        // La baja sí se permite (las pedidas no apartan piezas), pero el Encargado ya no podría entregarlas todas
        return h.pedidas && h.disponibles - cantidad < h.pedidas
            ? quedan + ' Hay ' + h.pedidas + ' pedida(s) sin entregar: no alcanzarían para todas.'
            : quedan;
    }
    function textoPreviaEntrada(m, cantidad) {
        if (!entero(cantidad) || cantidad < 1) return '';
        const total = m.cantidadDisponible + cantidad;
        if (total > MAX_CANTIDAD_MATERIAL) return `La existencia no puede pasar de ${MAX_CANTIDAD_MATERIAL}.`;
        return 'Quedarán ' + numero(total) + ' ' + m.unidadMedida + ': ' + TEXTO_ESTADO_MATERIAL[estadoMaterial(total, m.cantidadMinima)] + '.';
    }

    // Copiados de las otras pantallas del administrador: esta no carga scripts de otra
    const primeroVisible = (...candidatos) => candidatos.find(c => c?.isConnected && c.checkVisibility()) ?? null;
    const esClicSimple = evento => !(evento.detail > 1);

    const api = {
        estadoMaterial, TEXTO_ESTADO_MATERIAL, filtrarHerramientas, filtrarMateriales, resumen, validarHerramienta, validarAjuste,
        validarMaterial, validarEntrada, aCsv, dinero, primeroVisible, esClicSimple,
        faltaRequerido, REQUERIDOS, filtrosDeTarjeta, textoPiezas, textoPiezasActuales, textoExistenciaActual, textoPreviaAjuste, textoPreviaEntrada
    };
    if (typeof window !== 'undefined') window.Inventario = api;
    if (typeof module !== 'undefined') module.exports = api;
})();
