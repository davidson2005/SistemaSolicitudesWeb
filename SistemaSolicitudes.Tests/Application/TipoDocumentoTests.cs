using SistemaSolicitudesApplication.Common;

namespace SistemaSolicitudes.Tests.Application
{
    public class TipoDocumentoTests
    {
        [Fact]
        public void ReconoceUnPdf()
        {
            var tipo = TipoDocumento.Detectar(ArchivosDePrueba.Pdf());

            Assert.Equal(("application/pdf", ".pdf"), tipo);
        }

        [Fact]
        public void ReconoceUnPdfMinimoDeSoloLosMarcadores()
        {
            Assert.Equal(("application/pdf", ".pdf"), TipoDocumento.Detectar("%PDF-%%EOF"u8.ToArray()));
        }

        [Fact]
        public void ReconoceJpgYPngPorSuContenido()
        {
            Assert.Equal(("image/jpeg", ".jpg"), TipoDocumento.Detectar(ArchivosDePrueba.Jpg()));
            Assert.Equal(("image/png", ".png"), TipoDocumento.Detectar(ArchivosDePrueba.Png()));
        }

        [Fact]
        public void PdfSinMarcadorDeFinNoSeAcepta()
        {
            Assert.Null(TipoDocumento.Detectar("%PDF-1.4\n1 0 obj<<>>endobj\n"u8.ToArray()));
        }

        [Fact]
        public void PdfConElMarcadorDeFinLejosDelFinalNoSeAcepta()
        {
            // "%%EOF" al principio y más de un kilobyte de relleno después
            byte[] datos = [.. "%PDF-%%EOF"u8.ToArray(), .. new byte[2000]];

            Assert.Null(TipoDocumento.Detectar(datos));
        }

        [Fact]
        public void PdfConElMarcadorDeFinEnElUltimoKilobyteSeAcepta()
        {
            byte[] datos = [.. "%PDF-"u8.ToArray(), .. new byte[2000], .. "%%EOF"u8.ToArray()];

            Assert.Equal(("application/pdf", ".pdf"), TipoDocumento.Detectar(datos));
        }

        [Fact]
        public void ArchivoQueNoEmpiezaComoPdfNoSeAcepta()
        {
            Assert.Null(TipoDocumento.Detectar(" %PDF-1.4\n%%EOF"u8.ToArray()));
        }

        [Fact]
        public void HtmlConExtensionPdfNoSeAcepta()
        {
            Assert.Null(TipoDocumento.Detectar(ArchivosDePrueba.Html()));
        }

        [Fact]
        public void VacioYMuyCortoNoSeAceptan()
        {
            Assert.Null(TipoDocumento.Detectar([]));
            Assert.Null(TipoDocumento.Detectar("%PDF-"u8.ToArray()));
        }
    }
}
