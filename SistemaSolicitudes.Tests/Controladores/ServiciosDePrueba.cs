using SistemaSolicitudesApplication.Areas;
using SistemaSolicitudesApplication.Auditoria;
using SistemaSolicitudesApplication.Auth;
using SistemaSolicitudesApplication.Busqueda;
using SistemaSolicitudesApplication.Catalogos;
using SistemaSolicitudesApplication.Common;
using SistemaSolicitudesApplication.Dashboard;
using SistemaSolicitudesApplication.Ordenes;
using SistemaSolicitudesApplication.Solicitudes;

namespace SistemaSolicitudes.Tests.Controladores
{
    // Dobles de los servicios para probar los controladores sin base de datos: guardan con qué se les llamó y devuelven lo que
    // la prueba les indique
    internal sealed class OrdenServiceDePrueba : IOrdenService
    {
        public FiltroOrdenes? Filtro;
        public CrearOrdenDto? Creada;
        public (int NumControl, int TecnicoId)? Asignado;
        public int? MaterialesDe;
        public int? DetalleDe;
        public ResultadoServicio ResultadoAsignar = ResultadoServicio.Ok();
        public (int NumControl, string? Motivo)? Cancelada;
        public ResultadoServicio ResultadoCancelar = ResultadoServicio.Ok();
        public ResultadoServicio<OrdenCreadaDto> ResultadoCrear = ResultadoServicio<OrdenCreadaDto>.Ok(new OrdenCreadaDto { NumControl = 9 });

        public Task<ResultadoServicio<PaginaDto<OrdenListaDto>>> ListarAsync(FiltroOrdenes filtro)
        {
            Filtro = filtro;
            return Task.FromResult(ResultadoServicio<PaginaDto<OrdenListaDto>>.Ok(new PaginaDto<OrdenListaDto> { Total = 1 }));
        }

        public bool CargaPedida;

        public Task<ResultadoServicio<List<CargaTecnicoDto>>> ListarCargaTecnicosAsync()
        {
            CargaPedida = true;
            return Task.FromResult(ResultadoServicio<List<CargaTecnicoDto>>.Ok([]));
        }

        public Task<ResultadoServicio<OrdenDetalleDto>> ObtenerDetalleAsync(int numControl)
        {
            DetalleDe = numControl;
            return Task.FromResult(ResultadoServicio<OrdenDetalleDto>.Ok(new OrdenDetalleDto { NumControl = numControl }));
        }

        public Task<ResultadoServicio<List<OrdenMaterialDto>>> ObtenerMaterialesAsync(int numControl)
        {
            MaterialesDe = numControl;
            return Task.FromResult(ResultadoServicio<List<OrdenMaterialDto>>.Ok([]));
        }

        public Task<List<SolicitudParaOrdenDto>> ListarSolicitudesSinOrdenAsync() =>
            Task.FromResult(new List<SolicitudParaOrdenDto> { new() { Folio = "SOL-26-001" } });

        public Task<ResultadoServicio<OrdenCreadaDto>> CrearAsync(CrearOrdenDto datos)
        {
            Creada = datos;
            return Task.FromResult(ResultadoCrear);
        }

        public Task<ResultadoServicio> AsignarTecnicoAsync(int numControl, int tecnicoId)
        {
            Asignado = (numControl, tecnicoId);
            return Task.FromResult(ResultadoAsignar);
        }

        public Task<ResultadoServicio> CancelarAsync(int numControl, string? motivo)
        {
            Cancelada = (numControl, motivo);
            return Task.FromResult(ResultadoCancelar);
        }
    }

    internal sealed class DictamenServiceDePrueba : IDictamenService
    {
        public int Diagnosticos;
        public int ConsultasPuedeEmitir;
        public ResultadoServicio PuedeEmitir = ResultadoServicio.Ok();
        public (int NumControl, EmitirDictamenDto Datos, IReadOnlyList<byte[]> Fotos)? Emitido;
        public ResultadoServicio<EvidenciaArchivoDto> Foto = ResultadoServicio<EvidenciaArchivoDto>.NoEncontrado("No existe esa foto.");
        public (int NumControl, int EvidenciaId)? FotoPedida;

        public Task<ResultadoServicio> IniciarDiagnosticoAsync(int numControl)
        {
            Diagnosticos++;
            return Task.FromResult(ResultadoServicio.Ok());
        }

        public Task<ResultadoServicio> PuedeEmitirDictamenAsync(int numControl)
        {
            ConsultasPuedeEmitir++;
            return Task.FromResult(PuedeEmitir);
        }

        public Task<ResultadoServicio<DictamenDto>> EmitirDictamenAsync(int numControl, EmitirDictamenDto datos, IReadOnlyList<byte[]> fotos)
        {
            Emitido = (numControl, datos, fotos);
            return Task.FromResult(ResultadoServicio<DictamenDto>.Ok(new DictamenDto { NumControl = numControl }));
        }

        public Task<ResultadoServicio<DictamenDto>> ObtenerAsync(int numControl) =>
            Task.FromResult(ResultadoServicio<DictamenDto>.Ok(new DictamenDto { NumControl = numControl }));

        public Task<ResultadoServicio<EvidenciaArchivoDto>> AbrirFotoAsync(int numControl, int evidenciaId)
        {
            FotoPedida = (numControl, evidenciaId);
            return Task.FromResult(Foto);
        }
    }

    internal sealed class CierreServiceDePrueba : ICierreService
    {
        public (int NumControl, string? Contrasena)? Cerrada;
        public (int NumControl, string? Motivo)? Rechazada;
        public ResultadoServicio Resultado = ResultadoServicio.Ok();

        public Task<ResultadoServicio> CerrarAsync(int numControl, string? contrasena)
        {
            Cerrada = (numControl, contrasena);
            return Task.FromResult(Resultado);
        }

        public Task<ResultadoServicio> RechazarAsync(int numControl, string? motivo)
        {
            Rechazada = (numControl, motivo);
            return Task.FromResult(Resultado);
        }
    }

    internal sealed class OrdenPdfServiceDePrueba : IOrdenPdfService
    {
        public int? Pedida;
        public ResultadoServicio<ArchivoPdfDto>? Resultado;

        public Task<ResultadoServicio<ArchivoPdfDto>> GenerarAsync(int numControl)
        {
            Pedida = numControl;
            return Task.FromResult(Resultado ?? ResultadoServicio<ArchivoPdfDto>.Ok(
                new ArchivoPdfDto { NombreArchivo = $"orden-{numControl}.pdf", Contenido = "%PDF-1.4"u8.ToArray() }));
        }
    }

    internal sealed class EjecucionServiceDePrueba : IEjecucionService
    {
        public (int NumControl, string? Motivo)? Pausada;
        public int? Reanudada;
        public (int NumControl, string? Trabajo, IReadOnlyList<MaterialUsadoDto>? Materiales)? Finalizada;

        public Task<ResultadoServicio> PausarAsync(int numControl, string? motivo)
        {
            Pausada = (numControl, motivo);
            return Task.FromResult(ResultadoServicio.Ok());
        }

        public Task<ResultadoServicio> ReanudarAsync(int numControl)
        {
            Reanudada = numControl;
            return Task.FromResult(ResultadoServicio.Ok());
        }

        public Task<ResultadoServicio> FinalizarAsync(int numControl, string? trabajoRealizado, IReadOnlyList<MaterialUsadoDto>? materiales = null)
        {
            Finalizada = (numControl, trabajoRealizado, materiales);
            return Task.FromResult(ResultadoServicio.Ok());
        }
    }

    internal sealed class AutorizacionServiceDePrueba : IAutorizacionService
    {
        public List<string> Llamadas { get; } = new();
        public string? MotivoRecibido;
        public ResultadoServicio PuedeAutorizar = ResultadoServicio.Ok();
        public (int NumControl, AutorizarOrdenDto Datos, byte[] Cotizacion)? Autorizada;
        public ResultadoServicio<EvidenciaArchivoDto> Cotizacion = ResultadoServicio<EvidenciaArchivoDto>.NoEncontrado("No existe esa cotización.");

        private Task<ResultadoServicio> Registrar(string nombre, string? motivo = null)
        {
            Llamadas.Add(nombre);
            MotivoRecibido = motivo;
            return Task.FromResult(ResultadoServicio.Ok());
        }

        public Task<ResultadoServicio> ValidarAsync(int numControl) => Registrar("Validar");
        public Task<ResultadoServicio> DarVistoBuenoAsync(int numControl) => Registrar("VistoBueno");
        public Task<ResultadoServicio> RechazarAsync(int numControl, string? motivo) => Registrar("Rechazar", motivo);
        public Task<ResultadoServicio> ReabrirAsync(int numControl, string? motivo) => Registrar("Reabrir", motivo);
        public Task<ResultadoServicio> CancelarAsync(int numControl, string? motivo) => Registrar("Cancelar", motivo);

        public Task<ResultadoServicio> PuedeAutorizarAsync(int numControl)
        {
            Llamadas.Add("PuedeAutorizar");
            return Task.FromResult(PuedeAutorizar);
        }

        public Task<ResultadoServicio> AutorizarAsync(int numControl, AutorizarOrdenDto datos, byte[] cotizacion)
        {
            Autorizada = (numControl, datos, cotizacion);
            return Registrar("Autorizar");
        }

        public Task<ResultadoServicio<AutorizacionDto>> ObtenerAsync(int numControl) =>
            Task.FromResult(ResultadoServicio<AutorizacionDto>.Ok(new AutorizacionDto { NumControl = numControl }));

        public Task<ResultadoServicio<EvidenciaArchivoDto>> AbrirCotizacionAsync(int numControl) => Task.FromResult(Cotizacion);
    }

    internal sealed class SolicitudServiceDePrueba : ISolicitudService
    {
        public FiltroSolicitudes? Filtro;
        public string? Folio;
        public string? Correo;
        public string? Motivo;
        public CrearSolicitudDto? Creada;
        public string? Accion;

        public Task<ResultadoServicio<PaginaDto<SolicitudRecienteDto>>> ListarAsync(FiltroSolicitudes filtro)
        {
            Filtro = filtro;
            return Task.FromResult(ResultadoServicio<PaginaDto<SolicitudRecienteDto>>.Ok(new PaginaDto<SolicitudRecienteDto> { Total = 3 }));
        }

        public Task<ResultadoServicio<SolicitudDetalleDto>> ObtenerDetalleAsync(string folio)
        {
            Folio = folio;
            return Task.FromResult(ResultadoServicio<SolicitudDetalleDto>.NoEncontrado($"No existe la solicitud {folio}."));
        }

        public Task<SolicitudesResumenDto> ObtenerResumenAsync() => Task.FromResult(new SolicitudesResumenDto { PorAtender = 4 });

        private Task<ResultadoServicio> Cambio(string accion, string folio, string? motivo = null)
        {
            Accion = accion; Folio = folio; Motivo = motivo;
            return Task.FromResult(ResultadoServicio.Ok());
        }

        public Task<ResultadoServicio> AprobarAsync(string folio) => Cambio("Aprobar", folio);
        public Task<ResultadoServicio> CancelarAsync(string folio) => Cambio("Cancelar", folio);
        public Task<ResultadoServicio> AceptarAsync(string folio) => Cambio("Aceptar", folio);
        public Task<ResultadoServicio> RechazarAsync(string folio, string? motivo) => Cambio("Rechazar", folio, motivo);

        public Task<ResultadoServicio<SolicitudCreadaDto>> CrearAsync(CrearSolicitudDto datos, string correoSolicitante)
        {
            Creada = datos;
            Correo = correoSolicitante;
            return Task.FromResult(ResultadoServicio<SolicitudCreadaDto>.Ok(new SolicitudCreadaDto { Folio = "SOL-26-001" }));
        }
    }

    internal sealed class AreaServiceDePrueba : IAreaService
    {
        public (string Accion, int? Id, GuardarAreaDto? Datos, int? JefeId)? Ultima;

        public Task<List<AreaDto>> ListarAsync() => Task.FromResult(new List<AreaDto> { new() { Id = 1, Nombre = "Dirección" } });

        public Task<ResultadoServicio<AreaDto>> CrearAsync(GuardarAreaDto datos)
        {
            Ultima = ("Crear", null, datos, null);
            return Task.FromResult(ResultadoServicio<AreaDto>.Ok(new AreaDto { Id = 2 }));
        }

        public Task<ResultadoServicio<AreaDto>> ActualizarAsync(int id, GuardarAreaDto datos)
        {
            Ultima = ("Actualizar", id, datos, null);
            return Task.FromResult(ResultadoServicio<AreaDto>.Conflicto("ciclo"));
        }

        public Task<ResultadoServicio<AreaDto>> AsignarJefeAsync(int id, int? jefeId)
        {
            Ultima = ("Jefe", id, null, jefeId);
            return Task.FromResult(ResultadoServicio<AreaDto>.Ok(new AreaDto { Id = id, JefeId = jefeId }));
        }
    }

    internal sealed class AuthServiceDePrueba(ResultadoServicio<LoginRespuestaDto> resultado) : IAuthService
    {
        public LoginRequest? Recibida;

        public Task<ResultadoServicio<LoginRespuestaDto>> LoginAsync(LoginRequest request)
        {
            Recibida = request;
            return Task.FromResult(resultado);
        }
    }

    internal sealed class BitacoraServiceDePrueba : IBitacoraService
    {
        public string? Motivo = "sin llamar";
        public ResultadoServicio<PurgaBitacoraDto> Resultado = ResultadoServicio<PurgaBitacoraDto>.Ok(new PurgaBitacoraDto());

        public Task<ResultadoServicio<PurgaBitacoraDto>> PurgarAsync(string? motivo)
        {
            Motivo = motivo;
            return Task.FromResult(Resultado);
        }

        public Task<ResultadoServicio<PaginaDto<RegistroBitacoraDto>>> ConsultarAsync(FiltroBitacora filtro) =>
            Task.FromResult(ResultadoServicio<PaginaDto<RegistroBitacoraDto>>.Ok(new PaginaDto<RegistroBitacoraDto>()));
    }

    internal sealed class BusquedaServiceDePrueba : IBusquedaService
    {
        public string? Termino = "sin llamar";

        public Task<List<ResultadoBusquedaDto>> BuscarAsync(string? termino)
        {
            Termino = termino;
            return Task.FromResult(new List<ResultadoBusquedaDto> { new() { Tipo = "solicitud", Clave = "SOL-26-001" } });
        }
    }

    internal sealed class CatalogoServiceDePrueba : ICatalogoService
    {
        private static Task<List<OpcionDto>> Lista(string nombre) => Task.FromResult(new List<OpcionDto> { new() { Id = 1, Nombre = nombre } });

        public Task<List<OpcionDto>> ListarAreasAsync() => Lista("areas");
        public Task<List<OpcionDto>> ListarEdificiosAsync() => Lista("edificios");
        public Task<List<OpcionDto>> ListarLugaresAsync(int edificioId) => Lista($"lugares de {edificioId}");
        public Task<List<OpcionDto>> ListarTiposServicioAsync() => Lista("tipos");
        public Task<List<OpcionDto>> ListarTecnicosAsync() => Lista("tecnicos");
        public Task<List<OpcionDto>> ListarCategoriasAsync() => Lista("categorias");
    }

    internal sealed class DashboardServiceDePrueba : IDashboardService
    {
        public Task<DashboardResumenDto> ObtenerResumenAsync() => Task.FromResult(new DashboardResumenDto { SolicitudesPendientes = 7 });
    }
}
