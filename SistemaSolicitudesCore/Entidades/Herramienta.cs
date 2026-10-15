using System;
using System.Collections.Generic;
using System.Linq;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Text;

namespace SistemaSolicitudesCore.Entidades
{
        public class Herramienta
        {
            [Key]
            public int Cod_Herramientas { get; set; }
            [Required]
            [Column(TypeName = "varchar(20)")]
            public string Nombre_Herramientas { get; set; } = string.Empty;
            [Required]
            public int Cantidad { get; set; }
        
            // Claves Foráneas
            public int CondicionId { get; set; }
            [ForeignKey(nameof(CondicionId))]
            public CondicionHerramienta Condicion { get; set; } = null!;
            public int EstadoActualId { get; set; }
            [ForeignKey(nameof(EstadoActualId))]
            public EstadoHerramienta EstadoActual { get; set; } = null!;
            // FK Opcional a Área (NULL si está en almacén general)
            public int? AreaId { get; set; }
        [ForeignKey(nameof(AreaId))] 
        public Area? Area { get; set; }
            [Required]
            [Column(TypeName = "nvarchar(20)")]
            public string Numero_Serie { get; set; } = string.Empty;
            public DateTime Fecha_Adquisicion { get; set; } = DateTime.Now;
            [Column(TypeName = "varchar(20)")]
            public string Marca { get; set; } = string.Empty;

        public ICollection<OrdenHerramienta> OrdenHerramientas { get; set; } = new List<OrdenHerramienta>();

        // Piezas que siguen prestadas (no devueltas). Requiere cargar OrdenHerramientas con Include.
        [NotMapped]
        public int CantidadPrestada => OrdenHerramientas
            .Where(oh => oh.Estado == EstadoPrestamo.Prestada)
            .Sum(oh => oh.Cantidad_Utilizada);

        // Piezas que se pueden prestar en este momento
        [NotMapped]
        public int CantidadDisponible => Math.Max(0, Cantidad - CantidadPrestada);

        // Indica si se puede prestar la cantidad pedida
        public bool PuedePrestar(int cantidad) => cantidad > 0 && cantidad <= CantidadDisponible;
       
    }

        public class CondicionHerramienta
        {
            [Key]
            public int Id { get; set; }
            [Required]
            [Column(TypeName = "varchar(20)")]
            public string Nombre { get; set; } = string.Empty;
            public ICollection<Herramienta> Herramientas { get; set; } = new List<Herramienta>();
    }

        public class EstadoHerramienta
        {
            [Key]
            public int Id { get; set; }
            [Required]
            [Column(TypeName = "varchar(20)")]
            public string Nombre { get; set; } = string.Empty;
        // Relación 1:N hacia Herramienta
        public ICollection<Herramienta> Herramientas { get; set; } = new List<Herramienta>();
    }
    
}
