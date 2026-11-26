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

        // Árbol de áreas: NULL = área raíz (dirección, subdirección...)
        public int? AreaPadreId { get; set; }
        public Area? AreaPadre { get; set; }
        public ICollection<Area> Subareas { get; set; } = new List<Area>();

        // Jefe del área: aprueba las solicitudes de su personal
        public int? JefeId { get; set; }
        public Usuario? Jefe { get; set; }

        public ICollection<Usuario>? Usuarios { get; set; } = new List<Usuario>();
        public ICollection<Herramienta> Herramientas { get; set; } = new List<Herramienta>();
    }
}
