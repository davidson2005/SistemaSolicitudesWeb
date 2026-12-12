using Microsoft.EntityFrameworkCore;
using SistemaSolicitudesApplication.Common;
using SistemaSolicitudesApplication.Common.Interfaces;
using SistemaSolicitudesCore.Entidades.Auditoria;
using SistemaSolicitudesCore.Entidades.Inventario;
using SistemaSolicitudesCore.Entidades.Ordenes;
using SistemaSolicitudesCore.Entidades.Usuarios;

namespace SistemaSolicitudesApplication.Inventario
{
    public interface ICompraService
    {
        Task<ResultadoServicio<CompraDetalleDto>> RegistrarAsync(RegistrarCompraDto datos);
        Task<ResultadoServicio<PaginaDto<CompraResumenDto>>> ListarAsync(FiltroCompras filtro);
        Task<ResultadoServicio<CompraDetalleDto>> ObtenerAsync(int id);
    }

    // Compras recibidas en el almacén de Mantenimiento. El proceso de compra (requisición, orden de compra y pago) lo hacen Recursos
    // Materiales y Financieros fuera del sistema; aquí se registra lo que llegó, y cada partida sube la existencia del material o las
    // piezas de la herramienta con su movimiento de entrada ligado a la compra. Todo junto o nada; una compra no se edita ni se borra
    public class CompraService : ICompraService
    {
        private const int MaximoProveedor = 100;
        private const int MaximoFactura = 30;
        private const int MaximoObservaciones = 300;
        private const int MaximoCantidad = 1_000_000;
        private const int MaximoPiezas = 100_000;
        private const int DiasAtras = 365;
        private const decimal MaximoCosto = 9_999_999_999.99m;      // decimal(12,2)
        private const string DadaDeBaja = "Dada de baja";
        private const int TamanoPaginaPorOmision = 10;
        private const int TamanoMaximoPagina = 50;

        private readonly IAplicacionDbContext _context;
        private readonly TimeProvider _reloj;
        private readonly IUsuarioActual _usuario;

        public CompraService(IAplicacionDbContext context, TimeProvider reloj, IUsuarioActual usuario)
        {
            _context = context;
            _reloj = reloj;
            _usuario = usuario;
        }

        private DateTime Ahora() => _reloj.GetLocalNow().DateTime;

        // ---------- Registrar ----------

        public async Task<ResultadoServicio<CompraDetalleDto>> RegistrarAsync(RegistrarCompraDto datos)
        {
            var (error, usuarioId) = await AccesoPorRol.ComprobarAsync(_context, _usuario, Rol.RegistranCompras, "Tu rol no registra compras.");
            if (error is not null) return ResultadoServicio<CompraDetalleDto>.DesdeError(error);

            var errorEncabezado = await ValidarEncabezadoAsync(datos);
            if (errorEncabezado is not null) return ResultadoServicio<CompraDetalleDto>.Invalido(errorEncabezado);

            var partidas = datos.Partidas ?? [];
            var errorPartidas = ValidarFormaDePartidas(partidas);
            if (errorPartidas is not null) return ResultadoServicio<CompraDetalleDto>.Invalido(errorPartidas);

            // Los artículos se cargan con seguimiento: se les suma la existencia o las piezas aquí mismo
            var idsMateriales = partidas.Where(p => p.MaterialId is not null).Select(p => p.MaterialId!.Value).Distinct().ToList();
            var idsHerramientas = partidas.Where(p => p.CodHerramientas is not null).Select(p => p.CodHerramientas!.Value).Distinct().ToList();
            var materiales = await _context.Materiales.Where(m => idsMateriales.Contains(m.Id)).ToDictionaryAsync(m => m.Id);
            var herramientas = await _context.Herramientas.Include(h => h.EstadoActual)
                .Where(h => idsHerramientas.Contains(h.Cod_Herramientas)).ToDictionaryAsync(h => h.Cod_Herramientas);

            var errorArticulos = ValidarArticulos(partidas, materiales, herramientas);
            if (errorArticulos is not null) return ResultadoServicio<CompraDetalleDto>.Invalido(errorArticulos);

            var proveedor = datos.Proveedor.Trim();
            var factura = datos.NumeroFactura.Trim();
            var proveedorMin = proveedor.ToLower();
            var facturaMin = factura.ToLower();
            var repetida = await _context.Compras.AsNoTracking()
                .Where(c => c.Proveedor.ToLower() == proveedorMin && c.NumeroFactura.ToLower() == facturaMin)
                .Select(c => (int?)c.Id).FirstOrDefaultAsync();
            if (repetida is { } idRepetida)
                return ResultadoServicio<CompraDetalleDto>.Conflicto($"Esa factura de ese proveedor ya está registrada (compra {idRepetida}).");

            var ahora = Ahora();
            var compra = Compra.Crear(datos.FechaRecepcion, proveedor, factura, datos.NumeroOrdenCompra, datos.NumControl, datos.Observaciones,
                usuarioId, ahora, partidas.Select(p => new PartidaCompra(p.MaterialId, p.CodHerramientas, p.Cantidad, p.CostoUnitario)).ToList());
            foreach (var p in partidas)
            {
                var movimiento = p.MaterialId is { } materialId
                    ? materiales[materialId].Recibir(p.Cantidad, ahora, usuarioId)
                    : herramientas[p.CodHerramientas!.Value].AgregarPiezas(p.Cantidad, ahora, usuarioId);
                compra.LigarMovimiento(movimiento);
            }
            _context.Compras.Add(compra);

            // El Id nace al guardar y la bitácora lo necesita: dos guardados en una transacción (si algo falla, no queda nada)
            try
            {
                await using var transaccion = await _context.Database.BeginTransactionAsync();
                await _context.SaveChangesAsync();
                _context.Bitacora.Add(RegistroBitacora.Crear(EntidadBitacora.Compra, compra.Id.ToString(), AccionBitacora.CompraRegistrada, usuarioId, ahora,
                    $"{compra.Proveedor}, factura {compra.NumeroFactura}, {partidas.Count} partida(s)"));
                await _context.SaveChangesAsync();
                await transaccion.CommitAsync();
            }
            // Otra compra con la misma factura se guardó entre la revisión y este guardado
            catch (LlaveDuplicadaException)
            {
                return ResultadoServicio<CompraDetalleDto>.Conflicto("Esa factura de ese proveedor ya está registrada.");
            }
            // Otra persona cambió la existencia o las piezas de un artículo a la vez (token Version): no se pisa su cambio
            catch (DbUpdateConcurrencyException)
            {
                return ResultadoServicio<CompraDetalleDto>.Conflicto("Otra persona cambió el inventario al mismo tiempo. Vuelve a registrar la compra.");
            }
            // SQL Server eligió esta compra como víctima de un interbloqueo (por ejemplo, contra un ajuste de piezas de la misma herramienta);
            // la transacción ya se deshizo
            catch (Exception ex) when (Interbloqueo.Es(ex))
            {
                return ResultadoServicio<CompraDetalleDto>.Conflicto("Otra operación está usando el inventario. Vuelve a registrar la compra.");
            }

            return await LeerAsync(compra.Id);
        }

        private async Task<string?> ValidarEncabezadoAsync(RegistrarCompraDto datos)
        {
            var hoy = Ahora().Date;
            if (datos.FechaRecepcion == default) return "Indica la fecha de recepción.";
            if (datos.FechaRecepcion.Date > hoy) return "La fecha de recepción no puede ser futura.";
            if (datos.FechaRecepcion.Date < hoy.AddDays(-DiasAtras)) return "La fecha de recepción no puede ser de hace más de un año.";

            var proveedor = datos.Proveedor?.Trim();
            if (string.IsNullOrEmpty(proveedor)) return "Escribe el proveedor.";
            if (proveedor.Length > MaximoProveedor) return $"El proveedor no puede pasar de {MaximoProveedor} caracteres.";
            var factura = datos.NumeroFactura?.Trim();
            if (string.IsNullOrEmpty(factura)) return "Escribe el número de factura o remisión.";
            if (factura.Length > MaximoFactura) return $"La factura no puede pasar de {MaximoFactura} caracteres.";
            if ((datos.NumeroOrdenCompra?.Trim().Length ?? 0) > MaximoFactura) return $"La orden de compra no puede pasar de {MaximoFactura} caracteres.";
            if ((datos.Observaciones?.Trim().Length ?? 0) > MaximoObservaciones)
                return $"Las observaciones no pueden pasar de {MaximoObservaciones} caracteres.";

            if (datos.NumControl is { } numControl)
            {
                var estado = await _context.OrdenesDeTrabajo.AsNoTracking().Where(o => o.Num_control == numControl)
                    .Select(o => (EstadoOrden?)o.Estado).FirstOrDefaultAsync();
                if (estado is null) return $"La orden de trabajo {numControl} no existe.";
                if (estado == EstadoOrden.Cancelada) return $"La orden de trabajo {numControl} está cancelada.";
            }
            return null;
        }

        // Lo que se revisa sin ir a la base: cuántas partidas, de qué artículo, cantidad y costo
        private static string? ValidarFormaDePartidas(List<PartidaCompraDto> partidas)
        {
            if (partidas.Count == 0) return "Agrega al menos una partida.";
            if (partidas.Count > Compra.MaximoPartidas) return $"Una compra lleva como máximo {Compra.MaximoPartidas} partidas.";
            foreach (var p in partidas)
            {
                if (p is null || (p.MaterialId is null) == (p.CodHerramientas is null)) return "Cada partida es de un material o de una herramienta.";
                if (p.Cantidad is < 1 or > MaximoCantidad) return $"La cantidad de cada partida debe estar entre 1 y {MaximoCantidad}.";
                if (p.CostoUnitario is { } costo)
                {
                    if (costo <= 0) return "El costo unitario debe ser mayor a cero.";
                    if (decimal.Round(costo, 2) != costo || costo > MaximoCosto)
                        return $"El costo unitario no puede tener más de dos decimales ni pasar de {MaximoCosto}.";
                }
            }
            return null;
        }

        // Lo que necesita los artículos: que existan, que no se repitan y que la herramienta pueda recibir piezas
        private static string? ValidarArticulos(List<PartidaCompraDto> partidas, Dictionary<int, Material> materiales, Dictionary<int, Herramienta> herramientas)
        {
            foreach (var p in partidas)
            {
                if (p.MaterialId is { } m && !materiales.ContainsKey(m)) return $"El material {m} no existe.";
                if (p.CodHerramientas is { } h && !herramientas.ContainsKey(h)) return $"La herramienta {h} no existe.";
            }

            var vistos = new HashSet<(int?, int?)>();
            foreach (var p in partidas)
            {
                if (vistos.Add((p.MaterialId, p.CodHerramientas))) continue;
                return p.MaterialId is { } m
                    ? $"El material {materiales[m].Codigo} {materiales[m].Nombre} se repite: júntalo en una sola partida."
                    : $"La herramienta {herramientas[p.CodHerramientas!.Value].Nombre_Herramientas} se repite: júntala en una sola partida.";
            }

            // El mismo tope que la entrada suelta (MaterialService): pasarlo dejaría el material sin poder recibir más entradas
            foreach (var p in partidas.Where(p => p.MaterialId is not null))
            {
                var m = materiales[p.MaterialId!.Value];
                if ((long)m.CantidadDisponible + p.Cantidad > MaximoCantidad) return $"El material {m.Codigo} {m.Nombre} pasaría de {MaximoCantidad} de existencia.";
            }

            foreach (var p in partidas.Where(p => p.CodHerramientas is not null))
            {
                var h = herramientas[p.CodHerramientas!.Value];
                if (h.Numero_Serie is not null)
                    return $"La herramienta {h.Nombre_Herramientas} tiene número de serie: es una pieza única y se da de alta sola, no por compra.";
                if (string.Equals(h.EstadoActual.Nombre.Trim(), DadaDeBaja, StringComparison.OrdinalIgnoreCase))
                    return $"La herramienta {h.Nombre_Herramientas} está dada de baja: no recibe piezas.";
                if ((long)h.Cantidad + p.Cantidad > MaximoPiezas) return $"La herramienta {h.Nombre_Herramientas} pasaría de {MaximoPiezas} piezas.";
            }
            return null;
        }

        // ---------- Consultar ----------

        // De la más reciente a la más antigua (por fecha de recepción); misma paginación que SolicitudService
        public async Task<ResultadoServicio<PaginaDto<CompraResumenDto>>> ListarAsync(FiltroCompras filtro)
        {
            var (error, _) = await AccesoPorRol.ComprobarAsync(_context, _usuario, Rol.RegistranCompras, "Tu rol no consulta las compras.");
            if (error is not null) return ResultadoServicio<PaginaDto<CompraResumenDto>>.DesdeError(error);
            if (filtro.Desde is { } d && filtro.Hasta is { } h && d.Date > h.Date)
                return ResultadoServicio<PaginaDto<CompraResumenDto>>.Invalido("La fecha inicial no puede ser posterior a la final.");

            var consulta = _context.Compras.AsNoTracking();
            if (filtro.Desde is { } desde) consulta = consulta.Where(c => c.FechaRecepcion >= desde.Date);
            if (filtro.Hasta is { } hasta) consulta = consulta.Where(c => c.FechaRecepcion <= hasta.Date);
            if (!string.IsNullOrWhiteSpace(filtro.Texto))
            {
                var texto = filtro.Texto.Trim().ToLower();
                consulta = consulta.Where(c => c.Proveedor.ToLower().Contains(texto) || c.NumeroFactura.ToLower().Contains(texto)
                    || (c.NumeroOrdenCompra != null && c.NumeroOrdenCompra.ToLower().Contains(texto)));
            }

            var tamanoPagina = filtro.TamanoPagina is < 1 or > TamanoMaximoPagina ? TamanoPaginaPorOmision : filtro.TamanoPagina;
            var total = await consulta.CountAsync();
            var pagina = Math.Min(Math.Max(1, filtro.Pagina), Math.Max(1, (int)Math.Ceiling(total / (double)tamanoPagina)));

            var datos = await consulta
                .OrderByDescending(c => c.FechaRecepcion).ThenByDescending(c => c.Id)
                .Skip((pagina - 1) * tamanoPagina)
                .Take(tamanoPagina)
                .Select(c => new CompraResumenDto
                {
                    Id = c.Id,
                    FechaRecepcion = c.FechaRecepcion,
                    Proveedor = c.Proveedor,
                    NumeroFactura = c.NumeroFactura,
                    NumeroOrdenCompra = c.NumeroOrdenCompra,
                    NumControl = c.Num_Control,
                    Partidas = c.Partidas.Count,
                    // Solo las partidas con costo; null si ninguna lo trae (igual en SQL y en memoria)
                    Total = c.Partidas.Any(p => p.CostoUnitario != null)
                        ? c.Partidas.Where(p => p.CostoUnitario != null).Sum(p => p.CostoUnitario!.Value * p.Cantidad)
                        : null
                })
                .ToListAsync();

            return ResultadoServicio<PaginaDto<CompraResumenDto>>.Ok(new PaginaDto<CompraResumenDto>
            {
                Pagina = pagina, TamanoPagina = tamanoPagina, Total = total, Datos = datos
            });
        }

        public async Task<ResultadoServicio<CompraDetalleDto>> ObtenerAsync(int id)
        {
            var (error, _) = await AccesoPorRol.ComprobarAsync(_context, _usuario, Rol.RegistranCompras, "Tu rol no consulta las compras.");
            if (error is not null) return ResultadoServicio<CompraDetalleDto>.DesdeError(error);
            return await LeerAsync(id);
        }

        // ---------- Leer ----------

        private async Task<ResultadoServicio<CompraDetalleDto>> LeerAsync(int id)
        {
            var compra = await _context.Compras.AsNoTracking()
                .Where(c => c.Id == id)
                .Select(c => new CompraDetalleDto
                {
                    Id = c.Id,
                    FechaRecepcion = c.FechaRecepcion,
                    Proveedor = c.Proveedor,
                    NumeroFactura = c.NumeroFactura,
                    NumeroOrdenCompra = c.NumeroOrdenCompra,
                    NumControl = c.Num_Control,
                    Observaciones = c.Observaciones,
                    RegistradaPor = c.Usuario.Nombre + " " + c.Usuario.Apellido,
                    FechaRegistro = c.FechaRegistro,
                    Partidas = c.Partidas.OrderBy(p => p.Id).Select(p => new PartidaDetalleDto
                    {
                        Tipo = p.MaterialId != null ? "Material" : "Herramienta",
                        ArticuloId = p.MaterialId ?? p.Cod_Herramientas!.Value,
                        Codigo = p.MaterialId != null ? p.Material!.Codigo : p.Cod_Herramientas!.Value.ToString(),
                        Nombre = p.MaterialId != null ? p.Material!.Nombre : p.Herramienta!.Nombre_Herramientas,
                        UnidadOMarca = p.MaterialId != null ? p.Material!.UnidadMedida : p.Herramienta!.Marca,
                        Cantidad = p.Cantidad,
                        CostoUnitario = p.CostoUnitario,
                        Importe = p.CostoUnitario * p.Cantidad
                    }).ToList()
                })
                .FirstOrDefaultAsync();
            if (compra is null) return ResultadoServicio<CompraDetalleDto>.NoEncontrado($"No existe la compra {id}.");

            compra.Total = compra.Partidas.Any(p => p.Importe is not null) ? compra.Partidas.Sum(p => p.Importe ?? 0) : null;
            return ResultadoServicio<CompraDetalleDto>.Ok(compra);
        }
    }
}
