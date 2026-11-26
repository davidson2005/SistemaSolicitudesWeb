using SistemaSolicitudesApplication.Common.Interfaces;
using SistemaSolicitudesCore.Entidades.Ordenes;
using SistemaSolicitudesCore.Entidades.Usuarios;

namespace SistemaSolicitudesApplication.Ordenes
{
    // Las órdenes que el usuario puede ver. Los jefes ven todas (la separación por ramo, Mantenimiento o Cómputo,
    // se agrega después); el técnico, solo las que tiene asignadas; el subdirector y Finanzas, las que están en su paso de
    // autorización o en las que ya tomaron una decisión; los demás roles, ninguna
    public static class OrdenesVisibles
    {
        public static IQueryable<OrdenDeTrabajo> Para(IAplicacionDbContext context, IUsuarioActual usuario)
        {
            var consulta = context.OrdenesDeTrabajo.AsQueryable();
            return usuario.Rol switch
            {
                Rol.SuperAdmin or Rol.JefeEjecutor or Rol.JefeOficina => consulta,
                Rol.Tecnico when usuario.Id is { } tecnicoId => consulta.Where(o => o.TecnicoIdAsignado == tecnicoId),
                Rol.SubdirAdmin => consulta.Where(o => o.Autorizacion == AutorizacionOrden.PorVoBo
                    || o.Decisiones.Any(d => d.Paso == AutorizacionOrden.PorVoBo)),
                Rol.Finanzas => consulta.Where(o => o.Autorizacion == AutorizacionOrden.PorPresupuesto
                    || o.Decisiones.Any(d => d.Paso == AutorizacionOrden.PorPresupuesto)),
                _ => consulta.Where(_ => false)
            };
        }
    }
}
