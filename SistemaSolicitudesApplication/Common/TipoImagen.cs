namespace SistemaSolicitudesApplication.Common
{
    // Reconoce JPG y PNG por su estructura, nunca por la extensión ni por el tipo que declara el navegador, que cualquiera
    // puede falsear. El PNG debe traer su cabecera y terminar exactamente en su fragmento final; el JPEG, empezar como tal
    // y traer su marcador de fin.
    // shortcut: no decodifica los píxeles (no hay librería de imágenes en el proyecto), así que un archivo malicioso
    // puede cumplir las firmas con basura en medio. Por eso las fotos se sirven siempre con el tipo detectado y
    // X-Content-Type-Options: nosniff, y nunca como HTML. Si se agrega una librería de imágenes, decodificar aquí
    public static class TipoImagen
    {
        private static readonly byte[] FirmaPng = { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };
        // Último fragmento de todo PNG: longitud 0, "IEND" y su CRC fijo
        private static readonly byte[] FinPng = { 0x00, 0x00, 0x00, 0x00, 0x49, 0x45, 0x4E, 0x44, 0xAE, 0x42, 0x60, 0x82 };

        public static (string Tipo, string Extension)? Detectar(byte[] datos)
        {
            if (EsPng(datos)) return ("image/png", ".png");
            if (EsJpeg(datos)) return ("image/jpeg", ".jpg");
            return null;
        }

        // Firma de 8 bytes, primer fragmento "IHDR" (de 13 bytes de datos) y termina con el fragmento IEND
        private static bool EsPng(byte[] d)
        {
            if (d.Length < FirmaPng.Length + 25 + FinPng.Length) return false;
            if (!d.AsSpan(0, FirmaPng.Length).SequenceEqual(FirmaPng)) return false;
            // bytes 8-11: longitud del primer fragmento (13); bytes 12-15: su nombre
            var longitudIhdr = (d[8] << 24) | (d[9] << 16) | (d[10] << 8) | d[11];
            if (longitudIhdr != 13 || d[12] != 0x49 || d[13] != 0x48 || d[14] != 0x44 || d[15] != 0x52) return false;
            return d.AsSpan(d.Length - FinPng.Length).SequenceEqual(FinPng);
        }

        // Empieza con FF D8 FF y trae un marcador de fin FF D9. Se acepta que haya datos después de ese marcador porque
        // algunos teléfonos los agregan (las "fotos en movimiento" de Samsung y Google guardan un video tras la imagen);
        // lo que se sirva nunca se interpreta como otra cosa que imagen (tipo fijo y nosniff)
        private static bool EsJpeg(byte[] d)
        {
            if (d.Length < 4 || d[0] != 0xFF || d[1] != 0xD8 || d[2] != 0xFF) return false;
            return d.AsSpan(3).IndexOf(new byte[] { 0xFF, 0xD9 }) >= 0;
        }
    }
}
