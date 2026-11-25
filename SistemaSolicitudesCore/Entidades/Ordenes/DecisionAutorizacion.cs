using SistemaSolicitudesCore.Entidades.Usuarios;

namespace SistemaSolicitudesCore.Entidades.Ordenes
{
    public enum ResolucionAutorizacion
    {
        Aprobada = 1,
        Rechazada = 2,
        Reabierta = 3,
        Cancelada = 4
    }

    // Una decisión sobre el gasto de una orden (validar, dar visto bueno, autorizar, rechazar, reabrir o cancelar).
    // Es evidencia de auditoría: solo se inserta, nunca se edita ni se borra (la base de datos lo impide con un trigger)
    // y la purga de la bitácora no la toca. Cada ronda de rechazo y reapertura queda completa
    public class DecisionAutorizacion
    {
        public const int MaximoMotivo = 500;

        // EF Core la usa al leer de la base; el código crea decisiones con Crear
        private DecisionAutorizacion() { }

        // paso = el valor de Autorizacion en que estaba la orden cuando se tomó la decisión
        public static DecisionAutorizacion Crear(int numControl, AutorizacionOrden paso, ResolucionAutorizacion resolucion,
            int usuarioId, DateTime fecha, string? motivo = null, string? partida = null, decimal? montoAutorizado = null)
        {
            if (paso is not (AutorizacionOrden.PorValidar or AutorizacionOrden.PorVoBo or AutorizacionOrden.PorPresupuesto or AutorizacionOrden.Rechazada))
                throw new ArgumentException("El paso de la decisión no es válido.", nameof(paso));
            if (!Enum.IsDefined(resolucion))
                throw new ArgumentException("La resolución no es válida.", nameof(resolucion));
            if (motivo?.Trim().Length > MaximoMotivo)
                throw new ArgumentException($"El motivo no puede pasar de {MaximoMotivo} caracteres.", nameof(motivo));

            return new DecisionAutorizacion
            {
                Num_Control = numControl,
                Paso = paso,
                Resolucion = resolucion,
                UsuarioId = usuarioId,
                Fecha = fecha,
                Motivo = string.IsNullOrWhiteSpace(motivo) ? null : motivo.Trim(),
                Partida = partida,
                MontoAutorizado = montoAutorizado
            };
        }

        public int Id { get; private set; }

        public int Num_Control { get; private set; }
        public OrdenDeTrabajo Orden { get; set; } = null!;

        public AutorizacionOrden Paso { get; private set; }
        public ResolucionAutorizacion Resolucion { get; private set; }

        public int UsuarioId { get; private set; }
        public Usuario Usuario { get; set; } = null!;

        public DateTime Fecha { get; private set; }

        public string? Motivo { get; private set; }

        // Solo en la aprobación de Finanzas
        public string? Partida { get; private set; }
        public decimal? MontoAutorizado { get; private set; }
    }
}
