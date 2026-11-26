using SistemaSolicitudesCore.Entidades.Usuarios;

namespace SistemaSolicitudesCore.Entidades.Ordenes
{
    // El diagnóstico del técnico: se emite una sola vez por orden y es evidencia de auditoría, así que
    // nunca se edita ni se borra (la base de datos lo impide con triggers)
    public class Dictamen
    {
        public const int MaximoFotos = 6;
        public const int MinimoFotos = 1;
        public const int MaximoBytesPorFoto = 5 * 1024 * 1024;
        public const int MaximoDiasEstimados = 365;

        // EF Core la usa al leer de la base; el código crea dictámenes con Crear
        private Dictamen() { }

        public static Dictamen Crear(int numControl, int tecnicoId, string descripcion, bool requiereCompra,
            decimal? costoEstimado, string? refacciones, DateTime fecha)
        {
            if (string.IsNullOrWhiteSpace(descripcion))
                throw new ArgumentException("La descripción del diagnóstico es requerida.", nameof(descripcion));
            if (requiereCompra && costoEstimado is not > 0)
                throw new ArgumentException("Si requiere compra, el costo estimado debe ser mayor a cero.", nameof(costoEstimado));

            return new Dictamen
            {
                Num_Control = numControl,
                TecnicoId = tecnicoId,
                Descripcion = descripcion.Trim(),
                RequiereCompra = requiereCompra,
                CostoEstimado = requiereCompra ? costoEstimado : null,
                Refacciones = string.IsNullOrWhiteSpace(refacciones) ? null : refacciones.Trim(),
                Fecha = fecha
            };
        }

        public int Id { get; private set; }

        public int Num_Control { get; private set; }
        public OrdenDeTrabajo Orden { get; set; } = null!;

        // El técnico asignado que lo emitió
        public int TecnicoId { get; private set; }
        public Usuario Tecnico { get; set; } = null!;

        public DateTime Fecha { get; private set; }

        public string Descripcion { get; private set; } = string.Empty;

        // Camino B: hay que comprar una refacción o contratar a un proveedor
        public bool RequiereCompra { get; private set; }
        public decimal? CostoEstimado { get; private set; }
        public string? Refacciones { get; private set; }

        public ICollection<EvidenciaDictamen> Evidencias { get; private set; } = new List<EvidenciaDictamen>();

        // Agrega una foto antes de guardar el dictamen; después ya no se puede
        public void AgregarEvidencia(string nombreArchivo, string tipoContenido, int tamano, string hashSha256, DateTime fecha)
        {
            if (Evidencias.Count >= MaximoFotos)
                throw new InvalidOperationException($"Un dictamen lleva como máximo {MaximoFotos} fotos.");
            Evidencias.Add(EvidenciaDictamen.Crear(nombreArchivo, tipoContenido, tamano, hashSha256, fecha));
        }
    }

    // Una foto del estado en que el técnico encontró el equipo. Solo se agrega: no se reemplaza ni se borra.
    // El hash SHA-256 permite demostrar en una auditoría que el archivo no cambió
    public class EvidenciaDictamen
    {
        private EvidenciaDictamen() { }

        internal static EvidenciaDictamen Crear(string nombreArchivo, string tipoContenido, int tamano, string hashSha256, DateTime fecha)
        {
            if (string.IsNullOrWhiteSpace(nombreArchivo)) throw new ArgumentException("El archivo es requerido.", nameof(nombreArchivo));
            if (tipoContenido is not ("image/jpeg" or "image/png"))
                throw new ArgumentException("Solo se aceptan fotos JPG o PNG.", nameof(tipoContenido));
            if (tamano is < 1 or > Dictamen.MaximoBytesPorFoto)
                throw new ArgumentException("El tamaño de la foto no es válido.", nameof(tamano));
            if (hashSha256.Length != 64) throw new ArgumentException("El hash debe ser SHA-256 en hexadecimal.", nameof(hashSha256));

            return new EvidenciaDictamen
            {
                NombreArchivo = nombreArchivo,
                TipoContenido = tipoContenido,
                Tamano = tamano,
                HashSha256 = hashSha256,
                Fecha = fecha
            };
        }

        public int Id { get; private set; }

        public int DictamenId { get; private set; }
        public Dictamen Dictamen { get; set; } = null!;

        // Nombre con el que se guardó en el almacén (lo genera el sistema, nunca el que manda el usuario)
        public string NombreArchivo { get; private set; } = string.Empty;

        // image/jpeg o image/png, según el contenido real del archivo
        public string TipoContenido { get; private set; } = string.Empty;

        public int Tamano { get; private set; }

        public string HashSha256 { get; private set; } = string.Empty;

        public DateTime Fecha { get; private set; }
    }
}
