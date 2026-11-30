(function () {
    // Lógica pura de "Asignar técnico": no toca el DOM para poder probarla con node:test.

    // Una orden externa la hace un proveedor y no lleva técnico: la API responde que no se le asigna
    const esExterna = orden => typeof orden?.proveedorExterno === 'string' && orden.proveedorExterno.trim() !== '';

    // Menos órdenes abiertas primero; a igualdad, por nombre. Devuelve una copia
    function ordenarPorCarga(tecnicos) {
        return [...tecnicos].sort((a, b) => a.ordenesAbiertas - b.ordenesAbiertas || a.nombre.localeCompare(b.nombre, 'es'));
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

    const api = { esExterna, ordenarPorCarga, idsConMenosCarga, hayUnoConMenosCarga, porcentajeDeCarga, textoAsignada };
    if (typeof window !== 'undefined') window.Asignacion = api;
    if (typeof module !== 'undefined') module.exports = api;
})();
