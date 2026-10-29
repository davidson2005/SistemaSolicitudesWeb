namespace SistemaSolicitudesApplication.Dashboard
{
    public class DashboardResumenDto
    {
        public int SolicitudesPendientes { get; set; }
        public int SolicitudesHoy { get; set; }
        public int OrdenesActivas { get; set; }
        public int HerramientasDisponibles { get; set; }
        public int TecnicosAsignados { get; set; }
        public int TotalTecnicos { get; set; }
        public int MantenimientosFinalizados { get; set; }
        public int EficienciaMes { get; set; }
        public int ObjetivoEficiencia { get; set; }
        public List<AlertaDto> Alertas { get; set; } = new();
    }

    public class AlertaDto
    {
        public string Tipo { get; set; } = "warning"; // "warning" o "danger" (clases de Bootstrap)
        public string Mensaje { get; set; } = string.Empty;
    }
}
