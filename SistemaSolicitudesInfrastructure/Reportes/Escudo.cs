using System.Reflection;

namespace SistemaSolicitudesInfrastructure.Reportes
{
    // El escudo de la institución, incrustado en el ensamblado (Reportes\Escudo.jpg) para el encabezado de los PDF: no depende de ninguna
    // carpeta del servidor
    internal static class Escudo
    {
        private static readonly Lazy<byte[]> Datos = new(() =>
        {
            using var flujo = Assembly.GetExecutingAssembly().GetManifestResourceStream("SistemaSolicitudesInfrastructure.Reportes.Escudo.jpg")
                ?? throw new InvalidOperationException("Falta el recurso incrustado Reportes\\Escudo.jpg.");
            using var memoria = new MemoryStream();
            flujo.CopyTo(memoria);
            return memoria.ToArray();
        });

        public static byte[] Bytes => Datos.Value;
    }
}
