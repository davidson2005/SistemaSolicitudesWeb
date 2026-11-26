using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using SistemaSolicitudesApplication.Common.Interfaces;
using SistemaSolicitudesCore.Entidades.Inventario;
using SistemaSolicitudesCore.Entidades.Ordenes;
using SistemaSolicitudesInfrastructure.Data;

namespace SistemaSolicitudes.Tests.Application
{
    // Piezas compartidas por las pruebas de la autorización de gastos
    internal sealed class UsuarioDePrueba(int? id, string? rol) : IUsuarioActual
    {
        public int? Id { get; } = id;
        public string? Rol { get; } = rol;
    }

    // Reloj fijo en UTC para que la fecha de las decisiones y de la bitácora sea exacta
    internal sealed class RelojDePrueba : TimeProvider
    {
        public static readonly DateTime Ahora = new(2026, 11, 25, 10, 30, 0);
        public override DateTimeOffset GetUtcNow() => new(Ahora, TimeSpan.Zero);
        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
    }

    // Almacén en memoria: guarda los bytes con un nombre nuevo y permite ver qué archivos quedaron
    internal sealed class AlmacenDePrueba : IAlmacenEvidencias
    {
        public Dictionary<string, byte[]> Archivos { get; } = new();

        public Task<string> GuardarAsync(byte[] contenido, string extension)
        {
            var nombre = Guid.NewGuid().ToString("N") + extension;
            Archivos[nombre] = contenido;
            return Task.FromResult(nombre);
        }

        public Task<Stream?> AbrirAsync(string nombre) =>
            Task.FromResult<Stream?>(Archivos.TryGetValue(nombre, out var datos) ? new MemoryStream(datos) : null);

        public Task DescartarAsync(string nombre)
        {
            Archivos.Remove(nombre);
            return Task.CompletedTask;
        }
    }

    // Contexto que, una vez armado el escenario, falla al guardar con la excepción que se le indique
    internal sealed class ContextoQueFalla(DbContextOptions<AplicacionDbContext> opciones) : AplicacionDbContext(opciones)
    {
        public Exception? Falla { get; set; }

        public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default) =>
            Falla is null ? base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken) : throw Falla;
    }

    internal static class BaseDePrueba
    {
        // La base en memoria no admite transacciones: se ignora el aviso para que CrearAsync pueda abrir la suya
        public static DbContextOptions<AplicacionDbContext> Opciones() =>
            new DbContextOptionsBuilder<AplicacionDbContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString())
                .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))
                .Options;

        public static AplicacionDbContext Nueva() => new(Opciones());
    }

    // Archivos mínimos que cada formato reconoce por su contenido
    internal static class ArchivosDePrueba
    {
        public static byte[] Pdf() => "%PDF-1.4\n1 0 obj<<>>endobj\n%%EOF\n"u8.ToArray();

        public static byte[] Jpg() => [0xFF, 0xD8, 0xFF, 0xE0, .. new byte[100], 0xFF, 0xD9];

        // Firma, fragmento IHDR de 13 bytes con su CRC y el fragmento IEND final
        public static byte[] Png() =>
        [
            0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A,
            0x00, 0x00, 0x00, 0x0D, 0x49, 0x48, 0x44, 0x52, .. new byte[13], 0x00, 0x00, 0x00, 0x00,
            0x00, 0x00, 0x00, 0x00, 0x49, 0x45, 0x4E, 0x44, 0xAE, 0x42, 0x60, 0x82
        ];

        public static byte[] Html() => "<html><script>alert(1)</script></html>"u8.ToArray();
    }

    // Las pruebas necesitan órdenes en cualquier estado, pero la entidad solo cambia con sus métodos (a propósito: así ningún
    // servicio puede dejarla en un estado imposible). Esta clase se llena como un inicializador y se convierte en la entidad
    // por reflexión; solo existe en las pruebas, nunca en el código de la aplicación
    internal sealed class OrdenDePrueba
    {
        public int Num_control { get; set; }
        public string Folio_Solicitud { get; set; } = string.Empty;
        public int TipoServicioId { get; set; }
        public int? TecnicoIdAsignado { get; set; }
        public DateTime FechaRealizacion { get; set; }
        public string TrabajoARealizar { get; set; } = string.Empty;
        public string? TrabajoRealizado { get; set; }
        public TipoEjecucion Ejecucion { get; set; } = TipoEjecucion.Interno;
        public string? ProveedorExterno { get; set; }
        public int? AprobadoPorId { get; set; }
        public DateTime? FechaAprobacion { get; set; }
        public DateTime? FechaVerificacion { get; set; }
        public int? UsuarioId_Verificador { get; set; }
        public GestionMantenimiento TipoGestion { get; set; }
        public EstadoOrden Estado { get; set; } = EstadoOrden.Asignada;
        public ProgramaMantenimiento? Programa { get; set; }
        public PrioridadOrden Prioridad { get; set; } = PrioridadOrden.Normal;
        public AutorizacionOrden Autorizacion { get; set; } = AutorizacionOrden.NoRequiere;
        public int? DiasEstimados { get; set; }
        public string? Partida { get; set; }
        public decimal? MontoAutorizado { get; set; }

        public static implicit operator OrdenDeTrabajo(OrdenDePrueba o)
        {
            var orden = (OrdenDeTrabajo)Activator.CreateInstance(typeof(OrdenDeTrabajo), nonPublic: true)!;
            foreach (var propiedad in typeof(OrdenDePrueba).GetProperties())
                Fijar(orden, propiedad.Name, propiedad.GetValue(o));
            return orden;
        }

        // Cambia una propiedad de una orden ya creada (por ejemplo para simular que otra petición la movió)
        public static void Fijar(OrdenDeTrabajo orden, string propiedad, object? valor) =>
            typeof(OrdenDeTrabajo).GetProperty(propiedad)!.GetSetMethod(nonPublic: true)!.Invoke(orden, [valor]);
    }

    // Igual que OrdenDePrueba: el material y sus líneas en una orden ya no tienen setters públicos (el saldo solo baja con
    // Descontar), pero las pruebas necesitan partir de cualquier saldo. Solo existen en las pruebas
    internal sealed class MaterialDePrueba
    {
        public int Id { get; set; }
        public string Codigo { get; set; } = string.Empty;
        public string Nombre { get; set; } = string.Empty;
        public string UnidadMedida { get; set; } = string.Empty;
        public int CantidadDisponible { get; set; }
        public int CantidadMinima { get; set; }
        public int? CategoriaId { get; set; }

        public static implicit operator Material(MaterialDePrueba m) => ReflejoDePrueba.Crear<Material>(m);
    }

    internal sealed class OrdenMaterialDePrueba
    {
        public int Num_Control { get; set; }
        public int MaterialId { get; set; }
        public int Cantidad_Utilizada { get; set; }

        public static implicit operator OrdenMaterial(OrdenMaterialDePrueba m) => ReflejoDePrueba.Crear<OrdenMaterial>(m);
    }

    internal static class ReflejoDePrueba
    {
        // Crea la entidad por su constructor privado y le copia las propiedades del mismo nombre, aunque tengan setter privado
        public static T Crear<T>(object origen)
        {
            var entidad = (T)Activator.CreateInstance(typeof(T), nonPublic: true)!;
            foreach (var propiedad in origen.GetType().GetProperties())
                typeof(T).GetProperty(propiedad.Name)!.GetSetMethod(nonPublic: true)!.Invoke(entidad, [propiedad.GetValue(origen)]);
            return entidad;
        }
    }
}
