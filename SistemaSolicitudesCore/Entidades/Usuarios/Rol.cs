using System;
using System.Collections.Generic;
using System.Text;

namespace SistemaSolicitudesCore.Entidades.Usuarios
{
    public class Rol
    {
        // Valores de RolNombre. Son también el claim de rol del JWT, así que se usan en [Authorize]
        public const string Administrador = "Administrador";
        public const string Tecnico = "Tecnico";
        public const string Encargado = "Encargado";
        public const string Solicitante = "Solicitante";

        public int Id { get; set; }
        public string RolNombre { get; set; } = string.Empty;

        public ICollection<Usuario>? Usuarios { get; set; } = new List<Usuario>();
    }
}
