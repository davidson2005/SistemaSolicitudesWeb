using System.Linq.Expressions;
using SistemaSolicitudesCore.Entidades.Inventario;
using SistemaSolicitudesCore.Entidades.Usuarios;

namespace SistemaSolicitudesCore.Entidades.Ordenes
{
    // Una herramienta que se pide o se presta a un técnico para una orden (RF-012, RF-013). El estado solo cambia con los métodos de la
    // entidad: Solicitada → Prestada → Devuelta, o Prestada → Perdida → Cobrada; una petición también puede Rechazada. Los setters son
    // internal (los usa EF y las pruebas, nadie más). Una misma orden puede pedir la misma herramienta más de una vez (cada petición es una fila)
    public class OrdenHerramienta
    {
        public const int MaximoObservaciones = 200;

        // Tope de la columna decimal(10,2) del monto cobrado
        public const decimal MontoMaximo = 99_999_999.99m;

        // EF Core la usa al leer de la base; el código crea préstamos con Solicitar o Prestar
        internal OrdenHerramienta() { }

        // El técnico de la orden pide la herramienta: todavía no sale del almacén
        public static OrdenHerramienta Solicitar(int numControl, int codHerramientas, int cantidad, int tecnicoId, DateTime fecha) =>
            Crear(numControl, codHerramientas, cantidad, tecnicoId, fecha, EstadoPrestamo.Solicitada);

        // El Encargado entrega la herramienta sin que el técnico la haya pedido antes en el sistema
        public static OrdenHerramienta Prestar(int numControl, int codHerramientas, int cantidad, int tecnicoId, DateTime fecha) =>
            Crear(numControl, codHerramientas, cantidad, tecnicoId, fecha, EstadoPrestamo.Prestada);

        private static OrdenHerramienta Crear(int numControl, int codHerramientas, int cantidad, int tecnicoId, DateTime fecha, EstadoPrestamo estado)
        {
            if (numControl <= 0) throw new ArgumentOutOfRangeException(nameof(numControl), "La orden es requerida.");
            if (codHerramientas <= 0) throw new ArgumentOutOfRangeException(nameof(codHerramientas), "La herramienta es requerida.");
            if (cantidad <= 0) throw new ArgumentOutOfRangeException(nameof(cantidad), "La cantidad debe ser mayor a cero.");
            if (tecnicoId <= 0) throw new ArgumentOutOfRangeException(nameof(tecnicoId), "El técnico es requerido.");

            return new OrdenHerramienta
            {
                Num_Control = numControl,
                Cod_Herramientas = codHerramientas,
                Cantidad_Utilizada = cantidad,
                TecnicoId = tecnicoId,
                FechaPrestamo = fecha,
                Estado = estado
            };
        }

        public int Id { get; internal set; }

        // Si dos peticiones cambian el préstamo a la vez (entregar y rechazar, devolver y perder), la segunda falla en lugar de pisar a la primera
        public byte[] Version { get; internal set; } = [];

        // Clave Foránea hacia OrdenDeTrabajo
        public int Num_Control { get; internal set; }

        public OrdenDeTrabajo OrdenDeTrabajo { get; internal set; } = null!;

        // Clave Foránea hacia Herramienta
        public int Cod_Herramientas { get; internal set; }

        public Herramienta Herramienta { get; internal set; } = null!;

        // Piezas pedidas o prestadas
        public int Cantidad_Utilizada { get; internal set; }

        // Datos del préstamo
        // Técnico (Usuario) responsable de la herramienta
        public int TecnicoId { get; internal set; }

        public Usuario Tecnico { get; internal set; } = null!;

        // Cuándo se pidió; al entregarse pasa a ser cuándo salió del almacén
        public DateTime FechaPrestamo { get; internal set; }

        // NULL mientras no se haya devuelto
        public DateTime? FechaDevolucion { get; internal set; }

        public EstadoPrestamo Estado { get; internal set; } = EstadoPrestamo.Prestada;

        public string? Observaciones { get; internal set; } // Ej. "Se devolvió con la punta dañada" / Opcional

        // Lo que valía reponer una pieza cuando se reportó la pérdida: el cobro usa este valor aunque el precio cambie después
        public decimal? ValorReposicionAlPerder { get; internal set; }

        // Lo que se le cobró al técnico por las piezas perdidas (valor de reposición × piezas) y cuándo
        public decimal? MontoCobrado { get; internal set; }
        public DateTime? FechaCobro { get; internal set; }

        // El técnico todavía tiene la herramienta. Es una expresión para que EF la traduzca a SQL
        public static readonly Expression<Func<OrdenHerramienta, bool>> SigueSinDevolver =
            oh => oh.Estado == EstadoPrestamo.Prestada;

        // Solicitada → Prestada: el Encargado entrega las piezas
        public void Entregar(DateTime fecha)
        {
            Exigir(EstadoPrestamo.Solicitada, "entregarse");
            Estado = EstadoPrestamo.Prestada;
            FechaPrestamo = fecha;
        }

        // Solicitada → Rechazada: el Encargado no entrega la petición (el motivo es obligatorio)
        public void RechazarPeticion(string motivo)
        {
            Exigir(EstadoPrestamo.Solicitada, "rechazarse");
            var texto = Texto(motivo, "El motivo");   // primero se valida: si falla, el préstamo no cambia de estado
            Estado = EstadoPrestamo.Rechazada;
            Observaciones = texto;
        }

        // Prestada → Devuelta: las piezas vuelven a estar disponibles
        public void Devolver(DateTime fecha, string? observaciones)
        {
            Exigir(EstadoPrestamo.Prestada, "devolverse");
            var texto = TextoOpcional(observaciones);
            Estado = EstadoPrestamo.Devuelta;
            FechaDevolucion = fecha;
            Observaciones = texto;
        }

        // Prestada → Perdida: queda pendiente de cobro al técnico (las piezas las descuenta la herramienta con DarPorPerdidas)
        public void ReportarPerdida(string observaciones, decimal valorReposicion)
        {
            Exigir(EstadoPrestamo.Prestada, "reportarse como perdida");
            var texto = Texto(observaciones, "La observación");
            if (valorReposicion < 0) throw new ArgumentOutOfRangeException(nameof(valorReposicion), "El valor de reposición no puede ser negativo.");
            if (valorReposicion * Cantidad_Utilizada > MontoMaximo)
                throw new ArgumentOutOfRangeException(nameof(valorReposicion), "El monto a cobrar pasa del máximo que se puede registrar.");
            Estado = EstadoPrestamo.Perdida;
            ValorReposicionAlPerder = valorReposicion;
            Observaciones = texto;
        }

        // Perdida → Cobrada: monto = valor de reposición × piezas perdidas (RF-013)
        public void Cobrar(DateTime fecha, string? observaciones, decimal valorSiFalta = 0)
        {
            Exigir(EstadoPrestamo.Perdida, "cobrarse");
            var texto = TextoOpcional(observaciones);

            Estado = EstadoPrestamo.Cobrada;
            // Las pérdidas anteriores a este campo no guardaron el valor: se cobran con el que se pase (el actual de la herramienta)
            var valor = ValorReposicionAlPerder ?? valorSiFalta;
            if (valor < 0 || valor * Cantidad_Utilizada > MontoMaximo) throw new InvalidOperationException("El monto a cobrar no es válido.");
            ValorReposicionAlPerder = valor;
            MontoCobrado = valor * Cantidad_Utilizada;
            FechaCobro = fecha;
            Observaciones = texto ?? Observaciones;
        }

        private void Exigir(EstadoPrestamo esperado, string accion)
        {
            if (Estado != esperado)
                throw new InvalidOperationException($"El préstamo está {Estado} y solo puede {accion} cuando está {esperado}.");
        }

        private static string Texto(string? valor, string nombre)
        {
            var texto = valor?.Trim();
            if (string.IsNullOrEmpty(texto)) throw new ArgumentException($"{nombre} es requerido.", nameof(valor));
            if (texto.Length > MaximoObservaciones) throw new ArgumentException($"{nombre} no puede pasar de {MaximoObservaciones} caracteres.", nameof(valor));
            return texto;
        }

        private static string? TextoOpcional(string? valor) => string.IsNullOrWhiteSpace(valor) ? null : Texto(valor, "La observación");
    }

    public enum EstadoPrestamo
    {
        Prestada = 1,   // El técnico todavía la tiene
        Devuelta = 2,   // Se regresó al almacén
        Perdida = 3,    // El técnico reportó que se perdió
        Cobrada = 4,    // Se perdió y ya se cobró al responsable
        Solicitada = 5, // El técnico la pidió y el Encargado todavía no la entrega
        Rechazada = 6   // El Encargado no entregó la petición
    }
}
