using System.Globalization;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using SistemaSolicitudesApplication.Common.Interfaces;
using SistemaSolicitudesApplication.Reportes;

namespace SistemaSolicitudesInfrastructure.Reportes
{
    // El PDF de un reporte (RF-019): una tabla en hoja horizontal con su encabezado repetido en cada página y los totales al final.
    // Solo da formato al ReporteDto: no consulta la base de datos
    public class GeneradorPdfReporte : IGeneradorPdfReporte
    {
        private const string ColorTitulo = "#1F3A5F";
        private const string ColorSuave = "#666666";
        private const string ColorLinea = "#CCCCCC";
        private const string ColorFondoCabecera = "#EEF2F7";

        static GeneradorPdfReporte()
        {
            // Licencia Community de QuestPDF: obligatoria antes de generar el primer documento
            QuestPDF.Settings.License = LicenseType.Community;
        }

        public byte[] Generar(ReporteDto r)
        {
            ArgumentNullException.ThrowIfNull(r);
            var es = CultureInfo.GetCultureInfo("es-MX");

            return Document.Create(documento =>
            {
                documento.Page(pagina =>
                {
                    pagina.Size(PageSizes.A4.Landscape());
                    pagina.Margin(1.2f, Unit.Centimetre);
                    pagina.DefaultTextStyle(x => x.FontSize(8));

                    pagina.Header().PaddingBottom(6).Row(cabecera =>
                    {
                        cabecera.ConstantItem(48).Image(Escudo.Bytes);
                        cabecera.RelativeItem().PaddingLeft(10).Column(c =>
                        {
                            c.Item().Text(r.Titulo).FontSize(15).Bold().FontColor(ColorTitulo);
                            c.Item().Text($"Del {r.Desde.ToString("d 'de' MMMM 'de' yyyy", es)} al {r.Hasta.ToString("d 'de' MMMM 'de' yyyy", es)}").FontColor(ColorSuave);
                            if (r.Filtros.Count > 0)
                                c.Item().Text("Filtros: " + string.Join(" · ", r.Filtros)).FontColor(ColorSuave);
                        });
                    });

                    pagina.Content().Column(c =>
                    {
                        c.Spacing(8);
                        if (r.Filas.Count == 0)
                        {
                            c.Item().Text("No hay registros con esos filtros.").FontColor(ColorSuave);
                        }
                        else
                        {
                            c.Item().Table(tabla =>
                            {
                                tabla.ColumnsDefinition(columnas =>
                                {
                                    foreach (var _ in r.Columnas) columnas.RelativeColumn();
                                });
                                tabla.Header(encabezado =>
                                {
                                    foreach (var titulo in r.Columnas)
                                        encabezado.Cell().Background(ColorFondoCabecera).Padding(3).Text(titulo).Bold();
                                });
                                foreach (var fila in r.Filas)
                                    foreach (var valor in fila)
                                        tabla.Cell().BorderBottom(0.5f).BorderColor(ColorLinea).Padding(3).Text(valor);
                            });
                        }

                        c.Item().PaddingTop(4).Column(totales =>
                        {
                            totales.Item().Text("Totales").Bold().FontColor(ColorTitulo);
                            foreach (var total in r.Totales) totales.Item().Text(total);
                        });
                    });

                    pagina.Footer().Row(fila =>
                    {
                        fila.RelativeItem().Text($"Generado por {r.GeneradoPor} el {r.Generado.ToString("dd/MM/yyyy HH:mm", es)}").FontSize(8).FontColor(ColorSuave);
                        fila.AutoItem().Text(t =>
                        {
                            t.DefaultTextStyle(x => x.FontSize(8).FontColor(ColorSuave));
                            t.Span("Página ");
                            t.CurrentPageNumber();
                            t.Span(" de ");
                            t.TotalPages();
                        });
                    });
                });
            })
            .WithMetadata(new DocumentMetadata { Title = r.Titulo })
            .GeneratePdf();
        }
    }
}
