using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using SistemaSolicitudes.Tests.Application;
using SistemaSolicitudesApplication.Common;
using SistemaSolicitudesApplication.Ordenes;
using SistemaSolicitudesCore.Entidades.Ordenes;
using SolicitudesApiWeb.Controllers;
using SolicitudesApiWeb.Models;
using System.Globalization;
using System.Reflection;

namespace SistemaSolicitudes.Tests.Controladores
{
    public class OrdenesControllerTests
    {
        private sealed class Escenario
        {
            public OrdenServiceDePrueba Ordenes { get; } = new();
            public DictamenServiceDePrueba Dictamen { get; } = new();
            public EjecucionServiceDePrueba Ejecucion { get; } = new();
            public AutorizacionServiceDePrueba Autorizacion { get; } = new();
            public OrdenPdfServiceDePrueba Pdf { get; } = new();
            public OrdenesController Controlador { get; }

            public Escenario()
            {
                Controlador = new OrdenesController(Ordenes, Dictamen, Ejecucion, Autorizacion, Pdf)
                {
                    ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
                };
            }
        }

        // Un archivo que falla si alguien intenta leerlo: sirve para comprobar que no se lee antes de tiempo
        private sealed class FlujoQueNoSeLee : Stream
        {
            public override bool CanRead => true;
            public override bool CanSeek => false;
            public override bool CanWrite => false;
            public override long Length => 1024;
            public override long Position { get => 0; set => throw new NotSupportedException(); }
            public override void Flush() { }
            public override int Read(byte[] buffer, int offset, int count) => throw new InvalidOperationException("Se leyó el archivo.");
            public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) => throw new InvalidOperationException("Se leyó el archivo.");
            public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
            public override void SetLength(long value) => throw new NotSupportedException();
            public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        }

        private static IFormFile Archivo(byte[] contenido, string nombre = "f.jpg") =>
            new FormFile(new MemoryStream(contenido), 0, contenido.Length, "archivo", nombre);

        private static string? Mensaje(IActionResult respuesta) =>
            (string?)((ObjectResult)respuesta).Value!.GetType().GetProperty("mensaje")!.GetValue(((ObjectResult)respuesta).Value);

        // Ejecuta con una cultura de coma decimal (como un servidor en español de España) y la restaura
        private static async Task ConCulturaConComa(Func<Task> prueba)
        {
            var anterior = CultureInfo.CurrentCulture;
            CultureInfo.CurrentCulture = new CultureInfo("es-ES");
            try { await prueba(); }
            finally { CultureInfo.CurrentCulture = anterior; }
        }

        private static EmitirDictamenForm FormularioDictamen(string? costo = "1500.50", bool compra = true, params IFormFile[] fotos) => new()
        {
            Descripcion = "Compresor sin gas",
            RequiereCompra = compra,
            CostoEstimado = costo,
            Refacciones = "Compresor",
            DiasEstimados = 4,
            Fotos = fotos.ToList()
        };

        // ---------- EmitirDictamen ----------

        [Fact]
        public async Task EmitirDictamenPasaAlServicioLosDatosYLosBytesDeLasFotos()
        {
            var e = new Escenario();
            var foto = ArchivosDePrueba.Jpg();

            var respuesta = await e.Controlador.EmitirDictamen(5, FormularioDictamen("1500.50", true, Archivo(foto), Archivo(foto)));

            Assert.IsType<OkObjectResult>(respuesta);
            var (numControl, datos, fotos) = e.Dictamen.Emitido!.Value;
            Assert.Equal(5, numControl);
            Assert.Equal("Compresor sin gas", datos.Descripcion);
            Assert.True(datos.RequiereCompra);
            Assert.Equal(1500.50m, datos.CostoEstimado);
            Assert.Equal("Compresor", datos.Refacciones);
            Assert.Equal(4, datos.DiasEstimados);
            Assert.Equal(2, fotos.Count);
            Assert.Equal(foto, fotos[0]);
        }

        [Fact]
        public async Task ElCostoSeConvierteConPuntoDecimalAunqueElServidorUseComa()
        {
            await ConCulturaConComa(async () =>
            {
                var e = new Escenario();

                await e.Controlador.EmitirDictamen(1, FormularioDictamen("1500.50", true, Archivo(ArchivosDePrueba.Jpg())));

                Assert.Equal(1500.50m, e.Dictamen.Emitido!.Value.Datos.CostoEstimado);
            });
        }

        [Theory]
        [InlineData("1,500.50")]
        [InlineData("1500,50")]
        [InlineData("abc")]
        [InlineData("1e3")]
        public async Task UnCostoQueNoEsUnNumeroConPuntoEsBadRequestYNoLlegaAlServicio(string costo)
        {
            var e = new Escenario();

            var respuesta = await e.Controlador.EmitirDictamen(1, FormularioDictamen(costo, true, Archivo(ArchivosDePrueba.Jpg())));

            Assert.IsType<BadRequestObjectResult>(respuesta);
            Assert.Contains("costo estimado", Mensaje(respuesta));
            Assert.Null(e.Dictamen.Emitido);
        }

        [Fact]
        public async Task SinCompraElCostoSeIgnoraAunqueNoSeaUnNumero()
        {
            var e = new Escenario();

            await e.Controlador.EmitirDictamen(1, FormularioDictamen("abc", false, Archivo(ArchivosDePrueba.Jpg())));

            Assert.Null(e.Dictamen.Emitido!.Value.Datos.CostoEstimado);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        public async Task ConCompraSinCostoElServicioDecideSiEsValido(string? costo)
        {
            var e = new Escenario();

            await e.Controlador.EmitirDictamen(1, FormularioDictamen(costo, true, Archivo(ArchivosDePrueba.Jpg())));

            Assert.Null(e.Dictamen.Emitido!.Value.Datos.CostoEstimado);
        }

        [Fact]
        public async Task ConMasDeSeisFotosEsBadRequestSinConsultarNiLeerNada()
        {
            var e = new Escenario();
            var fotos = Enumerable.Range(0, SistemaSolicitudesCore.Entidades.Ordenes.Dictamen.MaximoFotos + 1).Select(_ => (IFormFile)new FormFile(new FlujoQueNoSeLee(), 0, 1024, "f", "f.jpg")).ToArray();

            var respuesta = await e.Controlador.EmitirDictamen(1, FormularioDictamen("1", true, fotos));

            Assert.IsType<BadRequestObjectResult>(respuesta);
            Assert.Equal(0, e.Dictamen.ConsultasPuedeEmitir);
            Assert.Null(e.Dictamen.Emitido);
        }

        [Fact]
        public async Task SiElServicioNoDejaEmitirElDictamenNoSeLeenLasFotos()
        {
            var e = new Escenario();
            e.Dictamen.PuedeEmitir = ResultadoServicio.Prohibido("Solo el técnico asignado puede emitir el dictamen.");
            var foto = new FormFile(new FlujoQueNoSeLee(), 0, 1024, "f", "f.jpg");

            var respuesta = await e.Controlador.EmitirDictamen(1, FormularioDictamen("1", true, foto));

            Assert.Equal(403, Assert.IsAssignableFrom<ObjectResult>(respuesta).StatusCode);
            Assert.Null(e.Dictamen.Emitido);
        }

        [Fact]
        public async Task UnaFotoDeMasDe5MbEsBadRequestSinLeerla()
        {
            var e = new Escenario();
            var grande = new FormFile(new FlujoQueNoSeLee(), 0, SistemaSolicitudesCore.Entidades.Ordenes.Dictamen.MaximoBytesPorFoto + 1, "f", "f.jpg");

            var respuesta = await e.Controlador.EmitirDictamen(1, FormularioDictamen("1", true, grande));

            Assert.IsType<BadRequestObjectResult>(respuesta);
            Assert.Contains("5 MB", Mensaje(respuesta));
            Assert.Null(e.Dictamen.Emitido);
        }

        [Fact]
        public async Task DeUnaFotoSoloSeLeenLosBytesQueDeclara()
        {
            var e = new Escenario();
            // Declara 10 bytes pero el flujo trae 20: al servicio solo llegan los 10 declarados
            var mentirosa = new FormFile(new MemoryStream(new byte[20]), 0, 10, "f", "f.jpg");

            await e.Controlador.EmitirDictamen(1, FormularioDictamen("1", true, mentirosa));

            Assert.Equal(10, e.Dictamen.Emitido!.Value.Fotos[0].Length);
        }

        [Fact]
        public async Task UnaFotoDeExactamente5MbSePasaAlServicio()
        {
            var e = new Escenario();
            var justa = new byte[SistemaSolicitudesCore.Entidades.Ordenes.Dictamen.MaximoBytesPorFoto];

            await e.Controlador.EmitirDictamen(1, FormularioDictamen("1", true, Archivo(justa)));

            Assert.Equal(justa.Length, e.Dictamen.Emitido!.Value.Fotos[0].Length);
        }

        [Fact]
        public async Task SinDescripcionSePasaUnaCadenaVaciaParaQueElServicioLaRechace()
        {
            var e = new Escenario();
            var formulario = FormularioDictamen("1", true, Archivo(ArchivosDePrueba.Jpg()));
            formulario.Descripcion = null;

            await e.Controlador.EmitirDictamen(1, formulario);

            Assert.Equal(string.Empty, e.Dictamen.Emitido!.Value.Datos.Descripcion);
        }

        // ---------- Autorizar ----------

        private static AutorizarOrdenForm Autorizacion(string? monto = "1500.50", IFormFile? cotizacion = null) => new()
        {
            Partida = "35101",
            MontoAutorizado = monto,
            MotivoCambioMonto = "Cotización real",
            Cotizacion = cotizacion ?? Archivo(ArchivosDePrueba.Pdf(), "c.pdf")
        };

        [Fact]
        public async Task AutorizarPasaPartidaMontoMotivoYLosBytesDeLaCotizacion()
        {
            var e = new Escenario();
            var pdf = ArchivosDePrueba.Pdf();

            var respuesta = await e.Controlador.Autorizar(7, Autorizacion(cotizacion: Archivo(pdf, "c.pdf")));

            Assert.IsType<NoContentResult>(respuesta);
            var (numControl, datos, cotizacion) = e.Autorizacion.Autorizada!.Value;
            Assert.Equal(7, numControl);
            Assert.Equal("35101", datos.Partida);
            Assert.Equal(1500.50m, datos.MontoAutorizado);
            Assert.Equal("Cotización real", datos.MotivoCambioMonto);
            Assert.Equal(pdf, cotizacion);
        }

        [Fact]
        public async Task ElMontoSeConvierteConPuntoDecimalAunqueElServidorUseComa()
        {
            await ConCulturaConComa(async () =>
            {
                var e = new Escenario();

                await e.Controlador.Autorizar(1, Autorizacion("1500.50"));

                Assert.Equal(1500.50m, e.Autorizacion.Autorizada!.Value.Datos.MontoAutorizado);
            });
        }

        [Theory]
        [InlineData("1,500.50")]
        [InlineData("1500,50")]
        [InlineData("abc")]
        public async Task UnMontoQueNoEsUnNumeroConPuntoEsBadRequest(string monto)
        {
            var e = new Escenario();

            var respuesta = await e.Controlador.Autorizar(1, Autorizacion(monto));

            Assert.IsType<BadRequestObjectResult>(respuesta);
            Assert.Contains("monto", Mensaje(respuesta));
            Assert.Null(e.Autorizacion.Autorizada);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        public async Task SinMontoSePasaNuloYElServicioLoRechaza(string? monto)
        {
            var e = new Escenario();

            await e.Controlador.Autorizar(1, Autorizacion(monto));

            Assert.Null(e.Autorizacion.Autorizada!.Value.Datos.MontoAutorizado);
        }

        [Fact]
        public async Task SiElServicioNoDejaAutorizarNoSeLeeLaCotizacion()
        {
            var e = new Escenario();
            e.Autorizacion.PuedeAutorizar = ResultadoServicio.Conflicto("No está en Finanzas.");
            var archivo = new FormFile(new FlujoQueNoSeLee(), 0, 1024, "c", "c.pdf");

            var respuesta = await e.Controlador.Autorizar(1, Autorizacion(cotizacion: archivo));

            Assert.IsType<ConflictObjectResult>(respuesta);
            Assert.Null(e.Autorizacion.Autorizada);
        }

        [Fact]
        public async Task SinCotizacionEsBadRequest()
        {
            var e = new Escenario();
            var formulario = Autorizacion();
            formulario.Cotizacion = null;

            var respuesta = await e.Controlador.Autorizar(1, formulario);

            Assert.IsType<BadRequestObjectResult>(respuesta);
            Assert.Contains("cotización", Mensaje(respuesta));
            Assert.Null(e.Autorizacion.Autorizada);
        }

        [Fact]
        public async Task UnaCotizacionDeMasDe5MbEsBadRequestSinLeerla()
        {
            var e = new Escenario();
            var grande = new FormFile(new FlujoQueNoSeLee(), 0, CotizacionOrden.MaximoBytes + 1, "c", "c.pdf");

            var respuesta = await e.Controlador.Autorizar(1, Autorizacion(cotizacion: grande));

            Assert.IsType<BadRequestObjectResult>(respuesta);
            Assert.Contains("5 MB", Mensaje(respuesta));
        }

        [Fact]
        public async Task DeLaCotizacionSoloSeLeenLosBytesQueDeclara()
        {
            var e = new Escenario();
            var mentirosa = new FormFile(new MemoryStream(new byte[20]), 0, 10, "c", "c.pdf");

            await e.Controlador.Autorizar(1, Autorizacion(cotizacion: mentirosa));

            Assert.Equal(10, e.Autorizacion.Autorizada!.Value.Cotizacion.Length);
        }

        // ---------- Acciones que solo reenvían ----------

        [Fact]
        public async Task PausarReanudarYFinalizarReenvianLosDatosDelCuerpo()
        {
            var e = new Escenario();
            var materiales = new List<MaterialUsadoDto> { new() { MaterialId = 2, Cantidad = 3 } };

            Assert.IsType<NoContentResult>(await e.Controlador.Pausar(4, new PausarOrdenDto { Motivo = "Falta material" }));
            Assert.IsType<NoContentResult>(await e.Controlador.Reanudar(4));
            Assert.IsType<NoContentResult>(await e.Controlador.Finalizar(4, new FinalizarOrdenDto { TrabajoRealizado = "Listo", Materiales = materiales }));

            Assert.Equal((4, "Falta material"), e.Ejecucion.Pausada);
            Assert.Equal(4, e.Ejecucion.Reanudada);
            Assert.Equal("Listo", e.Ejecucion.Finalizada!.Value.Trabajo);
            Assert.Same(materiales, e.Ejecucion.Finalizada.Value.Materiales);
        }

        [Fact]
        public async Task UnCuerpoVacioLlegaAlServicioComoNuloEnVezDeRomperse()
        {
            var e = new Escenario();

            await e.Controlador.Pausar(1, null!);
            await e.Controlador.Finalizar(1, null!);
            await e.Controlador.RechazarAutorizacion(1, null!);

            Assert.Null(e.Ejecucion.Pausada!.Value.Motivo);
            Assert.Null(e.Ejecucion.Finalizada!.Value.Trabajo);
            Assert.Null(e.Ejecucion.Finalizada.Value.Materiales);
            Assert.Null(e.Autorizacion.MotivoRecibido);
        }

        [Fact]
        public async Task LasRutasDeAutorizacionLlamanALaAccionCorrespondiente()
        {
            var e = new Escenario();

            await e.Controlador.ValidarAutorizacion(1);
            await e.Controlador.DarVistoBueno(1);
            await e.Controlador.RechazarAutorizacion(1, new MotivoDto { Motivo = "No" });
            await e.Controlador.ReabrirAutorizacion(1, new MotivoDto { Motivo = "Nota" });
            await e.Controlador.CancelarPorRechazo(1, new MotivoDto { Motivo = "Ya no" });

            Assert.Equal(["Validar", "VistoBueno", "Rechazar", "Reabrir", "Cancelar"], e.Autorizacion.Llamadas.ToArray());
            Assert.Equal("Ya no", e.Autorizacion.MotivoRecibido);
        }

        [Fact]
        public async Task ListarCrearYAsignarReenvianSusDatos()
        {
            var e = new Escenario();
            var filtro = new FiltroOrdenes { Pagina = 2, Orden = "antiguas" };
            var datos = new CrearOrdenDto { FolioSolicitud = "SOL-26-001", Ejecucion = "Externo" };

            Assert.IsType<OkObjectResult>(await e.Controlador.Listar(filtro));
            Assert.IsType<OkObjectResult>(await e.Controlador.Crear(datos));
            Assert.IsType<NoContentResult>(await e.Controlador.AsignarTecnico(8, new AsignarTecnicoDto { TecnicoId = 5 }));
            Assert.IsType<OkObjectResult>(await e.Controlador.Materiales(8));
            Assert.IsType<OkObjectResult>(await e.Controlador.Detalle(8));
            Assert.IsType<OkObjectResult>(await e.Controlador.CargaTecnicos());

            Assert.True(e.Ordenes.CargaPedida);
            Assert.Same(filtro, e.Ordenes.Filtro);
            Assert.Same(datos, e.Ordenes.Creada);
            Assert.Equal((8, 5), e.Ordenes.Asignado);
            Assert.Equal(8, e.Ordenes.MaterialesDe);
            Assert.Equal(8, e.Ordenes.DetalleDe);
        }

        [Fact]
        public async Task LosConflictosDelServicioLleganComo409()
        {
            var e = new Escenario();
            e.Ordenes.ResultadoAsignar = ResultadoServicio.Conflicto("La orden cambió.");

            var respuesta = await e.Controlador.AsignarTecnico(1, new AsignarTecnicoDto { TecnicoId = 5 });

            Assert.IsType<ConflictObjectResult>(respuesta);
            Assert.Equal("La orden cambió.", Mensaje(respuesta));
        }

        // ---------- Descarga de archivos ----------

        private static void VerificarCabecerasDeArchivo(OrdenesController controlador)
        {
            var cabeceras = controlador.Response.Headers;
            Assert.Equal("nosniff", cabeceras["X-Content-Type-Options"]);
            Assert.Equal("private, no-store", cabeceras["Cache-Control"]);
            Assert.Equal("default-src 'none'; sandbox", cabeceras["Content-Security-Policy"]);
        }

        [Fact]
        public async Task LaFotoSeEntregaConSuTipoYCabecerasQueImpidenEjecutarla()
        {
            var e = new Escenario();
            e.Dictamen.Foto = ResultadoServicio<EvidenciaArchivoDto>.Ok(new EvidenciaArchivoDto
            {
                Contenido = new MemoryStream(ArchivosDePrueba.Jpg()),
                TipoContenido = "image/jpeg"
            });

            var respuesta = await e.Controlador.FotoDelDictamen(3, 12);

            var archivo = Assert.IsType<FileStreamResult>(respuesta);
            Assert.Equal("image/jpeg", archivo.ContentType);
            Assert.Equal((3, 12), e.Dictamen.FotoPedida);
            VerificarCabecerasDeArchivo(e.Controlador);
        }

        [Fact]
        public async Task UnaFotoQueNoExisteEs404SinCabecerasDeArchivo()
        {
            var e = new Escenario();

            var respuesta = await e.Controlador.FotoDelDictamen(3, 99);

            Assert.IsType<NotFoundObjectResult>(respuesta);
            Assert.False(e.Controlador.Response.Headers.ContainsKey("Content-Security-Policy"));
        }

        [Fact]
        public async Task LaCotizacionPdfSeDescargaComoArchivoConNombreFijo()
        {
            var e = new Escenario();
            e.Autorizacion.Cotizacion = ResultadoServicio<EvidenciaArchivoDto>.Ok(new EvidenciaArchivoDto
            {
                Contenido = new MemoryStream(ArchivosDePrueba.Pdf()),
                TipoContenido = "application/pdf"
            });

            var archivo = Assert.IsType<FileStreamResult>(await e.Controlador.Cotizacion(7));

            Assert.Equal("application/pdf", archivo.ContentType);
            Assert.Equal("cotizacion-orden-7.pdf", archivo.FileDownloadName);
            VerificarCabecerasDeArchivo(e.Controlador);
        }

        [Fact]
        public async Task LaCotizacionEnImagenSeMuestraSinDescarga()
        {
            var e = new Escenario();
            e.Autorizacion.Cotizacion = ResultadoServicio<EvidenciaArchivoDto>.Ok(new EvidenciaArchivoDto
            {
                Contenido = new MemoryStream(ArchivosDePrueba.Png()),
                TipoContenido = "image/png"
            });

            var archivo = Assert.IsType<FileStreamResult>(await e.Controlador.Cotizacion(7));

            Assert.Equal("image/png", archivo.ContentType);
            Assert.True(string.IsNullOrEmpty(archivo.FileDownloadName));
            VerificarCabecerasDeArchivo(e.Controlador);
        }

        [Fact]
        public async Task UnaCotizacionQueNoExisteEs404()
        {
            var e = new Escenario();

            Assert.IsType<NotFoundObjectResult>(await e.Controlador.Cotizacion(7));
        }

        // ---------- Límites declarados en las rutas ----------

        private static T? Atributo<T>(string accion) where T : Attribute =>
            typeof(OrdenesController).GetMethod(accion)!.GetCustomAttribute<T>();

        private static long? Limite(string accion) =>
            ((IRequestSizeLimitMetadata)Atributo<RequestSizeLimitAttribute>(accion)!).MaxRequestBodySize;

        [Theory]
        [InlineData(nameof(OrdenesController.EmitirDictamen), 32L * 1024 * 1024)]
        [InlineData(nameof(OrdenesController.Autorizar), 6L * 1024 * 1024)]
        public void LasRutasQueSubenArchivosLimitanElTamanoDeLaPeticionYElDeLosCamposDelFormulario(string accion, long limite)
        {
            Assert.Equal(limite, Limite(accion));
            Assert.Equal(limite, Atributo<RequestFormLimitsAttribute>(accion)!.MultipartBodyLengthLimit);
        }

        [Theory]
        [InlineData(nameof(OrdenesController.EmitirDictamen))]
        [InlineData(nameof(OrdenesController.Autorizar))]
        public void LasRutasQueSubenArchivosTienenLimiteDeSubidasSimultaneas(string accion)
        {
            Assert.Equal("dictamen", Atributo<EnableRateLimitingAttribute>(accion)!.PolicyName);
        }

        [Fact]
        public void ElTopeDeLaPeticionDelDictamenCubreSeisFotosDe5MbMasLosCampos()
        {
            var topeFotos = (long)SistemaSolicitudesCore.Entidades.Ordenes.Dictamen.MaximoFotos * SistemaSolicitudesCore.Entidades.Ordenes.Dictamen.MaximoBytesPorFoto;

            Assert.True(Limite(nameof(OrdenesController.EmitirDictamen)) > topeFotos);
        }

        [Fact]
        public void ElTopeDeLaPeticionDeAutorizarCubreUnaCotizacionDe5MbMasLosCampos()
        {
            Assert.True(Limite(nameof(OrdenesController.Autorizar)) > CotizacionOrden.MaximoBytes);
        }

        // ---------- PDF de auditoría ----------

        [Fact]
        public async Task ElPdfSeDescargaConTipoFijoNombreDeLaOrdenYEncabezadosSeguros()
        {
            var e = new Escenario();

            var archivo = Assert.IsType<FileContentResult>(await e.Controlador.Pdf(9));

            Assert.Equal(9, e.Pdf.Pedida);
            Assert.Equal("application/pdf", archivo.ContentType);
            Assert.Equal("orden-9.pdf", archivo.FileDownloadName);
            var cabeceras = e.Controlador.Response.Headers;
            Assert.Equal("nosniff", cabeceras["X-Content-Type-Options"]);
            Assert.Equal("private, no-store", cabeceras["Cache-Control"]);
            Assert.Equal("default-src 'none'; sandbox", cabeceras["Content-Security-Policy"]);
        }

        [Fact]
        public async Task SiElServicioNoDaElPdfSePasaElErrorSinArchivoNiEncabezados()
        {
            var e = new Escenario();
            e.Pdf.Resultado = ResultadoServicio<ArchivoPdfDto>.NoEncontrado("No existe la orden 9.");

            Assert.IsType<NotFoundObjectResult>(await e.Controlador.Pdf(9));
            Assert.False(e.Controlador.Response.Headers.ContainsKey("Content-Security-Policy"));
        }

        [Fact]
        public void LaRutaDelPdfTieneSuPropioLimiteDeGeneracionesSimultaneas()
        {
            Assert.Equal("pdf", Atributo<EnableRateLimitingAttribute>(nameof(OrdenesController.Pdf))!.PolicyName);
        }

        [Fact]
        public async Task CancelarReenviaElMotivoDelCuerpoYUnCuerpoVacioLlegaComoNulo()
        {
            var e = new Escenario();

            Assert.IsType<NoContentResult>(await e.Controlador.Cancelar(7, new MotivoDto { Motivo = "Ya no se necesita" }));
            Assert.Equal((7, "Ya no se necesita"), e.Ordenes.Cancelada);

            await e.Controlador.Cancelar(8, null!);
            Assert.Null(e.Ordenes.Cancelada!.Value.Motivo);
        }

        [Fact]
        public async Task LosConflictosAlCancelarLleganComo409()
        {
            var e = new Escenario();
            e.Ordenes.ResultadoCancelar = ResultadoServicio.Conflicto("La orden ya está cerrada o cancelada.");

            Assert.IsType<ConflictObjectResult>(await e.Controlador.Cancelar(7, new MotivoDto { Motivo = "x" }));
        }
    }
}
