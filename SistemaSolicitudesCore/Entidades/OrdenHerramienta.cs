using System;
using System.Collections.Generic;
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
    }
}
