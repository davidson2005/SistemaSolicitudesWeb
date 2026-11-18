using System;
using System.Collections.Generic;
using System.Text;

namespace SistemaSolicitudesCore.Entidades.Usuarios
{
    public class Rol
    {
        // Valores de RolNombre. Son también el claim de rol del JWT, así que se usan en [Authorize]
        public const string SuperAdmin = "SUPER_ADMIN";
        public const string Tecnico = "TECNICO";
        public const string JefeEjecutor = "JEFE_EJECUTOR";
        public const string Solicitante = "SOLICITANTE";
        public const string JefeAreaSolicitante = "JEFE_AREA_SOLICITANTE";
        public const string JefeOficina = "JEFE_OFICINA";
        public const string SubdirAdmin = "SUBDIR_ADMIN";
        public const string Finanzas = "FINANZAS";

        public int Id { get; set; }
        public string RolNombre { get; set; } = string.Empty;

        public ICollection<Usuario>? Usuarios { get; set; } = new List<Usuario>();
    }
}
