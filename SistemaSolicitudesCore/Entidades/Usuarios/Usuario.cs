using System;
using System.Collections.Generic;
using System.Text;
using SistemaSolicitudesCore.Entidades.Catalogos;
using SistemaSolicitudesCore.Entidades.Inventario;
using SistemaSolicitudesCore.Entidades.Ordenes;
using SistemaSolicitudesCore.Entidades.Solicitudes;

namespace SistemaSolicitudesCore.Entidades.Usuarios
{
    public class Usuario
    {
        public int Id { get; set; }
        public string Nombre { get; set; } = string.Empty;
        public string Apellido { get; set; } = string.Empty;
        public string Correo { get; set; } = string.Empty;
        public string Contrasena { get; set; } = string.Empty;
        public bool activo { get; set; } = true;
        // La fija quien da de alta al usuario (con TimeProvider, no DateTime.Now)
        public required DateTime FechaCreacion { get; set; }
        public int RolId { get; set; }
        public Rol? Rol { get; set; }

        // Área a la que pertenece el usuario (opcional)
        public int? AreaId { get; set; }
        public Area? Area { get; set; }

        public ICollection<Solicitud> SolicitudesCreadas { get; set; } = new List<Solicitud>();
        public ICollection<OrdenDeTrabajo> OrdenesComoTecnico { get; set; } = new List<OrdenDeTrabajo>();
        public ICollection<OrdenDeTrabajo> OrdenesComoVerificador { get; set; } = new List<OrdenDeTrabajo>();
        public ICollection<OrdenDeTrabajo> OrdenesComoAprobador { get; set; } = new List<OrdenDeTrabajo>();
        public ICollection<OrdenHerramienta> HerramientasPrestadas { get; set; } = new List<OrdenHerramienta>();
        public ICollection<MovimientoInventario> MovimientosInventario { get; set; } = new List<MovimientoInventario>();
    }
}
