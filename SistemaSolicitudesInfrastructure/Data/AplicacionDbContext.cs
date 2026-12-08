using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using SistemaSolicitudesApplication.Common;
using SistemaSolicitudesApplication.Common.Interfaces;
using SistemaSolicitudesCore.Entidades.Auditoria;
using SistemaSolicitudesCore.Entidades.Catalogos;
using SistemaSolicitudesCore.Entidades.Inventario;
using SistemaSolicitudesCore.Entidades.Ordenes;
using SistemaSolicitudesCore.Entidades.Solicitudes;
using SistemaSolicitudesCore.Entidades.Usuarios;

namespace SistemaSolicitudesInfrastructure.Data
{
    public class AplicacionDbContext : DbContext, IAplicacionDbContext, IPurgaBitacora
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
        public DbSet<Lugar> Lugares { get; set; }
        public DbSet<TipoServicio> TiposDeServicio { get; set; }
        public DbSet<Categoria> Categorias { get; set; }
        public DbSet<CondicionHerramienta> CondicionesHerramienta { get; set; }
        public DbSet<EstadoHerramienta> EstadosHerramienta { get; set; }
        public DbSet<Material> Materiales { get; set; }
        public DbSet<OrdenMaterial> OrdenMateriales { get; set; }
        public DbSet<MovimientoInventario> MovimientosInventario { get; set; }
        public DbSet<Compra> Compras { get; set; }
        public DbSet<CompraPartida> CompraPartidas { get; set; }
        public DbSet<RegistroBitacora> Bitacora { get; set; }
        public DbSet<Dictamen> Dictamenes { get; set; }
        public DbSet<EvidenciaDictamen> EvidenciasDictamen { get; set; }
        public DbSet<DecisionAutorizacion> DecisionesAutorizacion { get; set; }
        public DbSet<CotizacionOrden> CotizacionesOrden { get; set; }
        public DbSet<RestablecimientoContrasena> RestablecimientosContrasena { get; set; }
        public DbSet<ProgresoDeAvisos> ProgresoAvisos { get; set; }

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
            catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 1205 })
            {
                throw new InterbloqueoException(ex.Message, ex);
            }
        }

        // El procedimiento (migración PurgaBitacora) quita solo lo de más de 2 años y deja constancia en PurgasBitacora.
        // El interpolado se manda como parámetros, no como texto pegado a la consulta.
        // 50015 y 50018 = motivo vacío o largo; 50017 = el usuario ya no es un administrador activo (por ejemplo, lo
        // desactivaron entre la revisión del servicio y la llamada). La Aplicación no conoce SqlException
        public async Task<ResultadoServicio<int>> PurgarBitacoraAsync(int usuarioId, string motivo)
        {
            try
            {
                var filas = (await Database.SqlQuery<int>($"EXEC dbo.usp_PurgarBitacora {usuarioId}, {motivo}").ToListAsync()).Single();
                return ResultadoServicio<int>.Ok(filas);
            }
            catch (SqlException ex) when (ex.Number == 50017)
            {
                return ResultadoServicio<int>.Prohibido("Solo un administrador activo puede purgar la bitácora.");
            }
            catch (SqlException ex) when (ex.Number is 50015 or 50018)
            {
                return ResultadoServicio<int>.Invalido(ex.Message);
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
