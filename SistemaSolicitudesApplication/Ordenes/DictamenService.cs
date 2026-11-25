using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using SistemaSolicitudesApplication.Common;
using SistemaSolicitudesApplication.Common.Interfaces;
using SistemaSolicitudesCore.Entidades.Auditoria;
using SistemaSolicitudesCore.Entidades.Ordenes;
using SistemaSolicitudesCore.Entidades.Usuarios;
using System.Security.Cryptography;

namespace SistemaSolicitudesApplication.Ordenes
{
    public interface IDictamenService
    {
        Task<ResultadoServicio> IniciarDiagnosticoAsync(int numControl);
        // Revisa lo mismo que EmitirDictamenAsync antes de leer las fotos, para no cargar 30 MB en memoria por una petición que se va a rechazar
        Task<ResultadoServicio> PuedeEmitirDictamenAsync(int numControl);
        Task<ResultadoServicio<DictamenDto>> EmitirDictamenAsync(int numControl, EmitirDictamenDto datos, IReadOnlyList<byte[]> fotos);
        Task<ResultadoServicio<DictamenDto>> ObtenerAsync(int numControl);
        Task<ResultadoServicio<EvidenciaArchivoDto>> AbrirFotoAsync(int numControl, int evidenciaId);
    }

    // El diagnóstico del técnico y su dictamen con fotos de evidencia. Solo el técnico asignado puede iniciar el diagnóstico
    // y emitir el dictamen; el dictamen y sus fotos no se pueden editar, reemplazar ni borrar
    public class DictamenService : IDictamenService
    {
        private const int MaximoDescripcion = 1000;
        private const int MaximoRefacciones = 500;
        private const decimal MaximoCosto = 99_999_999.99m;

        private readonly IAplicacionDbContext _context;
        private readonly TimeProvider _reloj;
        private readonly IUsuarioActual _usuario;
        private readonly IAlmacenEvidencias _almacen;
        private readonly ILogger<DictamenService> _logger;

        public DictamenService(IAplicacionDbContext context, TimeProvider reloj, IUsuarioActual usuario,
            IAlmacenEvidencias almacen, ILogger<DictamenService> logger)
        {
            _context = context;
            _reloj = reloj;
            _usuario = usuario;
            _almacen = almacen;
            _logger = logger;
        }

        private DateTime Ahora() => _reloj.GetLocalNow().DateTime;

        private const string MensajeSesionAnterior = "Tu sesión es anterior a este cambio. Vuelve a iniciar sesión.";

        // Asignada -> EnDiagnostico: el técnico asignado llegó al sitio y empieza a revisar el equipo
        public async Task<ResultadoServicio> IniciarDiagnosticoAsync(int numControl)
        {
            if (_usuario.Id is not { } usuarioId) return ResultadoServicio.NoAutorizado(MensajeSesionAnterior);
            if (_usuario.Rol != Rol.Tecnico)
                return ResultadoServicio.Prohibido("Solo el técnico asignado puede iniciar el diagnóstico.");

            // Un técnico solo encuentra las órdenes que tiene asignadas
            var orden = await OrdenesVisibles.Para(_context, _usuario).FirstOrDefaultAsync(o => o.Num_control == numControl);
            if (orden is null)
                return ResultadoServicio.NoEncontrado($"No existe la orden {numControl}.");
            if (orden.Estado != EstadoOrden.Asignada)
                return ResultadoServicio.Conflicto("El diagnóstico solo se inicia en una orden asignada.");
            // Una externa la hace un proveedor y su gasto lo autoriza Finanzas: no pasa por diagnóstico ni dictamen del técnico
            if (!EsDiagnosticableSinGasto(orden))
                return ResultadoServicio.Conflicto("Esta orden no pasa por diagnóstico del técnico: es externa o tiene el gasto en autorización.");

            orden.Estado = EstadoOrden.EnDiagnostico;
            _context.Bitacora.Add(RegistroBitacora.Crear(EntidadBitacora.Orden, orden.Num_control.ToString(),
                AccionBitacora.DiagnosticoIniciado, usuarioId, Ahora()));
            try
            {
                // Estado y el técnico asignado son tokens de concurrencia: si la reasignaron mientras tanto, no se guarda
                await _context.SaveChangesAsync();
                return ResultadoServicio.Ok();
            }
            catch (DbUpdateConcurrencyException)
            {
                return ResultadoServicio.Conflicto("La orden cambió mientras la abrías. Actualiza la lista e inténtalo de nuevo.");
            }
        }

        // Interna y sin autorización de gasto abierta: el dictamen es lo que decide si hace falta una
        private static bool EsDiagnosticableSinGasto(OrdenDeTrabajo orden) =>
            orden.Ejecucion == TipoEjecucion.Interno && orden.Autorizacion == AutorizacionOrden.NoRequiere;

        private static bool CostoValido(decimal? costo) =>
            costo is > 0 and <= MaximoCosto && decimal.Round(costo.Value, 2) == costo;

        // Permiso, dueño, estado y que no tenga ya dictamen. Devuelve el error, o null con la orden cargada
        private async Task<(ResultadoServicio? Error, OrdenDeTrabajo? Orden, int UsuarioId)> ValidarOrdenParaDictamenAsync(int numControl)
        {
            if (_usuario.Id is not { } usuarioId)
                return (ResultadoServicio.NoAutorizado(MensajeSesionAnterior), null, 0);
            if (_usuario.Rol != Rol.Tecnico)
                return (ResultadoServicio.Prohibido("Solo el técnico asignado puede emitir el dictamen."), null, 0);

            var orden = await OrdenesVisibles.Para(_context, _usuario).FirstOrDefaultAsync(o => o.Num_control == numControl);
            if (orden is null)
                return (ResultadoServicio.NoEncontrado($"No existe la orden {numControl}."), null, 0);
            if (orden.TecnicoIdAsignado != usuarioId)
                return (ResultadoServicio.Prohibido("Solo el técnico asignado puede emitir el dictamen."), null, 0);
            if (orden.Estado != EstadoOrden.EnDiagnostico)
                return (ResultadoServicio.Conflicto("El dictamen se emite durante el diagnóstico. Primero inicia el diagnóstico."), null, 0);
            // Sin esto, un dictamen sin compra pondría la orden en EnProceso saltándose una autorización de gasto pendiente o rechazada
            if (!EsDiagnosticableSinGasto(orden))
                return (ResultadoServicio.Conflicto("Esta orden no admite dictamen del técnico: es externa o tiene el gasto en autorización."), null, 0);
            if (await _context.Dictamenes.AnyAsync(d => d.Num_Control == numControl))
                return (ResultadoServicio.Conflicto("Esta orden ya tiene dictamen y no se puede reemplazar."), null, 0);

            return (null, orden, usuarioId);
        }

        public async Task<ResultadoServicio> PuedeEmitirDictamenAsync(int numControl)
        {
            var (error, _, _) = await ValidarOrdenParaDictamenAsync(numControl);
            return error ?? ResultadoServicio.Ok();
        }

        // Emite el dictamen con sus fotos de una sola vez: se guardan todas o ninguna. Sin compra (camino A) la orden pasa
        // a EnProceso; con compra (camino B) queda en EnDiagnostico con la autorización por validar
        public async Task<ResultadoServicio<DictamenDto>> EmitirDictamenAsync(int numControl, EmitirDictamenDto datos, IReadOnlyList<byte[]> fotos)
        {
            static ResultadoServicio<DictamenDto> Invalido(string mensaje) => ResultadoServicio<DictamenDto>.Invalido(mensaje);

            var (error, orden, usuarioId) = await ValidarOrdenParaDictamenAsync(numControl);
            if (error is not null)
                return ResultadoServicio<DictamenDto>.DesdeError(error);

            // ---- Datos del dictamen ----
            var descripcion = datos.Descripcion?.Trim();
            if (string.IsNullOrEmpty(descripcion))
                return Invalido("Describe el diagnóstico.");
            if (descripcion.Length > MaximoDescripcion)
                return Invalido($"La descripción no puede pasar de {MaximoDescripcion} caracteres.");
            if (datos.Refacciones?.Trim().Length > MaximoRefacciones)
                return Invalido($"Las refacciones no pueden pasar de {MaximoRefacciones} caracteres.");
            if (datos.DiasEstimados is < 1 or > Dictamen.MaximoDiasEstimados)
                return Invalido($"El tiempo estimado debe estar entre 1 y {Dictamen.MaximoDiasEstimados} días.");
            // Más de 2 decimales se rechazan: la columna es decimal(18,2) y redondearía por debajo de cero o por encima del tope
            if (datos.RequiereCompra && !CostoValido(datos.CostoEstimado))
                return Invalido("Si requiere compra, escribe el costo estimado (mayor a cero y con máximo 2 decimales).");

            // ---- Fotos: se revisan todas antes de guardar alguna ----
            if (fotos.Count < Dictamen.MinimoFotos)
                return Invalido("Agrega al menos una foto del estado en que encontraste el equipo.");
            if (fotos.Count > Dictamen.MaximoFotos)
                return Invalido($"Un dictamen lleva como máximo {Dictamen.MaximoFotos} fotos.");

            var tipos = new List<(string Tipo, string Extension)>();
            for (var i = 0; i < fotos.Count; i++)
            {
                if (fotos[i].Length == 0 || fotos[i].Length > Dictamen.MaximoBytesPorFoto)
                    return Invalido($"La foto {i + 1} debe pesar entre 1 byte y {Dictamen.MaximoBytesPorFoto / (1024 * 1024)} MB.");
                if (TipoImagen.Detectar(fotos[i]) is not { } tipo)
                    return Invalido($"La foto {i + 1} no es un JPG o PNG válido.");
                tipos.Add(tipo);
            }

            // ---- Guardado: archivos primero, luego una sola grabación en la base ----
            var guardados = new List<string>();
            try
            {
                var dictamen = Dictamen.Crear(numControl, usuarioId, descripcion, datos.RequiereCompra,
                    datos.CostoEstimado, datos.Refacciones, Ahora());

                for (var i = 0; i < fotos.Count; i++)
                {
                    var nombre = await _almacen.GuardarAsync(fotos[i], tipos[i].Extension);
                    guardados.Add(nombre);
                    var hash = Convert.ToHexString(SHA256.HashData(fotos[i])).ToLowerInvariant();
                    dictamen.AgregarEvidencia(nombre, tipos[i].Tipo, fotos[i].Length, hash, Ahora());
                }

                _context.Dictamenes.Add(dictamen);
                orden!.DiasEstimados = datos.DiasEstimados;
                if (datos.RequiereCompra)
                {
                    orden.Autorizacion = AutorizacionOrden.PorValidar;
                }
                else
                {
                    orden.Autorizacion = AutorizacionOrden.NoRequiere;
                    orden.Estado = EstadoOrden.EnProceso;
                }

                _context.Bitacora.Add(RegistroBitacora.Crear(EntidadBitacora.Orden, orden.Num_control.ToString(),
                    AccionBitacora.DictamenEmitido, usuarioId, Ahora(),
                    $"{(datos.RequiereCompra ? "Requiere compra" : "Sin compra")}; {datos.DiasEstimados} día(s); {fotos.Count} foto(s)."));

                await _context.SaveChangesAsync();
            }
            catch (DbUpdateException ex)
            {
                await DescartarSiNoSeGuardoAsync(guardados);
                // LlaveDuplicadaException es el índice único: otra petición ya emitió el dictamen. Cualquier otra falla
                // (timeout, deadlock, trigger) no debe hacerle creer al técnico que el dictamen ya existe
                if (ex is DbUpdateConcurrencyException)
                    return ResultadoServicio<DictamenDto>.Conflicto("La orden cambió mientras emitías el dictamen. Actualiza e inténtalo de nuevo.");
                if (ex is LlaveDuplicadaException)
                    return ResultadoServicio<DictamenDto>.Conflicto("Esta orden ya tiene dictamen y no se puede reemplazar.");
                _logger.LogError(ex, "No se pudo guardar el dictamen de la orden {Orden}", numControl);
                return ResultadoServicio<DictamenDto>.Conflicto("No se pudo guardar el dictamen. Revisa la orden e inténtalo de nuevo.");
            }
            catch
            {
                await DescartarSiNoSeGuardoAsync(guardados);
                throw;
            }

            return await ObtenerAsync(numControl);
        }

        // Primero se comprueba que la orden le toca ver (en otra consulta: el filtro por rol no se puede traducir a SQL dentro de ésta)
        private Task<bool> PuedeVerOrdenAsync(int numControl) =>
            OrdenesVisibles.Para(_context, _usuario).AnyAsync(o => o.Num_control == numControl);

        public async Task<ResultadoServicio<DictamenDto>> ObtenerAsync(int numControl)
        {
            if (!await PuedeVerOrdenAsync(numControl))
                return ResultadoServicio<DictamenDto>.NoEncontrado($"La orden {numControl} no tiene dictamen.");

            var dictamen = await _context.Dictamenes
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

            return dictamen is null
                ? ResultadoServicio<DictamenDto>.NoEncontrado($"La orden {numControl} no tiene dictamen.")
                : ResultadoServicio<DictamenDto>.Ok(dictamen);
        }

        // Una foto solo la ve quien puede ver la orden; una que no le toca ver sale como si no existiera
        public async Task<ResultadoServicio<EvidenciaArchivoDto>> AbrirFotoAsync(int numControl, int evidenciaId)
        {
            if (!await PuedeVerOrdenAsync(numControl))
                return ResultadoServicio<EvidenciaArchivoDto>.NoEncontrado("No existe esa foto.");

            var foto = await _context.EvidenciasDictamen
                .Where(f => f.Id == evidenciaId && f.Dictamen.Num_Control == numControl)
                .Select(f => new { f.Id, f.NombreArchivo, f.TipoContenido })
                .FirstOrDefaultAsync();
            if (foto is null)
                return ResultadoServicio<EvidenciaArchivoDto>.NoEncontrado("No existe esa foto.");

            var contenido = await _almacen.AbrirAsync(foto.NombreArchivo);
            if (contenido is null)
            {
                // Hay fila pero no archivo: evidencia de auditoría perdida. Operación debe enterarse, no solo el usuario
                _logger.LogError("Falta en el almacén el archivo {Archivo} de la evidencia {Evidencia} de la orden {Orden}",
                    foto.NombreArchivo, foto.Id, numControl);
                return ResultadoServicio<EvidenciaArchivoDto>.NoEncontrado("El archivo de la foto no está en el almacén.");
            }

            return ResultadoServicio<EvidenciaArchivoDto>.Ok(new EvidenciaArchivoDto { Contenido = contenido, TipoContenido = foto.TipoContenido });
        }

        // Los archivos solo se borran si está comprobado que ninguno quedó registrado en la base. Si no se puede comprobar
        // (por ejemplo, se cayó la conexión justo al confirmar) se dejan: es preferible un archivo huérfano que perder evidencia
        private async Task DescartarSiNoSeGuardoAsync(IReadOnlyList<string> nombres)
        {
            if (nombres.Count == 0) return;

            try
            {
                if (await _context.EvidenciasDictamen.AnyAsync(f => nombres.Contains(f.NombreArchivo)))
                    return;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "No se pudo comprobar si se guardó el dictamen; se conservan {Cantidad} archivo(s) de evidencia: {Archivos}",
                    nombres.Count, string.Join(", ", nombres));
                return;
            }

            foreach (var nombre in nombres)
            {
                try { await _almacen.DescartarAsync(nombre); }
                catch (Exception ex)
                {
                    // Un archivo huérfano no debe tapar el error original, pero queda anotado para limpiarlo a mano
                    _logger.LogWarning(ex, "No se pudo descartar el archivo de evidencia {Archivo} que no llegó a registrarse", nombre);
                }
            }
        }
    }
}
