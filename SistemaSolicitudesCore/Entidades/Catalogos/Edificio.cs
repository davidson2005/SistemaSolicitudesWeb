using System;
using System.Collections.Generic;
using System.Text;

namespace SistemaSolicitudesCore.Entidades.Catalogos
{
     public class Edificio
    {
        public int Id { get; set; }

        public string Nombre { get; set; } = string.Empty; // Ej. "Edificio A", "Unidad Docente 1", "Laboratorios"

        public string? Ubicacion { get; set; } // Ej. "Campus Principal - Lado Norte" / Opcional

        public string? Descripcion { get; set; } // Ej. "Aulas de Sistemas y Cómputo" / Opcional
        public ICollection<Area> Areas { get; set; } = new List<Area>();
        public ICollection<Lugar> Lugares { get; set; } = new List<Lugar>();
    }
}
