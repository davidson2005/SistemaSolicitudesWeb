using System;
using System.Collections.Generic;
using System.Text;
using SistemaSolicitudesCore.Entidades.Catalogos;
using SistemaSolicitudesCore.Entidades.Solicitudes;
using SistemaSolicitudesCore.Entidades.Usuarios;

namespace SistemaSolicitudesCore.Entidades.Ordenes
{
    public class OrdenDeTrabajo
    {
        public int Num_control { get; set; }

        public string Folio_Solicitud { get; set; } = string.Empty;

        public Solicitud Solicitud { get; set; } = null!; // Navigation property to the related Solicitud entity

        // Relación con TipoServicio
        public int TipoServicioId { get; set; }

        public TipoServicio TipoServicio { get; set; } = null!; // Navigation property to the related TipoServicio entity

        // El área es la de la solicitud (Solicitud.AreaID_Solicitante), no se repite aquí
        // Relación con Usuario (Técnico asignado)
        public int? TecnicoIdAsignado { get; set; }

        public Usuario? TecnicoAsignado { get; set; } // Navigation property to the related Usuario entity

        // La fija quien crea la orden (con TimeProvider, no DateTime.Now)
        public required DateTime FechaRealizacion { get; set; }

        // Descripción del trabajo que se va a hacer (la llena el encargado)
        public string TrabajoARealizar { get; set; } = string.Empty;

        // Lo que realmente se hizo (lo llena el técnico al terminar)
        public string? TrabajoRealizado { get; set; }

        // Interno = lo hace un técnico de la institución / Externo = lo hace un proveedor
        public TipoEjecucion Ejecucion { get; set; } = TipoEjecucion.Interno;

        // Solo se llena si la orden es externa (en ese caso TecnicoIdAsignado puede quedar en NULL)
        public string? ProveedorExterno { get; set; }

        // Relación con Usuario (quien aprueba la orden)
        public int? AprobadoPorId { get; set; }

        public Usuario? AprobadoPor { get; set; } // Navigation property to the related Usuario entity

        public DateTime? FechaAprobacion { get; set; }

        public DateTime? FechaVerificacion { get; set; }

        public int? UsuarioId_Verificador { get; set; }

        public Usuario? Usuario_Verificador { get; set; } // Navigation property to the related Usuario entity

        public GestionMantenimiento TipoGestion { get; set; }

        public EstadoOrden Estado { get; set; } = EstadoOrden.Asignada;

        // Solo aplica a las órdenes de mantenimiento programado (TipoGestion = Programada); en las demás queda en NULL
        public ProgramaMantenimiento? Programa { get; set; }

        public PrioridadOrden Prioridad { get; set; } = PrioridadOrden.Normal;

        // El dinero, aparte del avance del trabajo: si el dictamen requiere compra o proveedor, la orden no pasa de
        // EnDiagnostico a EnProceso hasta que esté Autorizada
        public AutorizacionOrden Autorizacion { get; set; } = AutorizacionOrden.NoRequiere;

        // Días que el técnico estima para la reparación (los fija el dictamen). El solicitante lo consulta en su panel
        public int? DiasEstimados { get; set; }

        // Se llenan cuando Finanzas autoriza el gasto (partida de 5 dígitos y monto autorizado)
        public string? Partida { get; set; }
        public decimal? MontoAutorizado { get; set; }

        public Dictamen? Dictamen { get; set; }

        public CotizacionOrden? Cotizacion { get; set; }

        // Historial de decisiones sobre el gasto: solo se agregan, nunca se editan
        public ICollection<DecisionAutorizacion> Decisiones { get; set; } = new List<DecisionAutorizacion>();

        public ICollection<OrdenHerramienta> OrdenHerramientas { get; set; } = new List<OrdenHerramienta>();
        public ICollection<OrdenMaterial> OrdenMateriales { get; set; } = new List<OrdenMaterial>();
    }

    public enum AutorizacionOrden
    {
        NoRequiere = 1,      // Camino A: se repara con material de almacén, sin gasto
        PorValidar = 2,      // Camino B: el jefe ejecutor valida el dictamen
        PorVoBo = 3,         // Visto bueno del subdirector
        PorPresupuesto = 4,  // Finanzas valida la partida presupuestal
        Autorizada = 5,
        Rechazada = 6
    }

    public enum EstadoOrden
    {
        PorAsignar = 7,        // La orden interna fue creada y todavía no tiene técnico (lo asigna el jefe de oficina o el jefe ejecutor)
        EnDiagnostico = 8,     // El técnico revisa el equipo en sitio y emite el dictamen
        Asignada = 1,          // La orden fue creada y tiene un técnico (o proveedor) asignado
        EnProceso = 2,         // El técnico comenzó a trabajar en ella
        EnPausa = 3,           // Detenida por falta de herramientas, repuestos o permisos
        FinalizadaTecnico = 4, // El técnico terminó el trabajo físico
        Cerrada = 5,           // El verificador/supervisor revisó y aprobó el trabajo
        Cancelada = 6
    }
    public enum GestionMantenimiento
    {
        Preventivo = 1,
        Correctivo = 2,
        Solicitud = 3,
        Programada = 4
    }
    public enum ProgramaMantenimiento
    {
        Anual = 1,
        Trimestral = 2,
        Extraordinario = 3,
        Infraestructura = 4
    }
    public enum PrioridadOrden
    {
        Normal = 1,
        Urgente = 2
    }
    public enum TipoEjecucion
    {
        Interno = 1,
        Externo = 2
    }
}
