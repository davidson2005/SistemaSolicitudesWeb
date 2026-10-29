using System;
using System.Collections.Generic;
using System.Linq.Expressions;
using System.Text;
using SistemaSolicitudesCore.Entidades.Inventario;
using SistemaSolicitudesCore.Entidades.Usuarios;

namespace SistemaSolicitudesCore.Entidades.Ordenes
{
    public class OrdenHerramienta
    {
        // Clave Foránea hacia OrdenDeTrabajo (Parte 1 de la PK compuesta)
        public int Num_Control { get; set; }

        public OrdenDeTrabajo OrdenDeTrabajo { get; set; } = null!;

        // Clave Foránea hacia Herramienta (Parte 2 de la PK compuesta)
        public int Cod_Herramientas { get; set; }

        public Herramienta Herramienta { get; set; } = null!;

        // Atributo propio de la relación
        public int Cantidad_Utilizada { get; set; }

        // Datos del préstamo
        // Técnico (Usuario) que tiene la herramienta
        public int TecnicoId { get; set; }

        public Usuario Tecnico { get; set; } = null!;

        // La fija quien registra el préstamo (con TimeProvider, no DateTime.Now)
        public required DateTime FechaPrestamo { get; set; }

        // NULL mientras no se haya devuelto
        public DateTime? FechaDevolucion { get; set; }

        public EstadoPrestamo Estado { get; set; } = EstadoPrestamo.Prestada;

        public string? Observaciones { get; set; } // Ej. "Se devolvió con la punta dañada" / Opcional

        // El técnico todavía tiene la herramienta. Es una expresión para que EF la traduzca a SQL
        public static readonly Expression<Func<OrdenHerramienta, bool>> SigueSinDevolver =
            oh => oh.Estado == EstadoPrestamo.Prestada;
    }

    public enum EstadoPrestamo
    {
        Prestada = 1,   // El técnico todavía la tiene
        Devuelta = 2,   // Se regresó al almacén
        Perdida = 3,    // El técnico reportó que se perdió
        Cobrada = 4     // Se perdió y ya se cobró al responsable
    }
}
