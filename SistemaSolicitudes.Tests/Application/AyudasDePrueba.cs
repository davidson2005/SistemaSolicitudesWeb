using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using SistemaSolicitudesApplication.Common.Interfaces;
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
}
