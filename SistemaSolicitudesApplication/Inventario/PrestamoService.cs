using Microsoft.EntityFrameworkCore;
using SistemaSolicitudesApplication.Common;
using SistemaSolicitudesApplication.Common.Interfaces;
using SistemaSolicitudesApplication.Ordenes;
using SistemaSolicitudesCore.Entidades.Auditoria;
using SistemaSolicitudesCore.Entidades.Inventario;
using SistemaSolicitudesCore.Entidades.Ordenes;
using SistemaSolicitudesCore.Entidades.Usuarios;

namespace SistemaSolicitudesApplication.Inventario
{
    public interface IPrestamoService
    {
        Task<ResultadoServicio<PaginaDto<PrestamoDto>>> ListarAsync(FiltroPrestamos filtro);

        // El técnico de la orden la pide (queda Solicitada); el Encargado la registra como entregada de una vez (queda Prestada)
        Task<ResultadoServicio<PrestamoDto>> PedirAsync(PedirHerramientaDto datos);

        Task<ResultadoServicio<PrestamoDto>> EntregarAsync(int id);
        Task<ResultadoServicio<PrestamoDto>> RechazarAsync(int id, string? motivo);
        Task<ResultadoServicio<PrestamoDto>> DevolverAsync(int id, DevolverPrestamoDto datos);
        Task<ResultadoServicio<PrestamoDto>> ReportarPerdidaAsync(int id, string? observaciones);
        Task<ResultadoServicio<PrestamoDto>> CobrarAsync(int id, string? observaciones);
    }

    // Préstamos de herramientas a los técnicos (RF-012, RF-013): pedir, entregar, devolver, perder y cobrar. Cada paso queda en la
    // bitácora de la orden. Las piezas perdidas dejan de contar en la herramienta (con su movimiento de salida)
    public class PrestamoService : IPrestamoService
    {
        private const int TamanoMaximoPagina = 50;
        private const int MaximoPiezasPorPeticion = 1000;

        // En estas etapas la orden todavía puede necesitar herramientas
        private static readonly EstadoOrden[] EstadosConHerramientas =
            [EstadoOrden.Asignada, EstadoOrden.EnDiagnostico, EstadoOrden.EnProceso, EstadoOrden.EnPausa];

        private readonly IAplicacionDbContext _context;
        private readonly TimeProvider _reloj;
        private readonly IUsuarioActual _usuario;

        public PrestamoService(IAplicacionDbContext context, TimeProvider reloj, IUsuarioActual usuario)
        {
            _context = context;
            _reloj = reloj;
            _usuario = usuario;
        }

        private DateTime Ahora() => _reloj.GetLocalNow().DateTime;

        // ---------- Consulta ----------

        public async Task<ResultadoServicio<PaginaDto<PrestamoDto>>> ListarAsync(FiltroPrestamos filtro)
        {
            var (error, usuarioId) = await AccesoPorRol.ComprobarAsync(_context, _usuario, Rol.VenInventario, "Tu rol no puede consultar los préstamos.");
            if (error is not null) return ResultadoServicio<PaginaDto<PrestamoDto>>.DesdeError(error);

            var consulta = _context.OrdenHerramientas.AsNoTracking().AsQueryable();
            // El técnico solo ve lo suyo; el Encargado y el administrador ven todo
            if (_usuario.Rol == Rol.Tecnico) consulta = consulta.Where(oh => oh.TecnicoId == usuarioId);
            else if (filtro.TecnicoId is { } tecnico) consulta = consulta.Where(oh => oh.TecnicoId == tecnico);
            if (filtro.NumControl is { } numControl) consulta = consulta.Where(oh => oh.Num_Control == numControl);
            if (!string.IsNullOrWhiteSpace(filtro.Estado))
            {
                if (!Enum.TryParse<EstadoPrestamo>(filtro.Estado.Trim(), ignoreCase: true, out var estado) || !Enum.IsDefined(estado))
                    return ResultadoServicio<PaginaDto<PrestamoDto>>.Invalido("El estado no es válido.");
                consulta = consulta.Where(oh => oh.Estado == estado);
            }

            var pagina = Math.Max(1, filtro.Pagina);
            var tamano = filtro.TamanoPagina is < 1 or > TamanoMaximoPagina ? 20 : filtro.TamanoPagina;
            var total = await consulta.CountAsync();
            var filas = await Proyectar(consulta.OrderByDescending(oh => oh.FechaPrestamo).ThenByDescending(oh => oh.Id))
                .Skip((pagina - 1) * tamano).Take(tamano).ToListAsync();

            return ResultadoServicio<PaginaDto<PrestamoDto>>.Ok(new PaginaDto<PrestamoDto> { Pagina = pagina, TamanoPagina = tamano, Total = total, Datos = filas });
        }

        // ---------- Pedir y entregar ----------

        // Las lecturas dentro de la transacción serializable también pueden ser la víctima de un interbloqueo: se reintenta, no es un error 500
        public async Task<ResultadoServicio<PrestamoDto>> PedirAsync(PedirHerramientaDto datos)
        {
            try { return await PedirSinInterbloqueoAsync(datos); }
            catch (Exception ex) when (Interbloqueo.Es(ex)) { return ResultadoServicio<PrestamoDto>.Conflicto(MensajeInterbloqueo); }
        }

        public async Task<ResultadoServicio<PrestamoDto>> EntregarAsync(int id)
        {
            try { return await EntregarSinInterbloqueoAsync(id); }
            catch (Exception ex) when (Interbloqueo.Es(ex)) { return ResultadoServicio<PrestamoDto>.Conflicto(MensajeInterbloqueo); }
        }

        private const string MensajeInterbloqueo = "Otra operación está usando la herramienta. Inténtalo de nuevo.";

        private async Task<ResultadoServicio<PrestamoDto>> PedirSinInterbloqueoAsync(PedirHerramientaDto datos)
        {
            var (error, usuarioId) = await AccesoPorRol.ComprobarAsync(_context, _usuario, Rol.PidenHerramientas, "Tu rol no puede pedir herramientas.");
            if (error is not null) return ResultadoServicio<PrestamoDto>.DesdeError(error);
            if (datos.Cantidad is < 1 or > MaximoPiezasPorPeticion)
                return ResultadoServicio<PrestamoDto>.Invalido($"La cantidad debe estar entre 1 y {MaximoPiezasPorPeticion}.");

            var entrega = _usuario.Rol != Rol.Tecnico;

            // Con la entrega directa se cuentan las piezas prestadas y se guarda en una transacción serializable (ver EntregarAsync)
            await using var transaccion = await _context.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);

            var orden = await OrdenesVisibles.Para(_context, _usuario).Where(o => o.Num_control == datos.NumControl)
                .Select(o => new { o.Estado, o.Ejecucion, o.TecnicoIdAsignado }).FirstOrDefaultAsync();
            if (orden is null)
                return ResultadoServicio<PrestamoDto>.NoEncontrado($"No existe la orden {datos.NumControl}.");
            if (orden.Ejecucion != TipoEjecucion.Interno || orden.TecnicoIdAsignado is not { } tecnicoId)
                return ResultadoServicio<PrestamoDto>.Conflicto("Solo las órdenes internas con técnico asignado piden herramientas.");
            if (!EstadosConHerramientas.Contains(orden.Estado))
                return ResultadoServicio<PrestamoDto>.Conflicto("La orden ya no está en una etapa en la que se pidan herramientas.");

            var herramienta = await _context.Herramientas.AsNoTracking().Where(h => h.Cod_Herramientas == datos.CodHerramientas)
                .Select(h => new { h.Nombre_Herramientas, h.Cantidad, Estado = h.EstadoActual.Nombre }).FirstOrDefaultAsync();
            if (herramienta is null)
                return ResultadoServicio<PrestamoDto>.NoEncontrado($"No existe la herramienta {datos.CodHerramientas}.");
            if (herramienta.Estado != Herramienta.EstadoActiva)
                return ResultadoServicio<PrestamoDto>.Conflicto($"La herramienta no está {Herramienta.EstadoActiva}: {herramienta.Estado}.");
            if (datos.Cantidad > herramienta.Cantidad)
                return ResultadoServicio<PrestamoDto>.Conflicto($"Solo existen {herramienta.Cantidad} pieza(s) de {herramienta.Nombre_Herramientas}.");

            // Una petición pendiente por herramienta y orden: no se apilan peticiones iguales
            if (await _context.OrdenHerramientas.AnyAsync(oh => oh.Num_Control == datos.NumControl && oh.Cod_Herramientas == datos.CodHerramientas
                && oh.Estado == EstadoPrestamo.Solicitada))
                return ResultadoServicio<PrestamoDto>.Conflicto("Esa herramienta ya está pedida en esta orden y espera la entrega.");

            var ahora = Ahora();
            OrdenHerramienta prestamo;
            if (entrega)
            {
                var prestadas = await PiezasPrestadasAsync(datos.CodHerramientas);
                if (datos.Cantidad > herramienta.Cantidad - prestadas)
                    return ResultadoServicio<PrestamoDto>.Conflicto(
                        $"Solo hay {Math.Max(0, herramienta.Cantidad - prestadas)} pieza(s) de {herramienta.Nombre_Herramientas} disponibles.");
                prestamo = OrdenHerramienta.Prestar(datos.NumControl, datos.CodHerramientas, datos.Cantidad, tecnicoId, ahora);
            }
            else
            {
                prestamo = OrdenHerramienta.Solicitar(datos.NumControl, datos.CodHerramientas, datos.Cantidad, tecnicoId, ahora);
            }

            _context.OrdenHerramientas.Add(prestamo);
            Registrar(datos.NumControl, entrega ? AccionBitacora.HerramientaPrestada : AccionBitacora.HerramientaSolicitada, usuarioId,
                $"{herramienta.Nombre_Herramientas} x {datos.Cantidad}");
            var errorGuardar = await GuardarAsync(transaccion);
            return errorGuardar is not null ? ResultadoServicio<PrestamoDto>.DesdeError(errorGuardar) : await LeerAsync(prestamo.Id);
        }

        private async Task<ResultadoServicio<PrestamoDto>> EntregarSinInterbloqueoAsync(int id)
        {
            var (error, usuarioId) = await AccesoPorRol.ComprobarAsync(_context, _usuario, Rol.GestionanPrestamos, "Solo el Encargado entrega herramientas.");
            if (error is not null) return ResultadoServicio<PrestamoDto>.DesdeError(error);

            // Contar las piezas prestadas y guardar la entrega van en una transacción serializable: si dos entregas de la misma herramienta
            // llegan a la vez, SQL Server hace esperar a una (o la falla); nunca se prestan más piezas de las que hay
            await using var transaccion = await _context.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
            var cargado = await CargarAsync(id);
            if (cargado.Error is not null) return ResultadoServicio<PrestamoDto>.DesdeError(cargado.Error);
            var (prestamo, herramienta) = (cargado.Prestamo!, cargado.Herramienta!);

            if (prestamo.Estado != EstadoPrestamo.Solicitada)
                return ResultadoServicio<PrestamoDto>.Conflicto("Solo se entrega una petición pendiente.");
            if (herramienta.EstadoActual.Nombre != Herramienta.EstadoActiva)
                return ResultadoServicio<PrestamoDto>.Conflicto($"La herramienta no está {Herramienta.EstadoActiva}: {herramienta.EstadoActual.Nombre}.");
            var errorOrden = await ComprobarOrdenAbiertaAsync(prestamo.Num_Control);
            if (errorOrden is not null) return ResultadoServicio<PrestamoDto>.DesdeError(errorOrden);
            // No se entrega herramienta a una cuenta dada de baja
            if (!await _context.Usuarios.AnyAsync(u => u.Id == prestamo.TecnicoId && u.activo))
                return ResultadoServicio<PrestamoDto>.Conflicto("El técnico de la petición ya no está activo.");

            var prestadas = await PiezasPrestadasAsync(prestamo.Cod_Herramientas);
            if (!herramienta.PuedePrestar(prestamo.Cantidad_Utilizada, prestadas))
                return ResultadoServicio<PrestamoDto>.Conflicto(
                    $"Solo hay {herramienta.CantidadDisponible(prestadas)} pieza(s) de {herramienta.Nombre_Herramientas} disponibles y se piden {prestamo.Cantidad_Utilizada}.");

            prestamo.Entregar(Ahora());
            Registrar(prestamo.Num_Control, AccionBitacora.HerramientaPrestada, usuarioId, $"{herramienta.Nombre_Herramientas} x {prestamo.Cantidad_Utilizada}");
            var errorGuardar = await GuardarAsync(transaccion);
            return errorGuardar is not null ? ResultadoServicio<PrestamoDto>.DesdeError(errorGuardar) : await LeerAsync(id);
        }

        public Task<ResultadoServicio<PrestamoDto>> RechazarAsync(int id, string? motivo) => SinInterbloqueoAsync(() => RechazarInternoAsync(id, motivo));
        public Task<ResultadoServicio<PrestamoDto>> DevolverAsync(int id, DevolverPrestamoDto datos) => SinInterbloqueoAsync(() => DevolverInternoAsync(id, datos));
        public Task<ResultadoServicio<PrestamoDto>> ReportarPerdidaAsync(int id, string? observaciones) => SinInterbloqueoAsync(() => PerdidaInternoAsync(id, observaciones));
        public Task<ResultadoServicio<PrestamoDto>> CobrarAsync(int id, string? observaciones) => SinInterbloqueoAsync(() => CobrarInternoAsync(id, observaciones));

        private static async Task<ResultadoServicio<PrestamoDto>> SinInterbloqueoAsync(Func<Task<ResultadoServicio<PrestamoDto>>> accion)
        {
            try { return await accion(); }
            catch (Exception ex) when (Interbloqueo.Es(ex)) { return ResultadoServicio<PrestamoDto>.Conflicto(MensajeInterbloqueo); }
        }

        private async Task<ResultadoServicio<PrestamoDto>> RechazarInternoAsync(int id, string? motivo)
        {
            var (error, usuarioId) = await AccesoPorRol.ComprobarAsync(_context, _usuario, Rol.GestionanPrestamos, "Solo el Encargado resuelve las peticiones de herramientas.");
            if (error is not null) return ResultadoServicio<PrestamoDto>.DesdeError(error);
            var errorTexto = ValidarTexto(motivo, obligatorio: true, "el motivo");
            if (errorTexto is not null) return ResultadoServicio<PrestamoDto>.DesdeError(errorTexto);

            var cargado = await CargarAsync(id);
            if (cargado.Error is not null) return ResultadoServicio<PrestamoDto>.DesdeError(cargado.Error);
            var (prestamo, herramienta) = (cargado.Prestamo!, cargado.Herramienta!);
            if (prestamo.Estado != EstadoPrestamo.Solicitada)
                return ResultadoServicio<PrestamoDto>.Conflicto("Solo se rechaza una petición pendiente.");

            prestamo.RechazarPeticion(motivo!);
            Registrar(prestamo.Num_Control, AccionBitacora.PeticionDeHerramientaRechazada, usuarioId, $"{herramienta.Nombre_Herramientas}. {prestamo.Observaciones}");
            return await GuardarYLeerAsync(id);
        }

        // ---------- Devolver, perder y cobrar ----------

        private async Task<ResultadoServicio<PrestamoDto>> DevolverInternoAsync(int id, DevolverPrestamoDto datos)
        {
            var (error, usuarioId) = await AccesoPorRol.ComprobarAsync(_context, _usuario, Rol.GestionanPrestamos, "Solo el Encargado recibe las herramientas.");
            if (error is not null) return ResultadoServicio<PrestamoDto>.DesdeError(error);
            var errorTexto = ValidarTexto(datos.Observaciones, obligatorio: false, "las observaciones");
            if (errorTexto is not null) return ResultadoServicio<PrestamoDto>.DesdeError(errorTexto);
            if (datos.CondicionId is { } condicion && !await _context.CondicionesHerramienta.AnyAsync(c => c.Id == condicion))
                return ResultadoServicio<PrestamoDto>.Invalido("La condición elegida no existe.");

            var cargado = await CargarAsync(id);
            if (cargado.Error is not null) return ResultadoServicio<PrestamoDto>.DesdeError(cargado.Error);
            var (prestamo, herramienta) = (cargado.Prestamo!, cargado.Herramienta!);
            if (prestamo.Estado != EstadoPrestamo.Prestada)
                return ResultadoServicio<PrestamoDto>.Conflicto("Solo se devuelve una herramienta prestada.");

            prestamo.Devolver(Ahora(), datos.Observaciones);
            if (datos.CondicionId is { } nueva) herramienta.CambiarCondicion(nueva);
            Registrar(prestamo.Num_Control, AccionBitacora.HerramientaDevuelta, usuarioId,
                $"{herramienta.Nombre_Herramientas} x {prestamo.Cantidad_Utilizada}" + (prestamo.Observaciones is null ? "" : $". {prestamo.Observaciones}"));
            return await GuardarYLeerAsync(id);
        }

        private async Task<ResultadoServicio<PrestamoDto>> PerdidaInternoAsync(int id, string? observaciones)
        {
            var (error, usuarioId) = await AccesoPorRol.ComprobarAsync(_context, _usuario, Rol.GestionanPrestamos, "Solo el Encargado registra las pérdidas de herramienta.");
            if (error is not null) return ResultadoServicio<PrestamoDto>.DesdeError(error);
            var errorTexto = ValidarTexto(observaciones, obligatorio: true, "la observación");
            if (errorTexto is not null) return ResultadoServicio<PrestamoDto>.DesdeError(errorTexto);

            var cargado = await CargarAsync(id);
            if (cargado.Error is not null) return ResultadoServicio<PrestamoDto>.DesdeError(cargado.Error);
            var (prestamo, herramienta) = (cargado.Prestamo!, cargado.Herramienta!);
            if (prestamo.Estado != EstadoPrestamo.Prestada)
                return ResultadoServicio<PrestamoDto>.Conflicto("Solo se pierde una herramienta prestada.");

            // Las piezas perdidas salen del total de la herramienta (con su movimiento) y quedan pendientes de cobro al técnico
            var ahora = Ahora();
            // Sin valor de reposición no habría nada que cobrar: se pide capturarlo antes de reportar la pérdida
            if (herramienta.ValorReposicion <= 0)
                return ResultadoServicio<PrestamoDto>.Invalido("La herramienta no tiene valor de reposición. Captúralo en la herramienta antes de reportar la pérdida.");
            // El valor de reposición de hoy es el que se cobra, aunque el precio cambie antes del cobro
            if (herramienta.ValorReposicion * prestamo.Cantidad_Utilizada > OrdenHerramienta.MontoMaximo)
                return ResultadoServicio<PrestamoDto>.Invalido("El monto a cobrar por estas piezas pasa del máximo que se puede registrar. Ajusta el valor de reposición.");
            prestamo.ReportarPerdida(observaciones!, herramienta.ValorReposicion);
            herramienta.DarPorPerdidas(prestamo.Cantidad_Utilizada, ahora, usuarioId);
            Registrar(prestamo.Num_Control, AccionBitacora.HerramientaPerdida, usuarioId,
                $"{herramienta.Nombre_Herramientas} x {prestamo.Cantidad_Utilizada}. {prestamo.Observaciones}");
            return await GuardarYLeerAsync(id);
        }

        private async Task<ResultadoServicio<PrestamoDto>> CobrarInternoAsync(int id, string? observaciones)
        {
            var (error, usuarioId) = await AccesoPorRol.ComprobarAsync(_context, _usuario, Rol.GestionanPrestamos, "Solo el Encargado registra los cobros.");
            if (error is not null) return ResultadoServicio<PrestamoDto>.DesdeError(error);
            var errorTexto = ValidarTexto(observaciones, obligatorio: false, "las observaciones");
            if (errorTexto is not null) return ResultadoServicio<PrestamoDto>.DesdeError(errorTexto);

            var cargado = await CargarAsync(id);
            if (cargado.Error is not null) return ResultadoServicio<PrestamoDto>.DesdeError(cargado.Error);
            var (prestamo, herramienta) = (cargado.Prestamo!, cargado.Herramienta!);
            if (prestamo.Estado != EstadoPrestamo.Perdida)
                return ResultadoServicio<PrestamoDto>.Conflicto("Solo se cobra una herramienta perdida.");

            // Una pérdida de antes de que se guardara el valor se cobra con el valor de reposición actual; si tampoco lo hay, no se cobra en cero
            if ((prestamo.ValorReposicionAlPerder ?? herramienta.ValorReposicion) <= 0)
                return ResultadoServicio<PrestamoDto>.Invalido("La herramienta no tiene valor de reposición. Captúralo en la herramienta antes de cobrar.");
            prestamo.Cobrar(Ahora(), observaciones, herramienta.ValorReposicion);
            Registrar(prestamo.Num_Control, AccionBitacora.HerramientaCobrada, usuarioId,
                $"{herramienta.Nombre_Herramientas} x {prestamo.Cantidad_Utilizada}: {prestamo.MontoCobrado:0.00}");
            return await GuardarYLeerAsync(id);
        }

        // ---------- Auxiliares ----------

        // nombre va en minúsculas con su artículo ("el motivo"): sirve para "Escribe el motivo." y "El motivo no puede..."
        private static ResultadoServicio? ValidarTexto(string? texto, bool obligatorio, string nombre)
        {
            var limpio = texto?.Trim();
            if (string.IsNullOrEmpty(limpio))
                return obligatorio ? ResultadoServicio.Invalido($"Escribe {nombre}.") : null;
            if (limpio.Length > OrdenHerramienta.MaximoObservaciones)
                return ResultadoServicio.Invalido($"{char.ToUpper(nombre[0])}{nombre[1..]} no puede pasar de {OrdenHerramienta.MaximoObservaciones} caracteres.");
            return null;
        }

        private Task<int> PiezasPrestadasAsync(int codHerramientas) =>
            _context.OrdenHerramientas.Where(OrdenHerramienta.SigueSinDevolver).Where(oh => oh.Cod_Herramientas == codHerramientas)
                .SumAsync(oh => oh.Cantidad_Utilizada);

        // La orden del préstamo tiene que seguir abierta y ser de las que el usuario ve
        private async Task<ResultadoServicio?> ComprobarOrdenAbiertaAsync(int numControl)
        {
            var estado = await OrdenesVisibles.Para(_context, _usuario).Where(o => o.Num_control == numControl).Select(o => (EstadoOrden?)o.Estado).FirstOrDefaultAsync();
            if (estado is null) return ResultadoServicio.NoEncontrado($"No existe la orden {numControl}.");
            return EstadosConHerramientas.Contains(estado.Value) ? null : ResultadoServicio.Conflicto("La orden ya no está en una etapa en la que se entreguen herramientas.");
        }

        private sealed record Cargado(ResultadoServicio? Error, OrdenHerramienta? Prestamo, Herramienta? Herramienta);

        // El préstamo con su herramienta y el estado de esta (que la lógica necesita), o el error si no existe o el usuario no ve la orden
        private async Task<Cargado> CargarAsync(int id)
        {
            var prestamo = await _context.OrdenHerramientas.Include(oh => oh.Herramienta).ThenInclude(h => h.EstadoActual).FirstOrDefaultAsync(oh => oh.Id == id);
            if (prestamo is null)
                return new Cargado(ResultadoServicio.NoEncontrado($"No existe el préstamo {id}."), null, null);
            if (!await OrdenesVisibles.Para(_context, _usuario).AnyAsync(o => o.Num_control == prestamo.Num_Control))
                return new Cargado(ResultadoServicio.NoEncontrado($"No existe el préstamo {id}."), null, null);
            return new Cargado(null, prestamo, prestamo.Herramienta);
        }

        private void Registrar(int numControl, string accion, int usuarioId, string? detalle) =>
            _context.Bitacora.Add(RegistroBitacora.Crear(EntidadBitacora.Orden, numControl.ToString(), accion, usuarioId, Ahora(), detalle));

        private async Task<ResultadoServicio<PrestamoDto>> GuardarYLeerAsync(int id)
        {
            var error = await GuardarAsync(null);
            return error is not null ? ResultadoServicio<PrestamoDto>.DesdeError(error) : await LeerAsync(id);
        }

        private async Task<ResultadoServicio?> GuardarAsync(Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction? transaccion)
        {
            try
            {
                await _context.SaveChangesAsync();
                if (transaccion is not null) await transaccion.CommitAsync();
                return null;
            }
            catch (DbUpdateConcurrencyException)
            {
                return ResultadoServicio.Conflicto("El préstamo o la herramienta cambiaron mientras lo registrabas. Actualiza e inténtalo de nuevo.");
            }
            catch (Exception ex) when (Interbloqueo.Es(ex))
            {
                // Otra petición sobre la misma herramienta u orden: la transacción se deshace y se puede reintentar
                return ResultadoServicio.Conflicto("Otra operación está usando la herramienta. Inténtalo de nuevo.");
            }
        }

        private async Task<ResultadoServicio<PrestamoDto>> LeerAsync(int id)
        {
            var dto = await Proyectar(_context.OrdenHerramientas.AsNoTracking().Where(oh => oh.Id == id)).FirstOrDefaultAsync();
            return dto is null
                ? ResultadoServicio<PrestamoDto>.NoEncontrado($"No existe el préstamo {id}.")
                : ResultadoServicio<PrestamoDto>.Ok(dto);
        }

        private static IQueryable<PrestamoDto> Proyectar(IQueryable<OrdenHerramienta> consulta) =>
            consulta.Select(oh => new PrestamoDto
            {
                Id = oh.Id,
                NumControl = oh.Num_Control,
                CodHerramientas = oh.Cod_Herramientas,
                Herramienta = oh.Herramienta.Nombre_Herramientas,
                Cantidad = oh.Cantidad_Utilizada,
                TecnicoId = oh.TecnicoId,
                Tecnico = oh.Tecnico.Nombre + " " + oh.Tecnico.Apellido,
                FechaPrestamo = oh.FechaPrestamo,
                FechaDevolucion = oh.FechaDevolucion,
                Estado = oh.Estado.ToString(),
                Observaciones = oh.Observaciones,
                MontoCobrado = oh.MontoCobrado,
                FechaCobro = oh.FechaCobro
            });
    }
}
