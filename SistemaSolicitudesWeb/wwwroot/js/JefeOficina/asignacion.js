(function () {
    // Lógica pura de "Asignar técnico": no toca el DOM para poder probarla con node:test.

    // Una orden externa la hace un proveedor y no lleva técnico: la API responde que no se le asigna
    const esExterna = orden => typeof orden?.proveedorExterno === 'string' && orden.proveedorExterno.trim() !== '';

    // Menos órdenes abiertas primero; a igualdad, por nombre. Devuelve una copia
    function ordenarPorCarga(tecnicos) {
        return [...tecnicos].sort((a, b) => a.ordenesAbiertas - b.ordenesAbiertas || a.nombre.localeCompare(b.nombre, 'es'));
    }

    // Para "Mi equipo": el más cargado primero; a igualdad, por nombre (no se invierte la lista de menos a más, que invertiría los nombres)
    function ordenarPorMasCarga(tecnicos) {
        return [...tecnicos].sort((a, b) => b.ordenesAbiertas - a.ordenesAbiertas || a.nombre.localeCompare(b.nombre, 'es'));
    }

    // Los que empatan en el mínimo de órdenes abiertas
    function idsConMenosCarga(tecnicos) {
        if (tecnicos.length === 0) return [];
        const minimo = Math.min(...tecnicos.map(t => t.ordenesAbiertas));
        return tecnicos.filter(t => t.ordenesAbiertas === minimo).map(t => t.tecnicoId);
    }

    // "Menos carga" solo dice algo si hay con qué comparar y las cargas difieren
    function hayUnoConMenosCarga(tecnicos) {
        if (tecnicos.length < 2) return false;
        const cargas = tecnicos.map(t => t.ordenesAbiertas);
        return Math.min(...cargas) < Math.max(...cargas);
    }

    // Ancho de la barra de carga: entero de 0 a 100 relativo al técnico que más tiene
    function porcentajeDeCarga(abiertas, maximo) {
        if (!(maximo > 0)) return 0;
        return Math.min(100, Math.round((abiertas / maximo) * 100));
    }

    const textoAsignada = (numControl, nombre) => 'Orden ' + numControl + ' asignada a ' + nombre + '.';

    // Resumen del encabezado: "No hay órdenes por asignar.", "1 orden asignada", "4 órdenes por asignar"
    function textoOrdenes(filtro, cantidad) {
        const complemento = filtro === 'Asignada' ? 'asignada' : 'por asignar';
        if (cantidad === 0) return 'No hay órdenes ' + complemento + (filtro === 'Asignada' ? 's.' : '.');
        return cantidad === 1
            ? '1 orden ' + complemento
            : cantidad + ' órdenes ' + complemento + (filtro === 'Asignada' ? 's' : '');
    }

    function textoCarga(abiertas) {
        if (abiertas === 0) return 'Sin órdenes abiertas';
        return abiertas === 1 ? '1 orden abierta' : abiertas + ' órdenes abiertas';
    }

    function textoEquipo(cantidad) {
        if (cantidad === 0) return 'No hay técnicos activos.';
        return cantidad === 1 ? '1 técnico activo' : cantidad + ' técnicos activos';
    }

    const api = { esExterna, ordenarPorCarga, ordenarPorMasCarga, idsConMenosCarga, hayUnoConMenosCarga, porcentajeDeCarga, textoAsignada, textoOrdenes, textoCarga, textoEquipo };
    if (typeof window !== 'undefined') window.Asignacion = api;
    if (typeof module !== 'undefined') module.exports = api;
})();
