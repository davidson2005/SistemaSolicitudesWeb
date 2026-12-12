using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using SistemaSolicitudesCore.Entidades.Auditoria;
using SistemaSolicitudesCore.Entidades.Catalogos;
using SistemaSolicitudesCore.Entidades.Inventario;
using SistemaSolicitudesCore.Entidades.Ordenes;
using SistemaSolicitudesCore.Entidades.Solicitudes;
using SistemaSolicitudesCore.Entidades.Usuarios;

namespace SistemaSolicitudesApplication.Common.Interfaces
{
    // Lo implementa AplicacionDbContext (Infrastructure). Los servicios dependen de esto y no del contexto de SQL Server
    public interface IAplicacionDbContext
    {
        DbSet<Usuario> Usuarios { get; }
        DbSet<Rol> Roles { get; }
        DbSet<Solicitud> Solicitudes { get; }
        DbSet<OrdenDeTrabajo> OrdenesDeTrabajo { get; }
        DbSet<Herramienta> Herramientas { get; }
        DbSet<OrdenHerramienta> OrdenHerramientas { get; }
        DbSet<Area> Areas { get; }
        DbSet<Edificio> Edificios { get; }
        DbSet<Lugar> Lugares { get; }
        DbSet<TipoServicio> TiposDeServicio { get; }
        DbSet<Categoria> Categorias { get; }
        DbSet<CondicionHerramienta> CondicionesHerramienta { get; }
        DbSet<EstadoHerramienta> EstadosHerramienta { get; }
        DbSet<Material> Materiales { get; }
        DbSet<OrdenMaterial> OrdenMateriales { get; }
        DbSet<MovimientoInventario> MovimientosInventario { get; }
        DbSet<Compra> Compras { get; }
        DbSet<CompraPartida> CompraPartidas { get; }
        DbSet<RegistroBitacora> Bitacora { get; }
        DbSet<Dictamen> Dictamenes { get; }
        DbSet<EvidenciaDictamen> EvidenciasDictamen { get; }
        DbSet<DecisionAutorizacion> DecisionesAutorizacion { get; }
        DbSet<CotizacionOrden> CotizacionesOrden { get; }
        DbSet<RestablecimientoContrasena> RestablecimientosContrasena { get; }
        DbSet<ProgresoDeAvisos> ProgresoAvisos { get; }

        // Para guardar varios cambios juntos o ninguno (por ejemplo una orden y su registro en la bitácora)
        DatabaseFacade Database { get; }

        // Lanza LlaveDuplicadaException si se viola una llave primaria o un índice único
        Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
    }

    // La Infrastructure traduce el error propio de la base de datos a esta excepción
    public class LlaveDuplicadaException : DbUpdateException
    {
        public LlaveDuplicadaException(string mensaje, Exception interna) : base(mensaje, interna) { }
    }

    // SQL Server eligió esta petición como víctima de un interbloqueo (error 1205): se deshizo entera y se puede reintentar
    public class InterbloqueoException : DbUpdateException
    {
        public InterbloqueoException(string mensaje, Exception interna) : base(mensaje, interna) { }
    }
}
