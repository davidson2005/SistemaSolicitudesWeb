using System;
using System.Collections.Generic;
using System.Text;
using SistemaSolicitudesCore.Entidades.Ordenes;

namespace SistemaSolicitudesCore.Entidades.Catalogos
{
    public class TipoServicio
    {
        public int Id { get; set; }

        public string Nombre { get; set; } = string.Empty;

        public bool Activo { get; set; } = true;

        public ICollection<OrdenDeTrabajo> OrdenesDeTrabajo { get; set; } = new List<OrdenDeTrabajo>();
    }
}
