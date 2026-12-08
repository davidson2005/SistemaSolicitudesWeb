using SistemaSolicitudesCore.Entidades.Catalogos;
using SistemaSolicitudesCore.Entidades.Ordenes;

namespace SistemaSolicitudesCore.Entidades.Inventario
{
    // Una herramienta del almacén (un lote de piezas iguales). El total de piezas (Cantidad) solo cambia con AgregarPiezas, QuitarPiezas y
    // DarPorPerdidas, que dejan en el mismo acto su movimiento de inventario: el total y su historial no pueden descuadrarse. Los setters son
    // internal (los usa EF y las pruebas, nadie más)
    public class Herramienta
    {
        // Nombre del estado del catálogo que la lógica necesita reconocer: solo una herramienta Activa se presta (RF-012)
        public const string EstadoActiva = "Activa";

        // EF Core la usa al leer de la base; el código crea herramientas con Crear
        internal Herramienta() { }

        public static Herramienta Crear(string nombre, string marca, string? numeroSerie, int cantidad, decimal valorReposicion,
            DateTime fechaAdquisicion, int condicionId, int estadoId, int? areaId, int? categoriaId, DateTime fecha, int usuarioId)
        {
            if (string.IsNullOrWhiteSpace(nombre)) throw new ArgumentException("El nombre es requerido.", nameof(nombre));
            // Sin número de serie se puede dar de alta con 0 piezas: es el catálogo, y las piezas llegan después con una compra
            if (cantidad < 0) throw new ArgumentOutOfRangeException(nameof(cantidad), "La cantidad no puede ser negativa.");
            if (valorReposicion < 0) throw new ArgumentOutOfRangeException(nameof(valorReposicion), "El valor de reposición no puede ser negativo.");
            var serie = string.IsNullOrWhiteSpace(numeroSerie) ? null : numeroSerie.Trim();
            if (serie is not null && cantidad != 1) throw new ArgumentException("El número de serie solo se registra cuando hay una sola pieza.", nameof(numeroSerie));

            var herramienta = new Herramienta
            {
                Nombre_Herramientas = nombre.Trim(),
                Marca = marca?.Trim() ?? string.Empty,
                Numero_Serie = serie,
                Cantidad = cantidad,
                ValorReposicion = valorReposicion,
                Fecha_Adquisicion = fechaAdquisicion,
                CondicionId = condicionId,
                EstadoActualId = estadoId,
                AreaId = areaId,
                CategoriaId = categoriaId
            };
            // El alta con piezas es una entrada: así el historial explica de dónde salió cada pieza
            if (cantidad > 0) herramienta.Registrar(TipoMovimiento.Entrada, cantidad, fecha, usuarioId);
            return herramienta;
        }

        public int Cod_Herramientas { get; internal set; }
        public string Nombre_Herramientas { get; internal set; } = string.Empty;

        // Piezas en total (las prestadas cuentan, las perdidas y dadas de baja ya no)
        public int Cantidad { get; internal set; }

        // Cuánto cuesta reponer una pieza; con él se calcula el cobro de las que se pierden (RF-013)
        public decimal ValorReposicion { get; internal set; }

        // Si dos peticiones cambian el total a la vez, la segunda falla en lugar de pisar a la primera
        public byte[] Version { get; internal set; } = [];

        // Claves Foráneas
        public int CondicionId { get; internal set; }
        public CondicionHerramienta Condicion { get; internal set; } = null!;
        public int EstadoActualId { get; internal set; }
        public EstadoHerramienta EstadoActual { get; internal set; } = null!;
        // FK Opcional a Área (NULL si está en almacén general)
        public int? AreaId { get; internal set; }
        public Area? Area { get; internal set; }
        // Solo si Cantidad = 1: un número de serie describe una pieza (lo exige un CHECK en la BD)
        public string? Numero_Serie { get; internal set; }
        public DateTime Fecha_Adquisicion { get; internal set; }
        public string Marca { get; internal set; } = string.Empty;

        // Opcional: las herramientas anteriores a las categorías quedan sin clasificar
        public int? CategoriaId { get; internal set; }
        public Categoria? Categoria { get; internal set; }

        public ICollection<OrdenHerramienta> OrdenHerramientas { get; internal set; } = new List<OrdenHerramienta>();
        public ICollection<MovimientoInventario> Movimientos { get; internal set; } = new List<MovimientoInventario>();

        // Piezas que se pueden prestar. Las piezas prestadas se cuentan con una consulta
        // (sumando Cantidad_Utilizada de los préstamos que cumplen OrdenHerramienta.SigueSinDevolver),
        // así el resultado no depende de haber cargado OrdenHerramientas con Include
        public int CantidadDisponible(int piezasPrestadas) => Math.Max(0, Cantidad - piezasPrestadas);

        // Indica si se puede prestar la cantidad pedida
        public bool PuedePrestar(int cantidad, int piezasPrestadas) =>
            cantidad > 0 && cantidad <= CantidadDisponible(piezasPrestadas);

        // Los datos descriptivos. El total de piezas no se cambia por aquí: tiene su propio movimiento
        public void ActualizarDatos(string nombre, string marca, string? numeroSerie, decimal valorReposicion, int condicionId, int estadoId,
            int? areaId, int? categoriaId)
        {
            if (string.IsNullOrWhiteSpace(nombre)) throw new ArgumentException("El nombre es requerido.", nameof(nombre));
            if (valorReposicion < 0) throw new ArgumentOutOfRangeException(nameof(valorReposicion), "El valor de reposición no puede ser negativo.");
            var serie = string.IsNullOrWhiteSpace(numeroSerie) ? null : numeroSerie.Trim();
            // Con 0 piezas (se perdieron todas) conserva su número de serie
            if (serie is not null && Cantidad > 1) throw new ArgumentException("El número de serie solo se registra cuando hay una sola pieza.", nameof(numeroSerie));

            Nombre_Herramientas = nombre.Trim();
            Marca = marca?.Trim() ?? string.Empty;
            Numero_Serie = serie;
            ValorReposicion = valorReposicion;
            // Las claves nuevas se leen de nuevo de la base: la navegación vieja ya no es la de la herramienta
            if (CondicionId != condicionId) Condicion = null!;
            if (EstadoActualId != estadoId) EstadoActual = null!;
            if (AreaId != areaId) Area = null;
            if (CategoriaId != categoriaId) Categoria = null;
            CondicionId = condicionId;
            EstadoActualId = estadoId;
            AreaId = areaId;
            CategoriaId = categoriaId;
        }

        // Piezas nuevas que entran al almacén (RF-024)
        public MovimientoInventario AgregarPiezas(int cantidad, DateTime fecha, int usuarioId)
        {
            if (cantidad <= 0) throw new ArgumentOutOfRangeException(nameof(cantidad), "La cantidad debe ser mayor a cero.");
            if (Numero_Serie is not null) throw new InvalidOperationException("Una herramienta con número de serie es una sola pieza: no se le agregan más.");

            Cantidad = checked(Cantidad + cantidad);
            return Registrar(TipoMovimiento.Entrada, cantidad, fecha, usuarioId);
        }

        // Piezas que salen del almacén sin estar prestadas (se rompieron, se donaron...). Las que están prestadas no se pueden dar de baja
        public MovimientoInventario QuitarPiezas(int cantidad, int piezasPrestadas, DateTime fecha, int usuarioId)
        {
            if (cantidad <= 0) throw new ArgumentOutOfRangeException(nameof(cantidad), "La cantidad debe ser mayor a cero.");
            if (cantidad > CantidadDisponible(piezasPrestadas))
                throw new InvalidOperationException($"Solo hay {CantidadDisponible(piezasPrestadas)} pieza(s) de {Nombre_Herramientas} sin prestar.");

            Cantidad -= cantidad;
            return Registrar(TipoMovimiento.Salida, cantidad, fecha, usuarioId);
        }

        // Piezas que un técnico perdió: dejan de existir aunque estuvieran prestadas (RF-013)
        public MovimientoInventario DarPorPerdidas(int cantidad, DateTime fecha, int usuarioId)
        {
            if (cantidad <= 0) throw new ArgumentOutOfRangeException(nameof(cantidad), "La cantidad debe ser mayor a cero.");
            if (cantidad > Cantidad) throw new InvalidOperationException($"No hay {cantidad} pieza(s) de {Nombre_Herramientas}.");

            Cantidad -= cantidad;
            return Registrar(TipoMovimiento.Salida, cantidad, fecha, usuarioId);
        }

        // Un cambio de la condición (por ejemplo, regresó dañada)
        public void CambiarCondicion(int condicionId)
        {
            if (CondicionId != condicionId) Condicion = null!;
            CondicionId = condicionId;
        }

        private MovimientoInventario Registrar(TipoMovimiento tipo, int cantidad, DateTime fecha, int usuarioId)
        {
            var movimiento = MovimientoInventario.ParaHerramienta(Cod_Herramientas, tipo, cantidad, fecha, usuarioId);
            Movimientos.Add(movimiento);
            return movimiento;
        }
    }

    public class CondicionHerramienta
    {
        public int Id { get; set; }
        public string Nombre { get; set; } = string.Empty;
        public ICollection<Herramienta> Herramientas { get; set; } = new List<Herramienta>();
    }

    public class EstadoHerramienta
    {
        public int Id { get; set; }
        public string Nombre { get; set; } = string.Empty;
        // Relación 1:N hacia Herramienta
        public ICollection<Herramienta> Herramientas { get; set; } = new List<Herramienta>();
    }
}
