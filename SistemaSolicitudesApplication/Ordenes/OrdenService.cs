using Microsoft.EntityFrameworkCore;
using SistemaSolicitudesApplication.Common;
using SistemaSolicitudesApplication.Common.Interfaces;
using SistemaSolicitudesCore.Entidades.Auditoria;
using SistemaSolicitudesCore.Entidades.Ordenes;
using SistemaSolicitudesCore.Entidades.Solicitudes;
using SistemaSolicitudesCore.Entidades.Usuarios;

namespace SistemaSolicitudesApplication.Ordenes
{
    public class FiltroOrdenes
    {
        public int Pagina { get; set; } = 1;
        public int TamanoPagina { get; set; } = 10;
        public string? Orden { get; set; }       // "recientes" (por defecto) o "antiguas"
        public DateTime? Fecha { get; set; }     // solo las órdenes de ese día; vacío = todas
        public string? Estado { get; set; }      // nombres de EstadoOrden separados por coma ("PorAsignar,Asignada"); vacío = todos
    }

    public interface IOrdenService
    {
        Task<ResultadoServicio<PaginaDto<OrdenListaDto>>> ListarAsync(FiltroOrdenes filtro);
        Task<ResultadoServicio<OrdenDetalleDto>> ObtenerDetalleAsync(int numControl);
        Task<ResultadoServicio<List<CargaTecnicoDto>>> ListarCargaTecnicosAsync();
        Task<ResultadoServicio<List<OrdenMaterialDto>>> ObtenerMaterialesAsync(int numControl);
        Task<List<SolicitudParaOrdenDto>> ListarSolicitudesSinOrdenAsync();
        Task<ResultadoServicio<OrdenCreadaDto>> CrearAsync(CrearOrdenDto datos);
        Task<ResultadoServicio> AsignarTecnicoAsync(int numControl, int tecnicoId);
        Task<ResultadoServicio> CancelarAsync(int numControl, string? motivo);
    }

    public class OrdenService : IOrdenService
    {
        private const int TamanoMaximoPagina = 50;

        private readonly IAplicacionDbContext _context;
        private readonly TimeProvider _reloj;
        private readonly IUsuarioActual _usuario;

        public OrdenService(IAplicacionDbContext context, TimeProvider reloj, IUsuarioActual usuario)
        {
            _context = context;
            _reloj = reloj;
            _usuario = usuario;
        }

        // Hora local del servidor; en las pruebas se usa un reloj fijo
        private DateTime Ahora() => _reloj.GetLocalNow().DateTime;

        // Las órdenes que el usuario puede ver (la misma regla la usa DictamenService)
        private IQueryable<OrdenDeTrabajo> Visibles() => OrdenesVisibles.Para(_context, _usuario);

        // Solo aceptadas y sin orden de trabajo, de la más antigua a la más reciente
        private IQueryable<Solicitud> SolicitudesSinOrden() =>
            _context.Solicitudes.Where(s => s.Estado == EstadoSolicitud.Aceptada && !s.OrdenesDeTrabajo.Any());

        public async Task<ResultadoServicio<PaginaDto<OrdenListaDto>>> ListarAsync(FiltroOrdenes filtro)
        {
            var pagina = Math.Max(1, filtro.Pagina);
            var tamanoPagina = filtro.TamanoPagina is < 1 or > TamanoMaximoPagina ? 10 : filtro.TamanoPagina;

            // Los huecos entre comas se ignoran; un nombre que no existe (o un número) es inválido: nunca se toma como "todos"
            var estados = new List<EstadoOrden>();
            foreach (var nombre in (filtro.Estado ?? string.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                var existente = Enum.GetNames<EstadoOrden>().FirstOrDefault(n => n.Equals(nombre, StringComparison.OrdinalIgnoreCase));
                if (existente is null)
                    return ResultadoServicio<PaginaDto<OrdenListaDto>>.Invalido($"Estado no válido: {nombre}.");
                estados.Add(Enum.Parse<EstadoOrden>(existente));
            }

            var consulta = Visibles();

            if (estados.Count > 0)
                consulta = consulta.Where(o => estados.Contains(o.Estado));

            if (filtro.Fecha is { } fecha)
            {
                var inicio = fecha.Date;
                var fin = inicio.AddDays(1);
                consulta = consulta.Where(o => o.FechaRealizacion >= inicio && o.FechaRealizacion < fin);
            }

            // Num_control desempata las órdenes del mismo día para que las páginas no se repitan
            consulta = filtro.Orden == "antiguas"
                ? consulta.OrderBy(o => o.FechaRealizacion).ThenBy(o => o.Num_control)
                : consulta.OrderByDescending(o => o.FechaRealizacion).ThenByDescending(o => o.Num_control);

            var total = await consulta.CountAsync();

            var filas = await consulta
                .Skip((pagina - 1) * tamanoPagina)
                .Take(tamanoPagina)
                .Select(o => new
                {
                    o.Num_control,
                    o.TipoGestion,
                    TipoServicio = o.TipoServicio.Nombre,
                    Tecnico = o.TecnicoAsignado == null ? null : o.TecnicoAsignado.Nombre + " " + o.TecnicoAsignado.Apellido,
                    o.ProveedorExterno,
                    o.FechaRealizacion,
                    o.TrabajoRealizado,
                    o.Programa,
                    o.Estado,
                    o.Prioridad,
                    o.FechaVerificacion,
                    CantidadMateriales = o.OrdenMateriales.Count
                })
                .ToListAsync();

            return ResultadoServicio<PaginaDto<OrdenListaDto>>.Ok(new PaginaDto<OrdenListaDto>
            {
                Pagina = pagina,
                TamanoPagina = tamanoPagina,
                Total = total,
                Datos = filas.Select(f => new OrdenListaDto
                {
                    NumControl = f.Num_control,
                    TipoGestion = f.TipoGestion.ToString(),
                    TipoServicio = f.TipoServicio,
                    Tecnico = f.Tecnico,
                    ProveedorExterno = f.ProveedorExterno,
                    FechaRealizacion = f.FechaRealizacion,
                    TrabajoRealizado = f.TrabajoRealizado,
                    Programa = f.Programa?.ToString(),
                    Estado = f.Estado.ToString(),
                    Prioridad = f.Prioridad.ToString(),
                    FechaVerificacion = f.FechaVerificacion,
                    CantidadMateriales = f.CantidadMateriales
                }).ToList()
            });
        }

        // Las que cuentan como trabajo del técnico: ya asignadas y sin terminar. FinalizadaTecnico espera el cierre del jefe ejecutor
        private static readonly EstadoOrden[] EstadosDeCarga =
            [EstadoOrden.Asignada, EstadoOrden.EnDiagnostico, EstadoOrden.EnProceso, EstadoOrden.EnPausa];

        // Todos los técnicos activos con sus órdenes abiertas (también los de cero), por nombre
        public async Task<ResultadoServicio<List<CargaTecnicoDto>>> ListarCargaTecnicosAsync()
        {
            // El permiso va primero y sin consultar la base: así un rol sin permiso no descubre nada
            if (_usuario.Rol is not (Rol.SuperAdmin or Rol.JefeEjecutor or Rol.JefeOficina))
                return ResultadoServicio<List<CargaTecnicoDto>>.Prohibido("Tu rol no puede ver la carga de los técnicos.");

            var carga = await _context.Usuarios
                .Where(u => u.activo && u.Rol!.RolNombre == Rol.Tecnico)
                .OrderBy(u => u.Nombre).ThenBy(u => u.Apellido)
                .Select(u => new CargaTecnicoDto
                {
                    TecnicoId = u.Id,
                    Nombre = (u.Nombre + " " + u.Apellido).Trim(),
                    OrdenesAbiertas = _context.OrdenesDeTrabajo.Count(o => o.TecnicoIdAsignado == u.Id && EstadosDeCarga.Contains(o.Estado))
                })
                .ToListAsync();

            return ResultadoServicio<List<CargaTecnicoDto>>.Ok(carga);
        }

        public async Task<ResultadoServicio<OrdenDetalleDto>> ObtenerDetalleAsync(int numControl)
        {
            // Una orden que no existe o que el rol no ve sale igual: no se confirma que exista
            var fila = await Visibles()
                .Where(o => o.Num_control == numControl)
                .Select(o => new
                {
                    o.Num_control,
                    o.Folio_Solicitud,
                    o.Estado,
                    o.TipoGestion,
                    o.Programa,
                    o.Prioridad,
                    o.Ejecucion,
                    TipoServicio = o.TipoServicio.Nombre,
                    o.TrabajoARealizar,
                    o.TrabajoRealizado,
                    o.TecnicoIdAsignado,
                    Tecnico = o.TecnicoAsignado == null ? null : o.TecnicoAsignado.Nombre + " " + o.TecnicoAsignado.Apellido,
                    o.ProveedorExterno,
                    o.FechaRealizacion,
                    o.DiasEstimados,
                    Solicitante = o.Solicitud.Usuario_Solicitante.Nombre + " " + o.Solicitud.Usuario_Solicitante.Apellido,
                    Area = o.Solicitud.Area.Nombre,
                    Edificio = o.Solicitud.Edificio == null ? null : o.Solicitud.Edificio.Nombre,
                    o.Solicitud.LugarFalla,
                    Descripcion = o.Solicitud.Descripcion_Servicio
                })
                .FirstOrDefaultAsync();

            if (fila is null)
                return ResultadoServicio<OrdenDetalleDto>.NoEncontrado($"No existe la orden {numControl}.");

            return ResultadoServicio<OrdenDetalleDto>.Ok(new OrdenDetalleDto
            {
                NumControl = fila.Num_control,
                FolioSolicitud = fila.Folio_Solicitud,
                Estado = fila.Estado.ToString(),
                TipoGestion = fila.TipoGestion.ToString(),
                Programa = fila.Programa?.ToString(),
                Prioridad = fila.Prioridad.ToString(),
                Ejecucion = fila.Ejecucion.ToString(),
                TipoServicio = fila.TipoServicio,
                TrabajoARealizar = fila.TrabajoARealizar,
                TrabajoRealizado = fila.TrabajoRealizado,
                TecnicoId = fila.TecnicoIdAsignado,
                Tecnico = fila.Tecnico?.Trim(),
                ProveedorExterno = fila.ProveedorExterno,
                FechaRealizacion = fila.FechaRealizacion,
                DiasEstimados = fila.DiasEstimados,
                Solicitante = fila.Solicitante.Trim(),
                Area = fila.Area,
                Edificio = fila.Edificio,
                LugarFalla = fila.LugarFalla,
                DescripcionSolicitud = fila.Descripcion
            });
        }

        public async Task<ResultadoServicio<List<OrdenMaterialDto>>> ObtenerMaterialesAsync(int numControl)
        {
            if (!await Visibles().AnyAsync(o => o.Num_control == numControl))
                return ResultadoServicio<List<OrdenMaterialDto>>.NoEncontrado($"No existe la orden {numControl}.");

            var materiales = await _context.OrdenMateriales
                .Where(m => m.Num_Control == numControl)
                .OrderBy(m => m.Material.Nombre)
                .Select(m => new OrdenMaterialDto
                {
                    Nombre = m.Material.Nombre,
                    Cantidad = m.Cantidad_Utilizada,
                    UnidadMedida = m.Material.UnidadMedida
                })
                .ToListAsync();

            return ResultadoServicio<List<OrdenMaterialDto>>.Ok(materiales);
        }

        public Task<List<SolicitudParaOrdenDto>> ListarSolicitudesSinOrdenAsync()
        {
            return SolicitudesSinOrden()
                .OrderBy(s => s.Fecha_Elaboracion)
                .Select(s => new SolicitudParaOrdenDto
                {
                    Folio = s.Folio,
                    Descripcion = s.Descripcion_Servicio,
                    Area = s.Area.Nombre,
                    Ejecucion = s.Ejecucion != null ? s.Ejecucion.ToString() : null
                })
                .ToListAsync();
        }

        // Genera la orden de trabajo de una solicitud aceptada, con la fecha de hoy (el área es la de la solicitud).
        // Interna sin técnico nace PorAsignar y lo asigna después el jefe de oficina; interna con técnico activo
        // (el jefe ejecutor puede asignarlo directo) o externa con nombre de proveedor nacen Asignada
        public async Task<ResultadoServicio<OrdenCreadaDto>> CrearAsync(CrearOrdenDto datos)
        {
            static ResultadoServicio<OrdenCreadaDto> Invalido(string mensaje) => ResultadoServicio<OrdenCreadaDto>.Invalido(mensaje);

            if (_usuario.Id is not { } usuarioId)
                return ResultadoServicio<OrdenCreadaDto>.NoAutorizado("Tu sesión es anterior a este cambio. Vuelve a iniciar sesión.");

            var trabajo = datos.TrabajoARealizar?.Trim();
            if (string.IsNullOrEmpty(trabajo))
                return Invalido("Describe el trabajo a realizar.");
            if (trabajo.Length > OrdenDeTrabajo.MaximoTrabajoARealizar)
                return Invalido($"El trabajo a realizar no puede pasar de {OrdenDeTrabajo.MaximoTrabajoARealizar} caracteres.");

            if (!Enum.TryParse<GestionMantenimiento>(datos.TipoGestion, true, out var gestion) || !Enum.IsDefined(gestion))
                return Invalido("Selecciona el tipo de mantenimiento.");

            // El programa solo aplica a las programadas
            ProgramaMantenimiento? programa = null;
            if (gestion == GestionMantenimiento.Programada)
            {
                if (!Enum.TryParse<ProgramaMantenimiento>(datos.Programa, true, out var elegido) || !Enum.IsDefined(elegido))
                    return Invalido("Selecciona el programa de mantenimiento.");
                programa = elegido;
            }

            var prioridad = PrioridadOrden.Normal;
            if (!string.IsNullOrWhiteSpace(datos.Prioridad)
                && (!Enum.TryParse(datos.Prioridad, true, out prioridad) || !Enum.IsDefined(prioridad)))
                return Invalido("La prioridad no es válida.");

            if (!Enum.TryParse<TipoEjecucion>(datos.Ejecucion, true, out var ejecucion) || !Enum.IsDefined(ejecucion))
                return Invalido("Selecciona si la orden es interna o externa.");

            int? tecnicoId = null;
            string? proveedor = null;
            string? contacto = null;
            if (ejecucion == TipoEjecucion.Interno)
            {
                // El técnico es opcional: si no lo mandan, la orden queda por asignar
                if (datos.TecnicoId is { } id)
                {
                    if (!await EsTecnicoActivoAsync(id))
                        return Invalido("Selecciona un técnico activo.");
                    tecnicoId = id;
                }
            }
            else
            {
                proveedor = datos.ProveedorExterno?.Trim();
                if (string.IsNullOrEmpty(proveedor))
                    return Invalido("Escribe el nombre del proveedor externo.");
                if (proveedor.Length > OrdenDeTrabajo.MaximoProveedor)
                    return Invalido($"El nombre del proveedor no puede pasar de {OrdenDeTrabajo.MaximoProveedor} caracteres.");
                contacto = datos.ContactoProveedor?.Trim();
                if (string.IsNullOrEmpty(contacto))
                    return Invalido("Escribe un teléfono o correo de contacto del proveedor.");
                if (contacto.Length > OrdenDeTrabajo.MaximoProveedor)
                    return Invalido($"El contacto del proveedor no puede pasar de {OrdenDeTrabajo.MaximoProveedor} caracteres.");
            }

            if (!await _context.TiposDeServicio.AnyAsync(t => t.Id == datos.TipoServicioId && t.Activo))
                return Invalido("El tipo de servicio seleccionado no existe.");

            var solicitud = await _context.Solicitudes
                .Where(s => s.Folio == datos.FolioSolicitud)
                .Select(s => new { s.Estado, TieneOrden = s.OrdenesDeTrabajo.Any() })
                .FirstOrDefaultAsync();
            if (solicitud is null)
                return ResultadoServicio<OrdenCreadaDto>.NoEncontrado($"No existe la solicitud {datos.FolioSolicitud}.");
            if (solicitud.Estado != EstadoSolicitud.Aceptada)
                return ResultadoServicio<OrdenCreadaDto>.Conflicto("Solo se generan órdenes de solicitudes aceptadas.");
            if (solicitud.TieneOrden)
                return ResultadoServicio<OrdenCreadaDto>.Conflicto($"La solicitud {datos.FolioSolicitud} ya tiene orden de trabajo.");

            // El estado y la autorización con que nace (por asignar o asignada; una externa ya validada por el jefe ejecutor y
            // lista para el visto bueno del subdirector) los decide la propia entidad
            var orden = OrdenDeTrabajo.Crear(datos.FolioSolicitud, datos.TipoServicioId, tecnicoId, Ahora(), trabajo, ejecucion,
                proveedor, contacto, gestion, programa, prioridad);

            // El número de control lo da la base al guardar, por eso la bitácora va en un segundo guardado; la transacción
            // hace que se guarden los dos o ninguno (si falla el registro, la orden no queda sin su historial)
            await using var transaccion = await _context.Database.BeginTransactionAsync();
            _context.OrdenesDeTrabajo.Add(orden);
            await _context.SaveChangesAsync();
            var detalleCreada = orden.Estado == EstadoOrden.PorAsignar ? DetalleBitacora.EsperaTecnico
                : ejecucion == TipoEjecucion.Externo ? "Orden externa: espera el visto bueno del subdirector." : null;
            _context.Bitacora.Add(RegistroBitacora.Crear(EntidadBitacora.Orden, orden.Num_control.ToString(), AccionBitacora.Creada,
                usuarioId, Ahora(), detalleCreada));
            if (ejecucion == TipoEjecucion.Externo)
                // La validación del jefe ejecutor queda en el historial del gasto aunque no sea un paso aparte
                _context.DecisionesAutorizacion.Add(DecisionAutorizacion.Crear(orden.Num_control, AutorizacionOrden.PorValidar,
                    ResolucionAutorizacion.Aprobada, usuarioId, Ahora(), "Orden externa: la valida quien la crea."));
            await _context.SaveChangesAsync();
            await transaccion.CommitAsync();

            return ResultadoServicio<OrdenCreadaDto>.Ok(new OrdenCreadaDto { NumControl = orden.Num_control });
        }

        // Asigna (o cambia) el técnico de una orden interna que todavía no empieza: PorAsignar o Asignada.
        // Lo hacen el jefe de oficina, el jefe ejecutor (regla de respaldo) y SUPER_ADMIN
        public async Task<ResultadoServicio> AsignarTecnicoAsync(int numControl, int tecnicoId)
        {
            if (_usuario.Id is not { } usuarioId)
                return ResultadoServicio.NoAutorizado("Tu sesión es anterior a este cambio. Vuelve a iniciar sesión.");

            // El permiso va primero y sin consultar la base: así un rol sin permiso no descubre qué órdenes existen
            if (_usuario.Rol is not (Rol.SuperAdmin or Rol.JefeEjecutor or Rol.JefeOficina))
                return ResultadoServicio.Prohibido("Tu rol no puede asignar técnicos.");

            var orden = await Visibles().FirstOrDefaultAsync(o => o.Num_control == numControl);
            if (orden is null)
                return ResultadoServicio.NoEncontrado($"No existe la orden {numControl}.");

            if (orden.Ejecucion != TipoEjecucion.Interno)
                return ResultadoServicio.Conflicto("Las órdenes externas las hace un proveedor, no llevan técnico.");
            if (orden.Estado is not (EstadoOrden.PorAsignar or EstadoOrden.Asignada))
                return ResultadoServicio.Conflicto("El técnico solo se puede asignar o cambiar antes de que empiece el diagnóstico.");

            var tecnico = await _context.Usuarios
                .Where(u => u.Id == tecnicoId && u.activo && u.Rol!.RolNombre == Rol.Tecnico)
                .Select(u => u.Nombre + " " + u.Apellido)
                .FirstOrDefaultAsync();
            if (tecnico is null)
                return ResultadoServicio.Invalido("Selecciona un técnico activo.");

            // Elegir al mismo técnico no cambia nada: no se guarda ni se registra
            if (orden.TecnicoIdAsignado == tecnicoId && orden.Estado == EstadoOrden.Asignada)
                return ResultadoServicio.Ok();

            // Al cambiar de técnico la bitácora guarda quién era antes y quién es ahora
            var anteriorId = orden.TecnicoIdAsignado;
            var anterior = anteriorId is { } idAnterior
                ? await _context.Usuarios.Where(u => u.Id == idAnterior).Select(u => u.Nombre + " " + u.Apellido).FirstOrDefaultAsync()
                : null;

            orden.AsignarTecnico(tecnicoId);
            _context.Bitacora.Add(RegistroBitacora.Crear(EntidadBitacora.Orden, orden.Num_control.ToString(), AccionBitacora.TecnicoAsignado,
                usuarioId, Ahora(), anterior is null ? tecnico : $"{anterior} → {tecnico}"));

            // Estado es token de concurrencia: si otra persona movió la orden (por ejemplo a diagnóstico) mientras tanto,
            // este guardado no la pisa
            try
            {
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateConcurrencyException)
            {
                return ResultadoServicio.Conflicto("La orden cambió mientras la asignabas. Actualiza la lista e inténtalo de nuevo.");
            }
            return ResultadoServicio.Ok();
        }

        // Cualquier OT que no esté Cerrada ni Cancelada, con el motivo en la bitácora y sin herramientas prestadas sin devolver
        public async Task<ResultadoServicio> CancelarAsync(int numControl, string? motivo)
        {
            // Las lecturas dentro de la transacción serializable también pueden ser la víctima de un interbloqueo: se reintenta, no es un error 500
            try { return await CancelarSinInterbloqueoAsync(numControl, motivo); }
            catch (Exception ex) when (Interbloqueo.Es(ex)) { return ResultadoServicio.Conflicto("No se pudo cancelar la orden porque otra operación la está usando. Inténtalo de nuevo."); }
        }

        private async Task<ResultadoServicio> CancelarSinInterbloqueoAsync(int numControl, string? motivo)
        {
            var texto = motivo?.Trim();
            if (string.IsNullOrEmpty(texto))
                return ResultadoServicio.Invalido("Escribe el motivo de la cancelación.");
            if (texto.Length > 500)
                return ResultadoServicio.Invalido("El motivo no puede pasar de 500 caracteres.");

            if (_usuario.Id is not { } usuarioId)
                return ResultadoServicio.NoAutorizado("Tu sesión es anterior a este cambio. Vuelve a iniciar sesión.");
            if (!Rol.CancelanOrden.Split(',').Contains(_usuario.Rol))
                return ResultadoServicio.Prohibido("Solo el jefe ejecutor puede cancelar la orden.");

            // La revisión de los préstamos abiertos y el guardado van en una transacción serializable: si otra petición presta una herramienta
            // de esta orden entre los dos pasos, SQL Server la hace esperar (o una de las dos falla); nunca queda una orden cancelada con
            // una herramienta prestada sin devolver
            await using var transaccion = await _context.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);

            // El token dura horas: se revisa en la base (dentro de la transacción, hasta el COMMIT) que la cuenta siga activa y con el mismo rol
            if (!await CuentaVigente.EsVigenteAsync(_context, usuarioId, _usuario.Rol!))
                return ResultadoServicio.NoAutorizado("Tu cuenta cambió o ya no está activa. Vuelve a iniciar sesión.");

            var orden = await Visibles().FirstOrDefaultAsync(o => o.Num_control == numControl);
            if (orden is null)
                return ResultadoServicio.NoEncontrado($"No existe la orden {numControl}.");
            if (orden.Estado is EstadoOrden.Cerrada or EstadoOrden.Cancelada)
                return ResultadoServicio.Conflicto("La orden ya está cerrada o cancelada.");
            if (await _context.OrdenHerramientas.AnyAsync(oh => oh.Num_Control == numControl && oh.Estado == EstadoPrestamo.Prestada))
                return ResultadoServicio.Conflicto("La orden tiene herramientas prestadas sin devolver. Recíbelas antes de cancelarla.");

            // Las peticiones de herramienta que seguían sin entregarse ya no tienen a quién entregarse
            await RechazarPeticionesPendientesAsync(numControl, "La orden se canceló antes de la entrega.");
            orden.Cancelar();
            _context.Bitacora.Add(RegistroBitacora.Crear(EntidadBitacora.Orden, numControl.ToString(), AccionBitacora.OrdenCancelada,
                usuarioId, Ahora(), texto));
            try
            {
                await _context.SaveChangesAsync();
                await transaccion.CommitAsync();
            }
            catch (DbUpdateConcurrencyException)
            {
                return ResultadoServicio.Conflicto("La orden cambió mientras la cancelabas. Actualiza e inténtalo de nuevo.");
            }
            catch (Exception ex) when (Interbloqueo.Es(ex))
            {
                // Un interbloqueo con otra petición sobre la misma orden: la transacción se deshace y se puede reintentar
                return ResultadoServicio.Conflicto("No se pudo cancelar la orden porque otra operación la está usando. Inténtalo de nuevo.");
            }
            return ResultadoServicio.Ok();
        }

        private async Task RechazarPeticionesPendientesAsync(int numControl, string motivo)
        {
            foreach (var peticion in await _context.OrdenHerramientas.Where(oh => oh.Num_Control == numControl && oh.Estado == EstadoPrestamo.Solicitada).ToListAsync())
                peticion.RechazarPeticion(motivo);
        }

        private Task<bool> EsTecnicoActivoAsync(int usuarioId) =>
            _context.Usuarios.AnyAsync(u => u.Id == usuarioId && u.activo && u.Rol!.RolNombre == Rol.Tecnico);
    }
}
