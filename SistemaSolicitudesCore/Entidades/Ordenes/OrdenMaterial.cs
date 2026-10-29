using System;
using System.Collections.Generic;
using System.Text;
using SistemaSolicitudesCore.Entidades.Inventario;

namespace SistemaSolicitudesCore.Entidades.Ordenes
{
    public class OrdenMaterial
    {
        // Clave Foránea hacia OrdenDeTrabajo (Parte 1 de la PK compuesta)
        public int Num_Control { get; set; }

        public OrdenDeTrabajo OrdenDeTrabajo { get; set; } = null!;

        // Clave Foránea hacia Material (Parte 2 de la PK compuesta)
        public int MaterialId { get; set; }

        public Material Material { get; set; } = null!;

        // Atributo propio de la relación
        public int Cantidad_Utilizada { get; set; }
    }
}
