using System.Globalization;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using SistemaSolicitudesApplication.Common.Interfaces;
using SistemaSolicitudesApplication.Ordenes;

namespace SistemaSolicitudesInfrastructure.Reportes
{
    // El PDF de auditoría de una orden, dibujado con QuestPDF. Solo da formato al ExpedienteOrdenDto: no consulta la base de datos
    public class GeneradorPdfOrden : IGeneradorPdfOrden
    {
        private const string ColorTitulo = "#1F3A5F";
        private const string ColorSuave = "#666666";
        private const string ColorLinea = "#CCCCCC";
        private const string ColorFondoCabecera = "#EEF2F7";

        static GeneradorPdfOrden()
        {
            // Licencia Community de QuestPDF: obligatoria antes de generar el primer documento
            QuestPDF.Settings.License = LicenseType.Community;
        }

        public byte[] Generar(ExpedienteOrdenDto e)
        {
            ArgumentNullException.ThrowIfNull(e);

            return Document.Create(documento =>
            {
                documento.Page(pagina =>
                {
                    pagina.Size(PageSizes.A4);
                    pagina.Margin(1.5f, Unit.Centimetre);
                    pagina.DefaultTextStyle(x => x.FontSize(9));

                    pagina.Header().PaddingBottom(8).Row(fila =>
                    {
                        fila.ConstantItem(48).Image(Escudo.Bytes);
                        fila.RelativeItem().PaddingLeft(10).Column(c =>
                        {
                            c.Item().Text($"Orden de trabajo {e.NumControl}").FontSize(16).Bold().FontColor(ColorTitulo);
                            c.Item().Text($"Solicitud {e.Folio} · {e.Estado}").FontColor(ColorSuave);
                        });
                    });

                    pagina.Content().Column(c =>
                    {
                        c.Spacing(10);
                        DatosDeLaOrden(c, e);
                        DatosDeLaSolicitud(c, e);
                        Dictamen(c, e);
                        Gasto(c, e);
                        Materiales(c, e);
                        Cierre(c, e);
                        Historial(c, e);
                    });

                    pagina.Footer().Row(r =>
                    {
                        r.RelativeItem().Text($"Generado por {e.GeneradoPor} el {Fecha(e.Generado)}").FontSize(8).FontColor(ColorSuave);
                        r.AutoItem().Text(t =>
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
            .WithMetadata(new DocumentMetadata { Title = $"Orden de trabajo {e.NumControl}", Subject = $"Expediente de auditoría de la solicitud {e.Folio}" })
            .GeneratePdf();
        }

        private static void DatosDeLaOrden(ColumnDescriptor c, ExpedienteOrdenDto e)
        {
            Seccion(c, "Orden", () => Datos(c,
                ("Número de control", e.NumControl.ToString()),
                ("Estado", e.Estado),
                ("Tipo de servicio", e.TipoServicio),
                ("Tipo de mantenimiento", e.TipoGestion),
                ("Prioridad", e.Prioridad),
                ("Ejecución", e.Ejecucion),
                ("Técnico asignado", e.Tecnico),
                ("Proveedor externo", e.ProveedorExterno),
                ("Contacto del proveedor", e.ContactoProveedor),
                ("Fecha de la orden", Fecha(e.FechaRealizacion)),
                ("Trabajo a realizar", e.TrabajoARealizar),
                ("Trabajo realizado", e.TrabajoRealizado)));
        }

        private static void DatosDeLaSolicitud(ColumnDescriptor c, ExpedienteOrdenDto e)
        {
            Seccion(c, "Solicitud", () => Datos(c,
                ("Folio", e.Folio),
                ("Solicitante", e.Solicitante),
                ("Área", e.Area),
                ("Edificio", e.Edificio),
                ("Lugar de la falla", e.LugarFalla),
                ("Fecha de elaboración", Fecha(e.FechaElaboracion)),
                ("Descripción", e.DescripcionSolicitud)));
        }

        private static void Dictamen(ColumnDescriptor c, ExpedienteOrdenDto e)
        {
            if (e.Dictamen is not { } d) return;

            Seccion(c, "Dictamen del técnico", () =>
            {
                Datos(c,
                    ("Técnico", d.Tecnico),
                    ("Fecha", Fecha(d.Fecha)),
                    ("Diagnóstico", d.Descripcion),
                    ("Requiere compra o proveedor", d.RequiereCompra ? "Sí" : "No"),
                    ("Costo estimado", d.CostoEstimado is { } costo ? Dinero(costo) : null),
                    ("Refacciones", d.Refacciones),
                    ("Tiempo estimado", d.DiasEstimados is { } dias ? $"{dias} día(s)" : null));

                // Las fotos no se incrustan: el SHA-256 permite comprobar en una auditoría que el archivo guardado no cambió
                Tabla(c, new[] { "Foto", "Tipo", "Tamaño", "Fecha", "SHA-256" }, new float[] { 1, 2, 2, 3, 9 },
                    d.Fotos.Select((f, i) => new[]
                    {
                        (i + 1).ToString(), f.TipoContenido, Tamano(f.Tamano), Fecha(f.Fecha), f.HashSha256
                    }), "Sin fotos.", 7);
            });
        }

        private static void Gasto(ColumnDescriptor c, ExpedienteOrdenDto e)
        {
            if (e.Cotizacion is null && e.Decisiones.Count == 0 && e.Partida is null && e.MontoAutorizado is null) return;

            Seccion(c, "Autorización del gasto", () =>
            {
                Datos(c,
                    ("Autorización", e.Autorizacion),
                    ("Partida", e.Partida),
                    ("Monto autorizado", e.MontoAutorizado is { } monto ? Dinero(monto) : null));

                if (e.Cotizacion is { } cotizacion)
                    Datos(c,
                        ("Cotización", $"{cotizacion.TipoContenido}, {Tamano(cotizacion.Tamano)}, subida el {Fecha(cotizacion.Fecha)}"),
                        ("SHA-256 de la cotización", cotizacion.HashSha256));

                // Una fila por decisión: quién la tomó, cuándo y con qué motivo (tabla inmutable DecisionesAutorizacion)
                Tabla(c, new[] { "Fecha", "Paso", "Decisión", "Quién", "Motivo y datos" }, new float[] { 3, 3, 2, 4, 6 },
                    e.Decisiones.Select(d => new[]
                    {
                        Fecha(d.Fecha), d.Paso, d.Resolucion, d.Usuario, DetalleDeDecision(d)
                    }), "Sin decisiones.", 8);
            });
        }

        private static string DetalleDeDecision(DecisionAutorizacionDto d)
        {
            var partes = new List<string>();
            if (!string.IsNullOrWhiteSpace(d.Motivo)) partes.Add(d.Motivo);
            if (!string.IsNullOrWhiteSpace(d.Partida)) partes.Add($"Partida {d.Partida}");
            if (d.MontoAutorizado is { } monto) partes.Add($"Monto {Dinero(monto)}");
            return string.Join(" · ", partes);
        }

        private static void Materiales(ColumnDescriptor c, ExpedienteOrdenDto e)
        {
            if (e.Materiales.Count == 0) return;

            Seccion(c, "Material usado", () =>
                Tabla(c, new[] { "Material", "Cantidad", "Unidad" }, new float[] { 8, 2, 3 },
                    e.Materiales.Select(m => new[] { m.Nombre, m.Cantidad.ToString(), m.UnidadMedida }), "Sin material.", 9));
        }

        private static void Cierre(ColumnDescriptor c, ExpedienteOrdenDto e)
        {
            Seccion(c, "Cierre de la orden", () =>
            {
                if (e.FechaCierre is { } fecha && e.CerradaPor is { } quien)
                    Datos(c, ("Cerrada por", quien), ("Fecha", Fecha(fecha)), ("Tipo de firma", "Electrónica: sesión iniciada y contraseña confirmada"));
                else
                    c.Item().Text("Pendiente: la orden todavía no está cerrada.").FontColor(ColorSuave);
            });
        }

        private static void Historial(ColumnDescriptor c, ExpedienteOrdenDto e)
        {
            Seccion(c, "Bitácora", () =>
            {
                if (e.HistorialOmitido > 0)
                    c.Item().Text($"Se muestran los registros más recientes; se omiten {e.HistorialOmitido} más antiguos.").FontColor(ColorSuave);

                Tabla(c, new[] { "Fecha", "Sobre", "Acción", "Quién", "Detalle" }, new float[] { 3, 2, 4, 4, 6 },
                    e.Historial.Select(h => new[] { Fecha(h.Fecha), h.Ambito, h.Accion, h.Usuario, h.Detalle ?? string.Empty }),
                    "Sin registros.", 8);
            });
        }

        // Título de sección; el contenido se agrega a la misma columna
        private static void Seccion(ColumnDescriptor c, string titulo, Action contenido)
        {
            c.Item().Text(titulo).FontSize(11).Bold().FontColor(ColorTitulo);
            contenido();
        }

        // Pares etiqueta y valor; los valores vacíos no se imprimen
        private static void Datos(ColumnDescriptor c, params (string Etiqueta, string? Valor)[] filas)
        {
            c.Item().Table(tabla =>
            {
                tabla.ColumnsDefinition(columnas =>
                {
                    columnas.ConstantColumn(130);
                    columnas.RelativeColumn();
                });

                foreach (var (etiqueta, valor) in filas)
                {
                    if (string.IsNullOrWhiteSpace(valor)) continue;
                    tabla.Cell().PaddingVertical(2).Text(etiqueta).FontColor(ColorSuave);
                    tabla.Cell().PaddingVertical(2).Text(valor);
                }
            });
        }

        private static void Tabla(ColumnDescriptor c, string[] cabecera, float[] anchos, IEnumerable<string[]> filas, string sinFilas, float tamanoLetra)
        {
            var lista = filas.ToList();
            if (lista.Count == 0)
            {
                c.Item().Text(sinFilas).FontColor(ColorSuave);
                return;
            }

            c.Item().Table(tabla =>
            {
                tabla.ColumnsDefinition(columnas =>
                {
                    foreach (var ancho in anchos) columnas.RelativeColumn(ancho);
                });

                tabla.Header(encabezado =>
                {
                    foreach (var titulo in cabecera)
                        encabezado.Cell().Background(ColorFondoCabecera).Padding(3).Text(titulo).FontSize(tamanoLetra).Bold();
                });

                foreach (var fila in lista)
                    foreach (var valor in fila)
                        tabla.Cell().BorderBottom(0.5f).BorderColor(ColorLinea).Padding(3).Text(valor).FontSize(tamanoLetra);
            });
        }

        // Formato fijo (sin depender de la cultura del servidor) para que el PDF salga igual en cualquier equipo
        private static string Fecha(DateTime fecha) => fecha.ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture);

        private static string Dinero(decimal monto) => "$" + monto.ToString("N2", CultureInfo.InvariantCulture);

        private static string Tamano(int bytes) => bytes < 1024 * 1024
            ? $"{Math.Max(1, bytes / 1024)} KB"
            : (bytes / (1024.0 * 1024)).ToString("0.0", CultureInfo.InvariantCulture) + " MB";
    }
}
