using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using SistemaSolicitudesApplication.Common.Interfaces;
using System.Text.RegularExpressions;

namespace SistemaSolicitudesInfrastructure.Archivos
{
    // Guarda las fotos en una carpeta del servidor (Evidencias:Ruta de appsettings; por defecto "Evidencias" junto a la API),
    // fuera de wwwroot para que no se puedan pedir por URL. En producción conviene una ruta fuera de la carpeta de la
    // aplicación y con copia de seguridad
    public partial class AlmacenEvidenciasEnDisco : IAlmacenEvidencias
    {
        private readonly string _carpeta;

        public AlmacenEvidenciasEnDisco(IConfiguration configuracion, IHostEnvironment entorno)
        {
            var ruta = configuracion["Evidencias:Ruta"];
            _carpeta = Path.GetFullPath(Path.Combine(entorno.ContentRootPath, string.IsNullOrWhiteSpace(ruta) ? "Evidencias" : ruta));
            Directory.CreateDirectory(_carpeta);
        }

        // 32 caracteres hexadecimales y la extensión: solo los nombres que genera este almacén (evita rutas como "..\..\x")
        [GeneratedRegex("\\A[0-9a-f]{32}\\.(jpg|png|pdf)\\z")]
        private static partial Regex NombreValido();

        public async Task<string> GuardarAsync(byte[] contenido, string extension)
        {
            if (extension is not (".jpg" or ".png" or ".pdf"))
                throw new ArgumentException("Solo se guardan archivos .jpg, .png o .pdf.", nameof(extension));

            var nombre = Guid.NewGuid().ToString("N") + extension;
            var ruta = Path.Combine(_carpeta, nombre);
            var creado = false;
            try
            {
                // CreateNew: si el archivo ya existiera, falla en vez de reemplazarlo
                await using var archivo = new FileStream(ruta, FileMode.CreateNew, FileAccess.Write, FileShare.None);
                creado = true;
                await archivo.WriteAsync(contenido);
            }
            catch
            {
                // Si se cortó a la mitad queda un archivo parcial que nadie conoce: se borra para no dejar basura.
                // Solo si lo creó esta llamada: nunca se toca un archivo que ya existía
                if (creado)
                {
                    try { File.Delete(ruta); } catch { /* el error original es el que importa */ }
                }
                throw;
            }
            return nombre;
        }

        public Task<Stream?> AbrirAsync(string nombre)
        {
            if (!NombreValido().IsMatch(nombre)) return Task.FromResult<Stream?>(null);
            try
            {
                // Sin File.Exists antes: entre la comprobación y la apertura el archivo podría desaparecer
                Stream flujo = new FileStream(Path.Combine(_carpeta, nombre), FileMode.Open, FileAccess.Read, FileShare.Read);
                return Task.FromResult<Stream?>(flujo);
            }
            catch (FileNotFoundException)
            {
                return Task.FromResult<Stream?>(null);
            }
        }

        public Task DescartarAsync(string nombre)
        {
            if (NombreValido().IsMatch(nombre))
            {
                var ruta = Path.Combine(_carpeta, nombre);
                if (File.Exists(ruta)) File.Delete(ruta);
            }
            return Task.CompletedTask;
        }
    }
}
