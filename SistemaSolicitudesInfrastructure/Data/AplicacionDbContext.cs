using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Text;
using SistemaSolicitudesCore.Entidades;

namespace SistemaSolicitudesInfrastructure.Data
{
    public class AplicacionDbContext : DbContext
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
        public DbSet<CondicionHerramienta> CondicionesHerramienta { get; set; }
        public DbSet<EstadoHerramienta> EstadosHerramienta { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            // ==========================================
            // 1. CONVERSIÓN DE ENUMS A NVARCHAR (STRINGS)
            // ==========================================
            modelBuilder.Entity<Solicitud>()
                .Property(s => s.Estado)
                .HasConversion<string>()
                .HasColumnType("nvarchar(20)");

            modelBuilder.Entity<OrdenDeTrabajo>()
                .Property(o => o.Estado)
                .HasConversion<string>()
                .HasColumnType("nvarchar(25)");

            modelBuilder.Entity<OrdenDeTrabajo>()
                .Property(o => o.TipoGestion)
                .HasConversion<string>()
                .HasColumnType("nvarchar(20)");

            // ==========================================
            // 2. CONFIGURACIÓN ENTIDAD PUENTE (N:M)
            // ==========================================
            modelBuilder.Entity<OrdenHerramienta>()
                .HasKey(oh => new { oh.Num_Control, oh.Cod_Herramientas });

            modelBuilder.Entity<OrdenHerramienta>()
                .HasOne(oh => oh.OrdenDeTrabajo)
                .WithMany(o => o.OrdenHerramientas)
                .HasForeignKey(oh => oh.Num_Control)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<OrdenHerramienta>()
                .HasOne(oh => oh.Herramienta)
                .WithMany(h => h.OrdenHerramientas)
                .HasForeignKey(oh => oh.Cod_Herramientas)
                .OnDelete(DeleteBehavior.Restrict);

            // ==========================================
            // 3. MAPEO EXPLÍCITO DE RELACIONES A USUARIO
            // ==========================================

            // OrdenDeTrabajo -> Técnico Asignado
            modelBuilder.Entity<OrdenDeTrabajo>()
                .HasOne(o => o.TecnicoAsignado)
                .WithMany(u => u.OrdenesComoTecnico) // Mapea explícitamente a su colección en Usuario
                .HasForeignKey(o => o.TecnicoIdAsignado)
                .OnDelete(DeleteBehavior.Restrict);

            // OrdenDeTrabajo -> Usuario Verificador
            modelBuilder.Entity<OrdenDeTrabajo>()
                .HasOne(o => o.Usuario_Verificador)
                .WithMany(u => u.OrdenesComoVerificador) // Mapea explícitamente a su colección en Usuario
                .HasForeignKey(o => o.UsuarioId_Verificador)
                .OnDelete(DeleteBehavior.Restrict);

            // Solicitud -> Usuario Solicitante
            modelBuilder.Entity<Solicitud>()
                .HasOne(s => s.Usuario_Solicitante)
                .WithMany(u => u.SolicitudesCreadas) // Mapea explícitamente a su colección en Usuario
                .HasForeignKey(s => s.UsuarioId_Solicitante)
                .OnDelete(DeleteBehavior.Restrict);

            // Solicitud -> OrdenDeTrabajo (Evita el borrado en cascada múltiple en SQL Server)
            modelBuilder.Entity<OrdenDeTrabajo>()
                .HasOne(o => o.Solicitud)
                .WithMany(s => s.OrdenesDeTrabajo)
                .HasForeignKey(o => o.Folio_Solicitud)
                .OnDelete(DeleteBehavior.Restrict);

            // ==========================================
            // 4. ÍNDICES ÚNICOS
            // ==========================================
            modelBuilder.Entity<Usuario>()
                .HasIndex(u => u.Correo)
                .IsUnique();

        }
    }
}
