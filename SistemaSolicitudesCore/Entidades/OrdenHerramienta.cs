using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Text;

namespace SistemaSolicitudesCore.Entidades
{
    public class OrdenHerramienta
    {
        // Clave Foránea hacia OrdenDeTrabajo (Parte 1 de la PK compuesta)
        public int Num_Control { get; set; }

        [ForeignKey(nameof(Num_Control))]
        public OrdenDeTrabajo OrdenDeTrabajo { get; set; } = null!;

        // Clave Foránea hacia Herramienta (Parte 2 de la PK compuesta)
        public int Cod_Herramientas { get; set; }

        [ForeignKey(nameof(Cod_Herramientas))]
        public Herramienta Herramienta { get; set; } = null!;

        // Atributo propio de la relación
        public int Cantidad_Utilizada { get; set; }

        // Datos del préstamo
        // Técnico (Usuario) que tiene la herramienta
        public int TecnicoId { get; set; }

        [ForeignKey(nameof(TecnicoId))]
        public Usuario Tecnico { get; set; } = null!;

        public DateTime FechaPrestamo { get; set; } = DateTime.Now;

        // NULL mientras no se haya devuelto
        public DateTime? FechaDevolucion { get; set; }

        public EstadoPrestamo Estado { get; set; } = EstadoPrestamo.Prestada;

        [StringLength(200)]
        [Column(TypeName = "nvarchar(200)")]
        public string? Observaciones { get; set; } // Ej. "Se devolvió con la punta dañada" / Opcional
    }

    public enum EstadoPrestamo
    {
        Prestada = 1,   // El técnico todavía la tiene
        Devuelta = 2,   // Se regresó al almacén
        Perdida = 3,    // El técnico reportó que se perdió
        Cobrada = 4     // Se perdió y ya se cobró al responsable
    }
}
