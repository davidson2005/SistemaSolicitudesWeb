using System;
using System.Collections.Generic;
using System.Text;
using SistemaSolicitudesCore.Entidades.Inventario;

namespace SistemaSolicitudesCore.Entidades.Ordenes
{
    // El material de una orden: cuánto de cada pieza del almacén se gastó. Solo crece con Sumar (nunca baja ni se pisa)
    public class OrdenMaterial
    {
        // EF Core la usa al leer de la base; el código crea líneas con Crear
        private OrdenMaterial() { }

        public static OrdenMaterial Crear(int numControl, int materialId, int cantidad)
        {
            if (cantidad <= 0) throw new ArgumentOutOfRangeException(nameof(cantidad), "La cantidad debe ser mayor a cero.");

            return new OrdenMaterial { Num_Control = numControl, MaterialId = materialId, Cantidad_Utilizada = cantidad };
        }

        // Clave Foránea hacia OrdenDeTrabajo (Parte 1 de la PK compuesta)
        public int Num_Control { get; private set; }

        public OrdenDeTrabajo OrdenDeTrabajo { get; private set; } = null!;

        // Clave Foránea hacia Material (Parte 2 de la PK compuesta)
        public int MaterialId { get; private set; }

        public Material Material { get; private set; } = null!;

        // Atributo propio de la relación
        public int Cantidad_Utilizada { get; private set; }

        // Si la orden ya tenía una línea de ese material, se suma en vez de chocar con la llave primaria
        public void Sumar(int cantidad)
        {
            if (cantidad <= 0) throw new ArgumentOutOfRangeException(nameof(cantidad), "La cantidad debe ser mayor a cero.");

            Cantidad_Utilizada = checked(Cantidad_Utilizada + cantidad);
        }
    }
}
