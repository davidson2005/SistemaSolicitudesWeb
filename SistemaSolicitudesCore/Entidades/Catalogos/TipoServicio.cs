using System;
using System.Collections.Generic;
using System.Text;

namespace SistemaSolicitudesCore.Entidades
{
    public class TipoServicio
    {
        public int Id { get; set; }

        public string Nombre { get; set; } = string.Empty;

        public bool Activo { get; set; } = true;

        public ICollection<OrdenDeTrabajo> OrdenesDeTrabajo { get; set; } = new List<OrdenDeTrabajo>();
    }
}
