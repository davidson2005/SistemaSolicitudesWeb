using System;
using System.Collections.Generic;
using System.Text;

namespace SistemaSolicitudesCore.Entidades.Usuarios
{
    public class Rol
    {
        public int Id { get; set; }
        public string RolNombre { get; set; } = string.Empty;

        public ICollection<Usuario>? Usuarios { get; set; } = new List<Usuario>();
    }
}
