using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using SistemaSolicitudesApplication.Common.Interfaces;
using SistemaSolicitudesCore.Entidades.Auditoria;
using SistemaSolicitudesCore.Entidades.Catalogos;
using SistemaSolicitudesCore.Entidades.Inventario;
using SistemaSolicitudesCore.Entidades.Ordenes;
using SistemaSolicitudesCore.Entidades.Solicitudes;
using SistemaSolicitudesCore.Entidades.Usuarios;

namespace SistemaSolicitudesInfrastructure.Data
{
    public class AplicacionDbContext : DbContext, IAplicacionDbContext
    {
        public AplicacionDbContext(DbContextOptions<AplicacionDbContext> options) : base(options)
        {
            
        }

        public DbSet<Usuario> Usuarios { get; set; }
        public DbSet<Rol> Roles { get; set; }
        public DbSet<Solicitud> Solicitudes { get; set; }
        public DbSet<OrdenDeTrabajo> OrdenesDeTrabajo { get; set; }
        public DbSet<Herramienta> Herramientas { get; set; }
        public DbSet<OrdenHerramienta> OrdenHerramientas { get; set; }
        public DbSet<Area> Areas { get; set; }
        public DbSet<Edificio> Edificios { get; set; }
        public DbSet<TipoServicio> TiposDeServicio { get; set; }
        public DbSet<Categoria> Categorias { get; set; }
        public DbSet<CondicionHerramienta> CondicionesHerramienta { get; set; }
        public DbSet<EstadoHerramienta> EstadosHerramienta { get; set; }
        public DbSet<Material> Materiales { get; set; }
        public DbSet<OrdenMaterial> OrdenMateriales { get; set; }
        public DbSet<MovimientoInventario> MovimientosInventario { get; set; }
        public DbSet<RegistroBitacora> Bitacora { get; set; }
        public DbSet<Dictamen> Dictamenes { get; set; }
        public DbSet<EvidenciaDictamen> EvidenciasDictamen { get; set; }

        public override async Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
        {
            try
            {
                return await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
            }
            // 2627/2601 = llave primaria o índice único duplicado; la capa de Aplicación no conoce SqlException
            catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2627 or 2601 })
            {
                throw new LlaveDuplicadaException(ex.Message, ex);
            }
        }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            // Cada entidad tiene su configuración en Data/Configuraciones/<Módulo>/<Entidad>Configuracion.cs
            // (llaves, tipos de columna, enums como texto, relaciones, índices y datos semilla)
            modelBuilder.ApplyConfigurationsFromAssembly(typeof(AplicacionDbContext).Assembly);
        }
    }
}
