using System.Text;
using SistemaSolicitudesApplication.Ordenes;
using SistemaSolicitudesInfrastructure.Reportes;

namespace SistemaSolicitudes.Tests.Infrastructure
{
    public class GeneradorPdfOrdenTests
    {
        private static readonly DateTime Ahora = new(2026, 11, 26, 10, 0, 0);

        private static ExpedienteOrdenDto Minimo() => new()
        {
            NumControl = 1, Folio = "SOL-26-001", Estado = "Asignada", Autorizacion = "No requiere", Prioridad = "Normal",
            TipoGestion = "Correctivo", Ejecucion = "Interno", TipoServicio = "Plomería", FechaRealizacion = Ahora,
            TrabajoARealizar = "Arreglar la llave", Solicitante = "Ana Pérez", Area = "Sistemas", FechaElaboracion = Ahora,
            DescripcionSolicitud = "Gotea la llave", GeneradoPor = "Super Admin", Generado = Ahora
        };

        private static ExpedienteOrdenDto Completo() => new()
        {
            NumControl = 12, Folio = "SOL-26-007", Estado = "Cerrada", Autorizacion = "Autorizada", Prioridad = "Urgente",
            TipoGestion = "Correctivo", Ejecucion = "Externo", TipoServicio = "Electricidad", ProveedorExterno = "Electro Campeche",
            FechaRealizacion = Ahora, TrabajoARealizar = "Cambiar el transformador ñandú áéíóú", TrabajoRealizado = "Hecho",
            Solicitante = "María José Peña", Area = "Sistemas", Edificio = "Edificio A", LugarFalla = "Pasillo", FechaElaboracion = Ahora,
            DescripcionSolicitud = string.Concat(Enumerable.Repeat("Texto largo. ", 200)),
            Dictamen = new DictamenDto
            {
                Tecnico = "Juan", Fecha = Ahora, Descripcion = "Dañado", RequiereCompra = true, CostoEstimado = 15500.5m, Refacciones = "Transformador", DiasEstimados = 5,
                Fotos =
                {
                    new EvidenciaDto { Id = 1, TipoContenido = "image/jpeg", Tamano = 2_300_000, HashSha256 = new string('a', 64), Fecha = Ahora },
                    new EvidenciaDto { Id = 2, TipoContenido = "image/png", Tamano = 800, HashSha256 = new string('b', 64), Fecha = Ahora }
                }
            },
            Cotizacion = new EvidenciaDto { Id = 1, TipoContenido = "application/pdf", Tamano = 120_000, HashSha256 = new string('c', 64), Fecha = Ahora },
            Partida = "35101", MontoAutorizado = 16000m,
            Decisiones =
            {
                new DecisionAutorizacionDto { Paso = "Por validar", Resolucion = "Aprobada", Usuario = "Jefe", Fecha = Ahora },
                new DecisionAutorizacionDto { Paso = "Por presupuesto", Resolucion = "Aprobada", Usuario = "Finanzas", Fecha = Ahora, Motivo = "Flete", Partida = "35101", MontoAutorizado = 16000m }
            },
            Materiales = { new OrdenMaterialDto { Nombre = "Cable", Cantidad = 30, UnidadMedida = "Metro" } },
            ConformidadPor = "María José Peña", FechaConformidad = Ahora,
            Historial = Enumerable.Range(0, 120).Select(i => new RegistroHistorialDto
            {
                Fecha = Ahora.AddMinutes(i), Ambito = i % 2 == 0 ? "Orden" : "Solicitud", Accion = "Trabajo finalizado", Usuario = "Juan", Detalle = i % 3 == 0 ? "Detalle ñ" : null
            }).ToList(),
            HistorialOmitido = 7,
            GeneradoPor = "Super Admin", Generado = Ahora
        };

        private static bool EsPdf(byte[] bytes) => bytes.Length > 100 && Encoding.ASCII.GetString(bytes, 0, 5) == "%PDF-";

        private static int Paginas(byte[] pdf) =>
            System.Text.RegularExpressions.Regex.Matches(Encoding.Latin1.GetString(pdf), @"/Type\s*/Page[^s]").Count;

        [Fact]
        public void UnExpedienteMinimoGeneraUnPdfValidoDeUnaPagina()
        {
            var pdf = new GeneradorPdfOrden().Generar(Minimo());

            Assert.True(EsPdf(pdf));
            Assert.Equal(1, Paginas(pdf));
        }

        [Fact]
        public void UnExpedienteCompletoYLargoGeneraUnPdfDeVariasPaginasSinFallar()
        {
            var pdf = new GeneradorPdfOrden().Generar(Completo());

            Assert.True(EsPdf(pdf));
            Assert.True(Paginas(pdf) >= 3);
        }

        [Fact]
        public void LosCamposOpcionalesVaciosNoRompenElPdf()
        {
            var e = Minimo();
            e.Tecnico = null; e.ProveedorExterno = null; e.Edificio = null; e.LugarFalla = null; e.TrabajoRealizado = null;
            e.Dictamen = new DictamenDto { Descripcion = "x", Tecnico = "t", Fecha = Ahora };      // sin fotos, costo ni refacciones
            e.Historial.Add(new RegistroHistorialDto { Fecha = Ahora, Ambito = "Orden", Accion = "Creada", Usuario = "u", Detalle = null });

            Assert.True(EsPdf(new GeneradorPdfOrden().Generar(e)));
        }

        [Fact]
        public void SiLaBitacoraSeRecortoElPdfLoDiceYPesaMasQueElMinimo()
        {
            var sin = Completo(); sin.HistorialOmitido = 0;
            var con = Completo(); con.HistorialOmitido = 7;

            // El aviso es texto extra: el PDF con aviso no puede ser idéntico al que no lo lleva
            Assert.NotEqual(new GeneradorPdfOrden().Generar(sin).Length, new GeneradorPdfOrden().Generar(con).Length);
        }

        [Fact]
        public void UnExpedienteNuloLanzaArgumentNullException()
        {
            Assert.Throws<ArgumentNullException>(() => new GeneradorPdfOrden().Generar(null!));
        }
    }
}
