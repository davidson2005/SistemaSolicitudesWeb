using System.Text.Json.Serialization;

namespace SistemaSolicitudesApplication.Dashboard
{
    public class DashboardResumenDto
    {
        public int SolicitudesPendientes { get; set; }
        public int SolicitudesHoy { get; set; }
        public int OrdenesActivas { get; set; }
        public int OrdenesPendientes { get; set; }   // asignadas o en pausa: todavía no avanzan
        public int OrdenesEnProceso { get; set; }
        public int HerramientasDisponibles { get; set; }
        public int TecnicosAsignados { get; set; }
        public int TotalTecnicos { get; set; }
        public int MantenimientosFinalizados { get; set; }   // cerradas con la conformidad del solicitante
        public int OrdenesPorConformidad { get; set; }       // terminadas por el técnico, esperando la conformidad
        public int EficienciaMes { get; set; }
        public int ObjetivoEficiencia { get; set; }
        public List<AlertaDto> Alertas { get; set; } = new();
    }

    // Qué tan urgente es una alerta. La vista decide cómo pintarla
    [JsonConverter(typeof(JsonStringEnumConverter))]
    public enum SeveridadAlerta
    {
        Media,
        Alta
    }

    public class AlertaDto
    {
        public SeveridadAlerta Severidad { get; set; } = SeveridadAlerta.Media;
        public string Mensaje { get; set; } = string.Empty;
    }
}
