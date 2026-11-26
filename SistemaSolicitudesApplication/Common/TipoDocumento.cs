namespace SistemaSolicitudesApplication.Common
{
    // Reconoce PDF, JPG y PNG por su contenido, nunca por la extensión ni por el tipo que declara el navegador.
    // El PDF debe empezar con "%PDF-" y traer "%%EOF" en el último kilobyte; las imágenes se reconocen con TipoImagen.
    // shortcut: no analiza la estructura del PDF (puede traer scripts o archivos incrustados), por eso se sirve siempre como
    // descarga, con el tipo detectado y X-Content-Type-Options: nosniff, y nunca como HTML. Si se agrega una librería de
    // PDF, validar aquí
    public static class TipoDocumento
    {
        private static readonly byte[] InicioPdf = "%PDF-"u8.ToArray();
        private static readonly byte[] FinPdf = "%%EOF"u8.ToArray();
        private const int VentanaFinPdf = 1024;

        public static (string Tipo, string Extension)? Detectar(byte[] datos)
        {
            if (EsPdf(datos)) return ("application/pdf", ".pdf");
            return TipoImagen.Detectar(datos);
        }

        private static bool EsPdf(byte[] d)
        {
            if (d.Length < InicioPdf.Length + FinPdf.Length) return false;
            if (!d.AsSpan(0, InicioPdf.Length).SequenceEqual(InicioPdf)) return false;
            var cola = d.AsSpan(Math.Max(InicioPdf.Length, d.Length - VentanaFinPdf));
            return cola.IndexOf(FinPdf) >= 0;
        }
    }
}
