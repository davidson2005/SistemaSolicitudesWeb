using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using SistemaSolicitudesApplication.Ordenes;
using System.Globalization;
using SistemaSolicitudesCore.Entidades.Ordenes;
using SistemaSolicitudesCore.Entidades.Usuarios;
using SolicitudesApiWeb.Models;

namespace SolicitudesApiWeb.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    // Los [Authorize] de clase y de acción se suman: la clase deja el grupo más amplio y cada acción lo reduce.
    // Qué órdenes ve cada rol lo decide OrdenService
    [Authorize(Roles = Rol.VenOrdenes)]
    public class OrdenesController : ControllerBase
    {
        // Tope de toda la petición del dictamen: 6 fotos de 5 MB más los campos, con un poco de margen (32 MB)
        private const long LimitePeticionDictamen = 32 * 1024 * 1024;

        private readonly IOrdenService _ordenService;
        private readonly IDictamenService _dictamenService;
        private readonly IEjecucionService _ejecucionService;
        private readonly IAutorizacionService _autorizacionService;
        private readonly IOrdenPdfService _pdfService;

        // Tope de la petición de autorizar: la cotización (hasta 5 MB) más los campos, con un poco de margen (6 MB)
        private const long LimitePeticionAutorizar = 6 * 1024 * 1024;

        public OrdenesController(IOrdenService ordenService, IDictamenService dictamenService, IEjecucionService ejecucionService,
            IAutorizacionService autorizacionService, IOrdenPdfService pdfService)
        {
            _ordenService = ordenService;
            _dictamenService = dictamenService;
            _ejecucionService = ejecucionService;
            _autorizacionService = autorizacionService;
            _pdfService = pdfService;
        }

        // GET api/Ordenes?pagina=1&tamanoPagina=10&orden=antiguas&fecha=2026-11-12&estado=PorAsignar,Asignada
        [HttpGet]
        public async Task<IActionResult> Listar([FromQuery] FiltroOrdenes filtro)
        {
            return (await _ordenService.ListarAsync(filtro)).ComoRespuesta();
        }

        // GET api/Ordenes/CargaTecnicos   (cada técnico activo con sus órdenes abiertas: para elegir a quién asignar)
        [HttpGet("CargaTecnicos")]
        [Authorize(Roles = Rol.AsignanTecnico)]
        public async Task<IActionResult> CargaTecnicos()
        {
            return (await _ordenService.ListarCargaTecnicosAsync()).ComoRespuesta();
        }

        // GET api/Ordenes/12   (la orden con los datos de su solicitud; solo las que el rol ve, las demás salen como inexistentes)
        [HttpGet("{numControl:int}")]
        public async Task<IActionResult> Detalle(int numControl)
        {
            return (await _ordenService.ObtenerDetalleAsync(numControl)).ComoRespuesta();
        }

        // GET api/Ordenes/12/Materiales
        [HttpGet("{numControl:int}/Materiales")]
        public async Task<IActionResult> Materiales(int numControl)
        {
            return (await _ordenService.ObtenerMaterialesAsync(numControl)).ComoRespuesta();
        }

        // GET api/Ordenes/SolicitudesDisponibles   (aceptadas y sin orden de trabajo)
        [HttpGet("SolicitudesDisponibles")]
        [Authorize(Roles = Rol.ResuelvenSolicitudes)]
        public async Task<ActionResult<List<SolicitudParaOrdenDto>>> SolicitudesDisponibles()
        {
            return Ok(await _ordenService.ListarSolicitudesSinOrdenAsync());
        }

        // POST api/Ordenes   { folioSolicitud, tipoServicioId, trabajoARealizar, tipoGestion, programa,
        //                      prioridad, ejecucion, tecnicoId, proveedorExterno }
        [HttpPost]
        [Authorize(Roles = Rol.ResuelvenSolicitudes)]
        public async Task<IActionResult> Crear([FromBody] CrearOrdenDto datos)
        {
            return (await _ordenService.CrearAsync(datos)).ComoRespuesta();
        }

        // PUT api/Ordenes/12/Diagnostico   (el técnico asignado empieza a revisar el equipo)
        [HttpPut("{numControl:int}/Diagnostico")]
        [Authorize(Roles = Rol.Tecnico)]
        public async Task<IActionResult> IniciarDiagnostico(int numControl)
        {
            return (await _dictamenService.IniciarDiagnosticoAsync(numControl)).ComoRespuesta();
        }

        // POST api/Ordenes/12/Dictamen   multipart/form-data: descripcion, requiereCompra, costoEstimado, refacciones,
        //                                diasEstimados y de 1 a 6 archivos "fotos" (JPG o PNG, hasta 5 MB cada una)
        [HttpPost("{numControl:int}/Dictamen")]
        [Authorize(Roles = Rol.Tecnico)]
        [RequestSizeLimit(LimitePeticionDictamen)]
        [RequestFormLimits(MultipartBodyLengthLimit = LimitePeticionDictamen)]
        [EnableRateLimiting("dictamen")]
        public async Task<IActionResult> EmitirDictamen(int numControl, [FromForm] EmitirDictamenForm formulario)
        {
            if (formulario.Fotos.Count > Dictamen.MaximoFotos)
                return BadRequest(new { mensaje = $"Un dictamen lleva como máximo {Dictamen.MaximoFotos} fotos." });

            // Antes de cargar hasta 30 MB en memoria se comprueba que la orden es de este técnico y está lista para el dictamen
            var permiso = await _dictamenService.PuedeEmitirDictamenAsync(numControl);
            if (!permiso.Exito) return permiso.ComoRespuesta();

            // Se lee cada foto con tope: no se confía en el tamaño que declara el cliente
            var fotos = new List<byte[]>();
            foreach (var archivo in formulario.Fotos)
            {
                var contenido = await LeerConTopeAsync(archivo, Dictamen.MaximoBytesPorFoto);
                if (contenido is null)
                    return BadRequest(new { mensaje = $"Cada foto debe pesar como máximo {Dictamen.MaximoBytesPorFoto / (1024 * 1024)} MB." });
                fotos.Add(contenido);
            }

            decimal? costo = null;
            // Sin compra el costo se descarta, así que solo se convierte cuando importa
            if (formulario.RequiereCompra && !string.IsNullOrWhiteSpace(formulario.CostoEstimado))
            {
                if (!decimal.TryParse(formulario.CostoEstimado.Trim(), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var valor))
                    return BadRequest(new { mensaje = "El costo estimado no es un número válido (usa punto decimal, por ejemplo 1500.50)." });
                costo = valor;
            }

            var datos = new EmitirDictamenDto
            {
                Descripcion = formulario.Descripcion ?? string.Empty,
                RequiereCompra = formulario.RequiereCompra,
                CostoEstimado = costo,
                Refacciones = formulario.Refacciones,
                DiasEstimados = formulario.DiasEstimados
            };
            return (await _dictamenService.EmitirDictamenAsync(numControl, datos, fotos)).ComoRespuesta();
        }

        // PUT api/Ordenes/12/Pausa   { motivo }   (el técnico asignado detiene la reparación; en las externas, el jefe ejecutor)
        [HttpPut("{numControl:int}/Pausa")]
        [Authorize(Roles = Rol.EjecutanOrden)]
        public async Task<IActionResult> Pausar(int numControl, [FromBody] PausarOrdenDto datos)
        {
            return (await _ejecucionService.PausarAsync(numControl, datos?.Motivo)).ComoRespuesta();
        }

        // PUT api/Ordenes/12/Reanudar   (el técnico asignado retoma la reparación; en las externas, el jefe ejecutor)
        [HttpPut("{numControl:int}/Reanudar")]
        [Authorize(Roles = Rol.EjecutanOrden)]
        public async Task<IActionResult> Reanudar(int numControl)
        {
            return (await _ejecucionService.ReanudarAsync(numControl)).ComoRespuesta();
        }

        // PUT api/Ordenes/12/Finalizar   { trabajoRealizado, materiales: [{ materialId, cantidad }] }
        // (el técnico asignado termina el trabajo físico; en las externas, el jefe ejecutor. Los materiales se descuentan del almacén)
        [HttpPut("{numControl:int}/Finalizar")]
        [Authorize(Roles = Rol.EjecutanOrden)]
        public async Task<IActionResult> Finalizar(int numControl, [FromBody] FinalizarOrdenDto datos)
        {
            return (await _ejecucionService.FinalizarAsync(numControl, datos?.TrabajoRealizado, datos?.Materiales)).ComoRespuesta();
        }

        // GET api/Ordenes/12/Dictamen   (el dictamen y los datos de sus fotos)
        [HttpGet("{numControl:int}/Dictamen")]
        public async Task<IActionResult> ObtenerDictamen(int numControl)
        {
            return (await _dictamenService.ObtenerAsync(numControl)).ComoRespuesta();
        }

        // GET api/Ordenes/12/Dictamen/Fotos/5   (la imagen; no hay forma de reemplazarla ni borrarla)
        [HttpGet("{numControl:int}/Dictamen/Fotos/{evidenciaId:int}")]
        public async Task<IActionResult> FotoDelDictamen(int numControl, int evidenciaId)
        {
            var resultado = await _dictamenService.AbrirFotoAsync(numControl, evidenciaId);
            if (!resultado.Exito) return resultado.ComoRespuesta();

            // Siempre con el tipo detectado al subirla y sin que el navegador adivine otro (nunca se interpreta como HTML)
            Response.Headers["X-Content-Type-Options"] = "nosniff";
            Response.Headers["Cache-Control"] = "private, no-store";
            // Si algún navegador mostrara el archivo como documento, no podría ejecutar nada ni cargar recursos
            Response.Headers["Content-Security-Policy"] = "default-src 'none'; sandbox";
            return File(resultado.Valor!.Contenido, resultado.Valor.TipoContenido);
        }

        // PUT api/Ordenes/12/Autorizacion/Validar   (el jefe ejecutor valida el dictamen: PorValidar -> PorVoBo)
        [HttpPut("{numControl:int}/Autorizacion/Validar")]
        [Authorize(Roles = Rol.ValidanAutorizacion)]
        public async Task<IActionResult> ValidarAutorizacion(int numControl)
        {
            return (await _autorizacionService.ValidarAsync(numControl)).ComoRespuesta();
        }

        // PUT api/Ordenes/12/Autorizacion/VistoBueno   (el subdirector: PorVoBo -> PorPresupuesto)
        [HttpPut("{numControl:int}/Autorizacion/VistoBueno")]
        [Authorize(Roles = Rol.DanVistoBueno)]
        public async Task<IActionResult> DarVistoBueno(int numControl)
        {
            return (await _autorizacionService.DarVistoBuenoAsync(numControl)).ComoRespuesta();
        }

        // POST api/Ordenes/12/Autorizacion/Autorizar   multipart/form-data: partida (5 dígitos), montoAutorizado,
        //                                              motivoCambioMonto y el archivo "cotizacion" (PDF, JPG o PNG, hasta 5 MB)
        // (Finanzas; la orden queda Autorizada y pasa a EnProceso)
        [HttpPost("{numControl:int}/Autorizacion/Autorizar")]
        [Authorize(Roles = Rol.AutorizanGasto)]
        [RequestSizeLimit(LimitePeticionAutorizar)]
        [RequestFormLimits(MultipartBodyLengthLimit = LimitePeticionAutorizar)]
        [EnableRateLimiting("dictamen")]
        public async Task<IActionResult> Autorizar(int numControl, [FromForm] AutorizarOrdenForm formulario)
        {
            // Antes de cargar la cotización en memoria se comprueba que el usuario puede y que la orden está en su paso
            var permiso = await _autorizacionService.PuedeAutorizarAsync(numControl);
            if (!permiso.Exito) return permiso.ComoRespuesta();

            if (formulario.Cotizacion is null)
                return BadRequest(new { mensaje = "Adjunta la cotización (PDF, JPG o PNG)." });
            var cotizacion = await LeerConTopeAsync(formulario.Cotizacion, CotizacionOrden.MaximoBytes);
            if (cotizacion is null)
                return BadRequest(new { mensaje = $"La cotización debe pesar como máximo {CotizacionOrden.MaximoBytes / (1024 * 1024)} MB." });

            decimal? monto = null;
            if (!string.IsNullOrWhiteSpace(formulario.MontoAutorizado))
            {
                if (!decimal.TryParse(formulario.MontoAutorizado.Trim(), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var valor))
                    return BadRequest(new { mensaje = "El monto autorizado no es un número válido (usa punto decimal, por ejemplo 1500.50)." });
                monto = valor;
            }

            var datos = new AutorizarOrdenDto
            {
                Partida = formulario.Partida,
                MontoAutorizado = monto,
                MotivoCambioMonto = formulario.MotivoCambioMonto
            };
            return (await _autorizacionService.AutorizarAsync(numControl, datos, cotizacion)).ComoRespuesta();
        }

        // PUT api/Ordenes/12/Autorizacion/Rechazar   { motivo }   (quien tiene el paso actual; la orden queda con la autorización Rechazada)
        [HttpPut("{numControl:int}/Autorizacion/Rechazar")]
        [Authorize(Roles = Rol.RechazanAutorizacion)]
        public async Task<IActionResult> RechazarAutorizacion(int numControl, [FromBody] MotivoDto datos)
        {
            return (await _autorizacionService.RechazarAsync(numControl, datos?.Motivo)).ComoRespuesta();
        }

        // PUT api/Ordenes/12/Autorizacion/Reabrir   { motivo }   (el jefe ejecutor la regresa al principio con una nota)
        [HttpPut("{numControl:int}/Autorizacion/Reabrir")]
        [Authorize(Roles = Rol.ResuelvenRechazo)]
        public async Task<IActionResult> ReabrirAutorizacion(int numControl, [FromBody] MotivoDto datos)
        {
            return (await _autorizacionService.ReabrirAsync(numControl, datos?.Motivo)).ComoRespuesta();
        }

        // PUT api/Ordenes/12/Autorizacion/Cancelar   { motivo }   (el jefe ejecutor cancela la orden con la autorización rechazada)
        [HttpPut("{numControl:int}/Autorizacion/Cancelar")]
        [Authorize(Roles = Rol.ResuelvenRechazo)]
        public async Task<IActionResult> CancelarPorRechazo(int numControl, [FromBody] MotivoDto datos)
        {
            return (await _autorizacionService.CancelarAsync(numControl, datos?.Motivo)).ComoRespuesta();
        }

        // GET api/Ordenes/12/Autorizacion   (el estado del gasto, la partida, el monto y el historial de decisiones)
        [HttpGet("{numControl:int}/Autorizacion")]
        public async Task<IActionResult> ObtenerAutorizacion(int numControl)
        {
            return (await _autorizacionService.ObtenerAsync(numControl)).ComoRespuesta();
        }

        // GET api/Ordenes/12/Pdf   (el expediente de auditoría de la orden, en cualquier estado; solo de las órdenes que el rol ve)
        [HttpGet("{numControl:int}/Pdf")]
        [EnableRateLimiting("pdf")]
        public async Task<IActionResult> Pdf(int numControl)
        {
            var resultado = await _pdfService.GenerarAsync(numControl);
            if (!resultado.Exito) return resultado.ComoRespuesta();

            // Es una descarga con el tipo fijo; nada de lo que trae se interpreta como HTML
            Response.Headers["X-Content-Type-Options"] = "nosniff";
            Response.Headers["Cache-Control"] = "private, no-store";
            Response.Headers["Content-Security-Policy"] = "default-src 'none'; sandbox";
            return File(resultado.Valor!.Contenido, "application/pdf", resultado.Valor.NombreArchivo);
        }

        // GET api/Ordenes/12/Autorizacion/Cotizacion   (el archivo; no hay forma de reemplazarlo ni borrarlo)
        [HttpGet("{numControl:int}/Autorizacion/Cotizacion")]
        public async Task<IActionResult> Cotizacion(int numControl)
        {
            var resultado = await _autorizacionService.AbrirCotizacionAsync(numControl);
            if (!resultado.Exito) return resultado.ComoRespuesta();

            Response.Headers["X-Content-Type-Options"] = "nosniff";
            Response.Headers["Cache-Control"] = "private, no-store";
            Response.Headers["Content-Security-Policy"] = "default-src 'none'; sandbox";
            // Un PDF se descarga (nunca se abre dentro de la página); una imagen se muestra
            return resultado.Valor!.TipoContenido == "application/pdf"
                ? File(resultado.Valor.Contenido, resultado.Valor.TipoContenido, $"cotizacion-orden-{numControl}.pdf")
                : File(resultado.Valor.Contenido, resultado.Valor.TipoContenido);
        }

        // Devuelve null si el archivo pasa del tope
        private static async Task<byte[]?> LeerConTopeAsync(IFormFile archivo, int maximoBytes)
        {
            if (archivo.Length > maximoBytes) return null;

            // Se reserva exactamente el tamaño declarado (ya revisado contra el tope) y se lee de una vez, sin copias.
            // Si el archivo trae más bytes de los que declaró, se rechaza
            var contenido = new byte[archivo.Length];
            await using var flujo = archivo.OpenReadStream();
            await flujo.ReadExactlyAsync(contenido);
            return await flujo.ReadAsync(new byte[1]) == 0 ? contenido : null;
        }

        // PUT api/Ordenes/12/Cancelacion   { motivo }   (jefe ejecutor; cualquier orden que no esté cerrada ni cancelada y sin préstamos abiertos)
        [HttpPut("{numControl:int}/Cancelacion")]
        [Authorize(Roles = Rol.CancelanOrden)]
        public async Task<IActionResult> Cancelar(int numControl, [FromBody] MotivoDto datos)
        {
            return (await _ordenService.CancelarAsync(numControl, datos?.Motivo)).ComoRespuesta();
        }

        // PUT api/Ordenes/12/Tecnico   { tecnicoId }   (jefe de oficina; el jefe ejecutor como respaldo)
        [HttpPut("{numControl:int}/Tecnico")]
        [Authorize(Roles = Rol.AsignanTecnico)]
        public async Task<IActionResult> AsignarTecnico(int numControl, [FromBody] AsignarTecnicoDto datos)
        {
            return (await _ordenService.AsignarTecnicoAsync(numControl, datos.TecnicoId)).ComoRespuesta();
        }
    }
}
