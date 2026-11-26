namespace SistemaSolicitudesApplication.Common.Interfaces
{
    // Dónde se guardan las fotos de evidencia y las cotizaciones. Lo implementa Infrastructure (hoy, una carpeta del servidor de la API).
    // Los archivos no se sirven por URL directa: solo se leen a través de un servicio que revisa permisos.
    // No hay forma de reemplazar un archivo: cada foto se guarda con un nombre nuevo generado por el sistema
    public interface IAlmacenEvidencias
    {
        // Guarda el contenido con un nombre nuevo (GUID más la extensión ".jpg", ".png" o ".pdf") y lo devuelve
        Task<string> GuardarAsync(byte[] contenido, string extension);

        // Null si el archivo no existe o el nombre no es uno generado por GuardarAsync
        Task<Stream?> AbrirAsync(string nombre);

        // Solo para deshacer lo guardado cuando falla el registro en la base; ningún endpoint la expone
        Task DescartarAsync(string nombre);
    }
}
