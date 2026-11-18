using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using SistemaSolicitudesCore.Entidades.Catalogos;
using SistemaSolicitudesCore.Entidades.Ordenes;

namespace SistemaSolicitudesCore.Entidades.Inventario
{
        public class Herramienta
        {
            public int Cod_Herramientas { get; set; }
            public string Nombre_Herramientas { get; set; } = string.Empty;
            public int Cantidad { get; set; }
        
            // Claves Foráneas
            public int CondicionId { get; set; }
            public CondicionHerramienta Condicion { get; set; } = null!;
            public int EstadoActualId { get; set; }
            public EstadoHerramienta EstadoActual { get; set; } = null!;
            // FK Opcional a Área (NULL si está en almacén general)
            public int? AreaId { get; set; }
        public Area? Area { get; set; }
            // Solo si Cantidad = 1: un número de serie describe una pieza (lo exige un CHECK en la BD)
            public string? Numero_Serie { get; set; }
            public required DateTime Fecha_Adquisicion { get; set; }
            public string Marca { get; set; } = string.Empty;

            // Opcional: las herramientas anteriores a las categorías quedan sin clasificar
            public int? CategoriaId { get; set; }
            public Categoria? Categoria { get; set; }

        public ICollection<OrdenHerramienta> OrdenHerramientas { get; set; } = new List<OrdenHerramienta>();
        public ICollection<MovimientoInventario> Movimientos { get; set; } = new List<MovimientoInventario>();

        // Piezas que se pueden prestar. Las piezas prestadas se cuentan con una consulta
        // (sumando Cantidad_Utilizada de los préstamos que cumplen OrdenHerramienta.SigueSinDevolver),
        // así el resultado no depende de haber cargado OrdenHerramientas con Include
        public int CantidadDisponible(int piezasPrestadas) => Math.Max(0, Cantidad - piezasPrestadas);

        // Indica si se puede prestar la cantidad pedida
        public bool PuedePrestar(int cantidad, int piezasPrestadas) =>
            cantidad > 0 && cantidad <= CantidadDisponible(piezasPrestadas);
       
    }

        public class CondicionHerramienta
        {
            public int Id { get; set; }
            public string Nombre { get; set; } = string.Empty;
            public ICollection<Herramienta> Herramientas { get; set; } = new List<Herramienta>();
    }

        public class EstadoHerramienta
        {
            public int Id { get; set; }
            public string Nombre { get; set; } = string.Empty;
        // Relación 1:N hacia Herramienta
        public ICollection<Herramienta> Herramientas { get; set; } = new List<Herramienta>();
    }
    
}
