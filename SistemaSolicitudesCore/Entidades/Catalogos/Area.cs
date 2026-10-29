using System;
using System.Collections.Generic;
using System.Text;
using SistemaSolicitudesCore.Entidades.Inventario;
using SistemaSolicitudesCore.Entidades.Ordenes;
using SistemaSolicitudesCore.Entidades.Usuarios;

namespace SistemaSolicitudesCore.Entidades.Catalogos
{
    public class Area
    {
        public int Id { get; set; }

        public string Nombre { get; set; } = string.Empty;

        // Clave Foránea apuntando al Edificio (Opcional si hay áreas que no están en un edificio fijo)
        public int? EdificioId { get; set; }

        public Edificio? Edificio { get; set; }

        public ICollection<Usuario>? Usuarios { get; set; } = new List<Usuario>();
        public ICollection<OrdenDeTrabajo> OrdenesDeTrabajo { get; set; } = new List<OrdenDeTrabajo>();
        public ICollection<Herramienta> Herramientas { get; set; } = new List<Herramienta>();
    }
}
