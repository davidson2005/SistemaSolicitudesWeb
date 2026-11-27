using System;
using System.Collections.Generic;
using System.Text;
using SistemaSolicitudesCore.Entidades.Catalogos;
using SistemaSolicitudesCore.Entidades.Solicitudes;
using SistemaSolicitudesCore.Entidades.Usuarios;

namespace SistemaSolicitudesCore.Entidades.Ordenes
{
    // Una orden de trabajo. Su estado, su autorización y sus datos de cierre solo cambian con los métodos de esta clase,
    // que revisan que la transición sea válida: ningún servicio puede dejarla en un estado imposible (por ejemplo cerrar
    // una orden que el técnico no ha finalizado) ni saltarse el paso de la autorización del gasto
    public class OrdenDeTrabajo
    {
        public const int MaximoTrabajoARealizar = 200;
        public const int MaximoTrabajoRealizado = 1000;
        public const int MaximoProveedor = 100;

        // EF Core la usa al leer de la base; el código crea órdenes con Crear
        private OrdenDeTrabajo() { }

        // Una orden interna nace PorAsignar (sin técnico) o Asignada; una externa siempre nace Asignada y con el gasto en
        // visto bueno del subdirector: quien la crea (el jefe ejecutor) ya la validó. La interna no lleva gasto hasta el dictamen
        public static OrdenDeTrabajo Crear(string folioSolicitud, int tipoServicioId, int? tecnicoId, DateTime fechaRealizacion,
            string trabajoARealizar, TipoEjecucion ejecucion, string? proveedorExterno, string? contactoProveedor, GestionMantenimiento tipoGestion,
            ProgramaMantenimiento? programa, PrioridadOrden prioridad)
        {
            if (string.IsNullOrWhiteSpace(folioSolicitud))
                throw new ArgumentException("El folio de la solicitud es requerido.", nameof(folioSolicitud));
            if (string.IsNullOrWhiteSpace(trabajoARealizar) || trabajoARealizar.Length > MaximoTrabajoARealizar)
                throw new ArgumentException($"El trabajo a realizar es requerido y no puede pasar de {MaximoTrabajoARealizar} caracteres.", nameof(trabajoARealizar));
            if (!Enum.IsDefined(ejecucion)) throw new ArgumentException("La ejecución no es válida.", nameof(ejecucion));
            if (ejecucion == TipoEjecucion.Externo && tecnicoId is not null)
                throw new ArgumentException("Una orden externa no lleva técnico.", nameof(tecnicoId));
            // Una orden externa registra quién hace el trabajo y cómo localizarlo (RF-010)
            if (ejecucion == TipoEjecucion.Externo
                && (string.IsNullOrWhiteSpace(proveedorExterno) || proveedorExterno.Length > MaximoProveedor
                    || string.IsNullOrWhiteSpace(contactoProveedor) || contactoProveedor.Length > MaximoProveedor))
                throw new ArgumentException($"Una orden externa lleva el nombre del proveedor y un contacto, de hasta {MaximoProveedor} caracteres cada uno.", nameof(proveedorExterno));

            return new OrdenDeTrabajo
            {
                Folio_Solicitud = folioSolicitud,
                TipoServicioId = tipoServicioId,
                TecnicoIdAsignado = tecnicoId,
                FechaRealizacion = fechaRealizacion,
                TrabajoARealizar = trabajoARealizar,
                Ejecucion = ejecucion,
                ProveedorExterno = proveedorExterno,
                ContactoProveedor = contactoProveedor,
                TipoGestion = tipoGestion,
                Programa = programa,
                Prioridad = prioridad,
                Estado = ejecucion == TipoEjecucion.Interno && tecnicoId is null ? EstadoOrden.PorAsignar : EstadoOrden.Asignada,
                Autorizacion = ejecucion == TipoEjecucion.Externo ? AutorizacionOrden.PorVoBo : AutorizacionOrden.NoRequiere
            };
        }

        // El número de control lo da la base al guardar
        public int Num_control { get; private set; }

        public string Folio_Solicitud { get; private set; } = string.Empty;

        public Solicitud Solicitud { get; set; } = null!; // Navigation property to the related Solicitud entity

        // Relación con TipoServicio
        public int TipoServicioId { get; private set; }

        public TipoServicio TipoServicio { get; set; } = null!; // Navigation property to the related TipoServicio entity

        // El área es la de la solicitud (Solicitud.AreaID_Solicitante), no se repite aquí
        // Relación con Usuario (Técnico asignado)
        public int? TecnicoIdAsignado { get; private set; }

        public Usuario? TecnicoAsignado { get; set; } // Navigation property to the related Usuario entity

        // La fija quien crea la orden (con TimeProvider, no DateTime.Now)
        public DateTime FechaRealizacion { get; private set; }

        // Descripción del trabajo que se va a hacer (la llena el encargado)
        public string TrabajoARealizar { get; private set; } = string.Empty;

        // Lo que realmente se hizo (lo llena el técnico al terminar)
        public string? TrabajoRealizado { get; private set; }

        // Interno = lo hace un técnico de la institución / Externo = lo hace un proveedor
        public TipoEjecucion Ejecucion { get; private set; } = TipoEjecucion.Interno;

        // Solo se llena si la orden es externa (en ese caso TecnicoIdAsignado puede quedar en NULL)
        public string? ProveedorExterno { get; private set; }

        // Teléfono o correo para localizar al proveedor; solo en las órdenes externas (en las anteriores a este campo queda en NULL)
        public string? ContactoProveedor { get; private set; }

        // Relación con Usuario (quien aprueba la orden)
        public int? AprobadoPorId { get; private set; }

        public Usuario? AprobadoPor { get; set; } // Navigation property to the related Usuario entity

        public DateTime? FechaAprobacion { get; private set; }

        // Los dos los fija Cerrar: quién cerró la orden (el jefe ejecutor) y cuándo
        public DateTime? FechaVerificacion { get; private set; }

        public int? UsuarioId_Verificador { get; private set; }

        public Usuario? Usuario_Verificador { get; set; } // Navigation property to the related Usuario entity

        public GestionMantenimiento TipoGestion { get; private set; }

        public EstadoOrden Estado { get; private set; } = EstadoOrden.Asignada;

        // Solo aplica a las órdenes de mantenimiento programado (TipoGestion = Programada); en las demás queda en NULL
        public ProgramaMantenimiento? Programa { get; private set; }

        public PrioridadOrden Prioridad { get; private set; } = PrioridadOrden.Normal;

        // El dinero, aparte del avance del trabajo: si el dictamen requiere compra o proveedor, la orden no pasa de
        // EnDiagnostico a EnProceso hasta que esté Autorizada
        public AutorizacionOrden Autorizacion { get; private set; } = AutorizacionOrden.NoRequiere;

        // Días que el técnico estima para la reparación (los fija el dictamen). El solicitante lo consulta en su panel
        public int? DiasEstimados { get; private set; }

        // Se llenan cuando Finanzas autoriza el gasto (partida de 5 dígitos y monto autorizado)
        public string? Partida { get; private set; }
        public decimal? MontoAutorizado { get; private set; }

        public Dictamen? Dictamen { get; set; }

        public CotizacionOrden? Cotizacion { get; set; }

        // Historial de decisiones sobre el gasto: solo se agregan, nunca se editan
        public ICollection<DecisionAutorizacion> Decisiones { get; set; } = new List<DecisionAutorizacion>();

        public ICollection<OrdenHerramienta> OrdenHerramientas { get; set; } = new List<OrdenHerramienta>();
        public ICollection<OrdenMaterial> OrdenMateriales { get; set; } = new List<OrdenMaterial>();

        // ---------- Asignación y diagnóstico ----------

        // Una interna sin técnico (PorAsignar) o con técnico y sin diagnóstico (Asignada): queda Asignada con ese técnico
        public void AsignarTecnico(int tecnicoId)
        {
            if (Ejecucion != TipoEjecucion.Interno)
                throw new InvalidOperationException($"La orden {Num_control} es externa y no lleva técnico.");
            if (Estado is not (EstadoOrden.PorAsignar or EstadoOrden.Asignada))
                throw new InvalidOperationException($"La orden {Num_control} ya no admite cambio de técnico ({Estado}).");

            TecnicoIdAsignado = tecnicoId;
            Estado = EstadoOrden.Asignada;
        }

        // Asignada -> EnDiagnostico: el técnico empieza a revisar el equipo
        public void IniciarDiagnostico()
        {
            if (Estado != EstadoOrden.Asignada)
                throw new InvalidOperationException($"El diagnóstico solo se inicia en una orden asignada ({Estado}).");

            Estado = EstadoOrden.EnDiagnostico;
        }

        // El dictamen decide el camino: con compra o proveedor, el gasto pasa a validación y la orden espera; sin compra,
        // el gasto no aplica y la orden entra a EnProceso. En los dos casos fija los días estimados
        public void RegistrarDictamen(bool requiereCompra, int diasEstimados)
        {
            if (Estado != EstadoOrden.EnDiagnostico)
                throw new InvalidOperationException($"El dictamen se emite durante el diagnóstico ({Estado}).");
            if (diasEstimados is < 1 or > Dictamen.MaximoDiasEstimados)
                throw new ArgumentOutOfRangeException(nameof(diasEstimados), $"Los días estimados van de 1 a {Dictamen.MaximoDiasEstimados}.");

            DiasEstimados = diasEstimados;
            if (requiereCompra)
            {
                Autorizacion = AutorizacionOrden.PorValidar;
            }
            else
            {
                Autorizacion = AutorizacionOrden.NoRequiere;
                Estado = EstadoOrden.EnProceso;
            }
        }

        // ---------- Ejecución ----------

        public void Pausar()
        {
            if (Estado != EstadoOrden.EnProceso)
                throw new InvalidOperationException($"Solo se puede pausar una orden en proceso ({Estado}).");

            Estado = EstadoOrden.EnPausa;
        }

        public void Reanudar()
        {
            if (Estado != EstadoOrden.EnPausa)
                throw new InvalidOperationException($"Solo se puede reanudar una orden en pausa ({Estado}).");

            Estado = EstadoOrden.EnProceso;
        }

        // EnProceso -> FinalizadaTecnico, con lo que se hizo. Con el gasto pendiente o rechazado no se ejecuta nada
        public void Finalizar(string trabajoRealizado)
        {
            if (string.IsNullOrWhiteSpace(trabajoRealizado) || trabajoRealizado.Length > MaximoTrabajoRealizado)
                throw new ArgumentException($"El trabajo realizado es requerido y no puede pasar de {MaximoTrabajoRealizado} caracteres.", nameof(trabajoRealizado));
            if (Estado != EstadoOrden.EnProceso)
                throw new InvalidOperationException($"Solo se puede finalizar una orden en proceso ({Estado}).");
            if (Autorizacion is not (AutorizacionOrden.NoRequiere or AutorizacionOrden.Autorizada))
                throw new InvalidOperationException($"La orden {Num_control} tiene el gasto pendiente de autorización o rechazado.");

            TrabajoRealizado = trabajoRealizado;
            Estado = EstadoOrden.FinalizadaTecnico;
        }

        // ---------- Autorización del gasto ----------

        // La autorización solo se mueve mientras la orden espera el gasto: la interna en diagnóstico, la externa recién asignada.
        // Sin esto, una orden ya cancelada o en marcha podría reabrirse y, al autorizarse, volver a EnProceso
        private void ExigirGastoEnTramite()
        {
            if (Estado is not (EstadoOrden.EnDiagnostico or EstadoOrden.Asignada))
                throw new InvalidOperationException($"La orden {Num_control} ya no está esperando autorización de gasto ({Estado}).");
        }

        // PorValidar -> PorVoBo -> PorPresupuesto: cada paso solo avanza al siguiente
        public void AvanzarAutorizacion(AutorizacionOrden desde, AutorizacionOrden hacia)
        {
            var valido = (desde, hacia) is (AutorizacionOrden.PorValidar, AutorizacionOrden.PorVoBo)
                or (AutorizacionOrden.PorVoBo, AutorizacionOrden.PorPresupuesto);
            if (!valido)
                throw new ArgumentException($"La autorización no pasa de {desde} a {hacia}.");
            ExigirGastoEnTramite();
            if (Autorizacion != desde)
                throw new InvalidOperationException($"La autorización de la orden {Num_control} no está en {desde} ({Autorizacion}).");

            Autorizacion = hacia;
        }

        // Finanzas: PorPresupuesto -> Autorizada con la partida (5 dígitos) y el monto; la orden entra a EnProceso
        public void Autorizar(string partida, decimal montoAutorizado)
        {
            if (partida is not { Length: 5 } || !partida.All(char.IsAsciiDigit))
                throw new ArgumentException("La partida debe tener exactamente 5 dígitos.", nameof(partida));
            if (montoAutorizado <= 0)
                throw new ArgumentOutOfRangeException(nameof(montoAutorizado), "El monto autorizado debe ser mayor a cero.");
            ExigirGastoEnTramite();
            if (Autorizacion != AutorizacionOrden.PorPresupuesto)
                throw new InvalidOperationException($"La autorización de la orden {Num_control} no está en presupuesto ({Autorizacion}).");

            Partida = partida;
            MontoAutorizado = montoAutorizado;
            Autorizacion = AutorizacionOrden.Autorizada;
            Estado = EstadoOrden.EnProceso;
        }

        // Cualquiera de los tres pasos puede rechazar
        public void RechazarAutorizacion()
        {
            ExigirGastoEnTramite();
            if (Autorizacion is not (AutorizacionOrden.PorValidar or AutorizacionOrden.PorVoBo or AutorizacionOrden.PorPresupuesto))
                throw new InvalidOperationException($"La autorización de la orden {Num_control} no está en un paso que se pueda rechazar ({Autorizacion}).");

            Autorizacion = AutorizacionOrden.Rechazada;
        }

        // Rechazada -> otra vez al principio: PorValidar si es interna, PorVoBo si es externa (nace ahí)
        public void ReabrirAutorizacion()
        {
            ExigirGastoEnTramite();
            if (Autorizacion != AutorizacionOrden.Rechazada)
                throw new InvalidOperationException($"La autorización de la orden {Num_control} no está rechazada ({Autorizacion}).");

            Autorizacion = Ejecucion == TipoEjecucion.Externo ? AutorizacionOrden.PorVoBo : AutorizacionOrden.PorValidar;
        }

        // Rechazada -> la orden se cancela; la autorización queda Rechazada
        public void CancelarPorRechazo()
        {
            ExigirGastoEnTramite();
            if (Autorizacion != AutorizacionOrden.Rechazada)
                throw new InvalidOperationException($"La autorización de la orden {Num_control} no está rechazada ({Autorizacion}).");

            Estado = EstadoOrden.Cancelada;
        }

        // ---------- Cancelación ----------

        // Una OT que no está Cerrada ni Cancelada se puede cancelar (RF-023); el servicio exige el motivo y que no haya préstamos abiertos
        public void Cancelar()
        {
            if (Estado is EstadoOrden.Cerrada or EstadoOrden.Cancelada)
                throw new InvalidOperationException($"La orden {Num_control} ya está {Estado} y no se puede cancelar.");

            Estado = EstadoOrden.Cancelada;
        }

        // ---------- Cierre ----------

        // FinalizadaTecnico -> Cerrada con quién firmó y cuándo
        public void Cerrar(int verificadorId, DateTime fecha)
        {
            if (Estado != EstadoOrden.FinalizadaTecnico)
                throw new InvalidOperationException($"Solo se puede cerrar una orden que el técnico ya finalizó ({Estado}).");

            Estado = EstadoOrden.Cerrada;
            FechaVerificacion = fecha;
            UsuarioId_Verificador = verificadorId;
        }

        // FinalizadaTecnico -> EnProceso: el jefe ejecutor rechaza el cierre y el técnico vuelve a trabajarla
        public void RechazarCierre()
        {
            if (Estado != EstadoOrden.FinalizadaTecnico)
                throw new InvalidOperationException($"Solo se puede rechazar el cierre de una orden que el técnico ya finalizó ({Estado}).");

            Estado = EstadoOrden.EnProceso;
        }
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
