using Microsoft.EntityFrameworkCore;
using SistemaSolicitudesApplication.Common;
using SistemaSolicitudesApplication.Common.Interfaces;
using SistemaSolicitudesCore.Entidades.Auditoria;
using SistemaSolicitudesCore.Entidades.Ordenes;

namespace SistemaSolicitudesApplication.Ordenes
{
    public interface IOrdenPdfService
    {
        // El PDF de auditoría de una orden que el usuario puede ver, en cualquier estado
        Task<ResultadoServicio<ArchivoPdfDto>> GenerarAsync(int numControl);
    }

    // Arma el expediente de la orden con consultas de solo lectura y se lo pasa al generador del PDF
    public class OrdenPdfService : IOrdenPdfService
    {
        private const int MaximoHistorial = 500;

        private readonly IAplicacionDbContext _context;
        private readonly TimeProvider _reloj;
        private readonly IUsuarioActual _usuario;
        private readonly IGeneradorPdfOrden _generador;

        public OrdenPdfService(IAplicacionDbContext context, TimeProvider reloj, IUsuarioActual usuario, IGeneradorPdfOrden generador)
        {
            _context = context;
            _reloj = reloj;
            _usuario = usuario;
            _generador = generador;
        }

        public async Task<ResultadoServicio<ArchivoPdfDto>> GenerarAsync(int numControl)
        {
            if (_usuario.Id is not { } usuarioId)
                return ResultadoServicio<ArchivoPdfDto>.NoAutorizado("Tu sesión es anterior a este cambio. Vuelve a iniciar sesión.");

            // La misma regla de visibilidad que el resto de las órdenes: lo que el rol no ve sale como si no existiera
            var orden = await OrdenesVisibles.Para(_context, _usuario).AsNoTracking()
                .Where(o => o.Num_control == numControl)
                .Select(o => new
                {
                    o.Num_control,
                    o.Folio_Solicitud,
                    o.Estado,
                    o.Autorizacion,
                    o.Prioridad,
                    o.TipoGestion,
                    o.Ejecucion,
                    TipoServicio = o.TipoServicio.Nombre,
                    o.ProveedorExterno,
                    o.ContactoProveedor,
                    Tecnico = o.TecnicoAsignado == null ? null : o.TecnicoAsignado.Nombre + " " + o.TecnicoAsignado.Apellido,
                    o.FechaRealizacion,
                    o.TrabajoARealizar,
                    o.TrabajoRealizado,
                    o.Partida,
                    o.MontoAutorizado,
                    Solicitante = o.Solicitud.Usuario_Solicitante.Nombre + " " + o.Solicitud.Usuario_Solicitante.Apellido,
                    Area = o.Solicitud.Area.Nombre,
                    Edificio = o.Solicitud.Edificio == null ? null : o.Solicitud.Edificio.Nombre,
                    o.Solicitud.LugarFalla,
                    FechaElaboracion = o.Solicitud.Fecha_Elaboracion,
                    Descripcion = o.Solicitud.Descripcion_Servicio,
                    CerradaPor = o.Usuario_Verificador == null ? null : o.Usuario_Verificador.Nombre + " " + o.Usuario_Verificador.Apellido,
                    o.FechaVerificacion
                })
                .FirstOrDefaultAsync();
            if (orden is null)
                return ResultadoServicio<ArchivoPdfDto>.NoEncontrado($"No existe la orden {numControl}.");

            var generadoPor = await _context.Usuarios.AsNoTracking().Where(u => u.Id == usuarioId)
                .Select(u => u.Nombre + " " + u.Apellido).FirstOrDefaultAsync();

            var expediente = new ExpedienteOrdenDto
            {
                NumControl = orden.Num_control,
                Folio = orden.Folio_Solicitud,
                Estado = Texto(orden.Estado),
                Autorizacion = Texto(orden.Autorizacion),
                Prioridad = orden.Prioridad.ToString(),
                TipoGestion = orden.TipoGestion.ToString(),
                Ejecucion = orden.Ejecucion.ToString(),
                TipoServicio = orden.TipoServicio,
                ProveedorExterno = orden.ProveedorExterno,
                ContactoProveedor = orden.ContactoProveedor,
                Tecnico = orden.Tecnico,
                FechaRealizacion = orden.FechaRealizacion,
                TrabajoARealizar = orden.TrabajoARealizar,
                TrabajoRealizado = orden.TrabajoRealizado,
                Solicitante = orden.Solicitante,
                Area = orden.Area,
                Edificio = orden.Edificio,
                LugarFalla = orden.LugarFalla,
                FechaElaboracion = orden.FechaElaboracion,
                DescripcionSolicitud = orden.Descripcion,
                Partida = orden.Partida,
                MontoAutorizado = orden.MontoAutorizado,
                CerradaPor = orden.CerradaPor,
                FechaCierre = orden.FechaVerificacion,
                GeneradoPor = generadoPor ?? string.Empty,
                Generado = _reloj.GetLocalNow().DateTime
            };

            expediente.Dictamen = await _context.Dictamenes.AsNoTracking()
                .Where(d => d.Num_Control == numControl)
                .Select(d => new DictamenDto
                {
                    Id = d.Id,
                    NumControl = d.Num_Control,
                    Tecnico = d.Tecnico.Nombre + " " + d.Tecnico.Apellido,
                    Fecha = d.Fecha,
                    Descripcion = d.Descripcion,
                    RequiereCompra = d.RequiereCompra,
                    CostoEstimado = d.CostoEstimado,
                    Refacciones = d.Refacciones,
                    DiasEstimados = d.Orden.DiasEstimados,
                    Fotos = d.Evidencias.OrderBy(f => f.Id).Select(f => new EvidenciaDto
                    {
                        Id = f.Id,
                        TipoContenido = f.TipoContenido,
                        Tamano = f.Tamano,
                        HashSha256 = f.HashSha256,
                        Fecha = f.Fecha
                    }).ToList()
                })
                .FirstOrDefaultAsync();

            expediente.Cotizacion = await _context.CotizacionesOrden.AsNoTracking()
                .Where(c => c.Num_Control == numControl)
                .Select(c => new EvidenciaDto
                {
                    Id = c.Id,
                    TipoContenido = c.TipoContenido,
                    Tamano = c.Tamano,
                    HashSha256 = c.HashSha256,
                    Fecha = c.Fecha
                })
                .FirstOrDefaultAsync();

            // Las decisiones salen de la tabla inmutable (la purga de la bitácora no las toca), una fila por decisión y por ronda
            var decisiones = await _context.DecisionesAutorizacion.AsNoTracking()
                .Where(d => d.Num_Control == numControl)
                .OrderBy(d => d.Fecha).ThenBy(d => d.Id)
                .Select(d => new
                {
                    d.Paso,
                    d.Resolucion,
                    Usuario = d.Usuario.Nombre + " " + d.Usuario.Apellido,
                    d.Fecha,
                    d.Motivo,
                    d.Partida,
                    d.MontoAutorizado
                })
                .ToListAsync();
            expediente.Decisiones = decisiones.Select(d => new DecisionAutorizacionDto
            {
                Paso = Texto(d.Paso),
                Resolucion = d.Resolucion.ToString(),
                Usuario = d.Usuario,
                Fecha = d.Fecha,
                Motivo = d.Motivo,
                Partida = d.Partida,
                MontoAutorizado = d.MontoAutorizado
            }).ToList();

            expediente.Materiales = await _context.OrdenMateriales.AsNoTracking()
                .Where(m => m.Num_Control == numControl)
                .OrderBy(m => m.Material.Nombre)
                .Select(m => new OrdenMaterialDto
                {
                    Nombre = m.Material.Nombre,
                    Cantidad = m.Cantidad_Utilizada,
                    UnidadMedida = m.Material.UnidadMedida
                })
                .ToListAsync();

            // La bitácora de una solicitud puede crecer sin límite: el PDF lleva los últimos MaximoHistorial registros y dice cuántos omite
            var claveOrden = numControl.ToString();
            var bitacora = _context.Bitacora.AsNoTracking()
                .Where(b => (b.Entidad == EntidadBitacora.Orden && b.Clave == claveOrden)
                         || (b.Entidad == EntidadBitacora.Solicitud && b.Clave == orden.Folio_Solicitud));
            // shortcut: el conteo y la lectura son dos consultas; si entra un registro entre ambas, "omitidos" puede salir con una unidad de diferencia
            var totalHistorial = await bitacora.CountAsync();
            var recientes = await bitacora
                .OrderByDescending(b => b.Fecha).ThenByDescending(b => b.Id)
                .Take(MaximoHistorial)
                .Select(b => new RegistroHistorialDto
                {
                    Fecha = b.Fecha,
                    Ambito = b.Entidad,
                    Accion = b.Accion,
                    Usuario = b.Usuario.Nombre + " " + b.Usuario.Apellido,
                    Detalle = b.Detalle
                })
                .ToListAsync();
            recientes.Reverse();
            expediente.Historial = recientes;
            expediente.HistorialOmitido = Math.Max(0, totalHistorial - MaximoHistorial);

            return ResultadoServicio<ArchivoPdfDto>.Ok(new ArchivoPdfDto
            {
                NombreArchivo = $"orden-{numControl}.pdf",
                Contenido = _generador.Generar(expediente)
            });
        }

        private static string Texto(EstadoOrden estado) => estado switch
        {
            EstadoOrden.PorAsignar => "Por asignar",
            EstadoOrden.EnDiagnostico => "En diagnóstico",
            EstadoOrden.EnProceso => "En proceso",
            EstadoOrden.EnPausa => "En pausa",
            EstadoOrden.FinalizadaTecnico => "Finalizada por el técnico",
            _ => estado.ToString()
        };

        // También sirve para el paso de una decisión (PorValidar, PorVoBo, PorPresupuesto) y para la autorización de la orden
        private static string Texto(AutorizacionOrden autorizacion) => autorizacion switch
        {
            AutorizacionOrden.NoRequiere => "No requiere",
            AutorizacionOrden.PorValidar => "Por validar",
            AutorizacionOrden.PorVoBo => "Por visto bueno",
            AutorizacionOrden.PorPresupuesto => "Por presupuesto",
            _ => autorizacion.ToString()
        };
    }
}
