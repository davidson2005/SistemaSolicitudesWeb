using SistemaSolicitudesCore.Entidades.Usuarios;

namespace SistemaSolicitudesCore.Entidades.Ordenes
{
    // La cotización que Finanzas sube al autorizar el gasto. Una por orden; evidencia de auditoría: no se reemplaza ni se borra.
    // El hash SHA-256 permite demostrar en una auditoría que el archivo no cambió
    public class CotizacionOrden
    {
        public const int MaximoBytes = 5 * 1024 * 1024;

        // EF Core la usa al leer de la base; el código crea cotizaciones con Crear
        private CotizacionOrden() { }

        public static CotizacionOrden Crear(int numControl, int usuarioId, string nombreArchivo, string tipoContenido,
            int tamano, string hashSha256, DateTime fecha)
        {
            if (string.IsNullOrWhiteSpace(nombreArchivo)) throw new ArgumentException("El archivo es requerido.", nameof(nombreArchivo));
            if (tipoContenido is not ("application/pdf" or "image/jpeg" or "image/png"))
                throw new ArgumentException("Solo se aceptan cotizaciones en PDF, JPG o PNG.", nameof(tipoContenido));
            if (tamano is < 1 or > MaximoBytes)
                throw new ArgumentException("El tamaño de la cotización no es válido.", nameof(tamano));
            if (hashSha256.Length != 64) throw new ArgumentException("El hash debe ser SHA-256 en hexadecimal.", nameof(hashSha256));

            return new CotizacionOrden
            {
                Num_Control = numControl,
                UsuarioId = usuarioId,
                NombreArchivo = nombreArchivo,
                TipoContenido = tipoContenido,
                Tamano = tamano,
                HashSha256 = hashSha256,
                Fecha = fecha
            };
        }

        public int Id { get; private set; }

        public int Num_Control { get; private set; }
        public OrdenDeTrabajo Orden { get; set; } = null!;

        // Quien la subió (Finanzas)
        public int UsuarioId { get; private set; }
        public Usuario Usuario { get; set; } = null!;

        // Nombre con el que se guardó en el almacén (lo genera el sistema, nunca el que manda el usuario)
        public string NombreArchivo { get; private set; } = string.Empty;

        // application/pdf, image/jpeg o image/png, según el contenido real del archivo
        public string TipoContenido { get; private set; } = string.Empty;

        public int Tamano { get; private set; }

        public string HashSha256 { get; private set; } = string.Empty;

        public DateTime Fecha { get; private set; }
    }
}
