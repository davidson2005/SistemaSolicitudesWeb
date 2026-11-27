using System;
using System.Collections.Generic;
using System.Text;

namespace SistemaSolicitudesCore.Entidades.Usuarios
{
    public class Rol
    {
        // Valores de RolNombre. Son también el claim de rol del JWT, así que se usan en [Authorize]
        public const string SuperAdmin = "SUPER_ADMIN";
        public const string Tecnico = "TECNICO";
        public const string JefeEjecutor = "JEFE_EJECUTOR";
        public const string Solicitante = "SOLICITANTE";
        public const string JefeAreaSolicitante = "JEFE_AREA_SOLICITANTE";
        public const string JefeOficina = "JEFE_OFICINA";
        public const string SubdirAdmin = "SUBDIR_ADMIN";
        public const string Finanzas = "FINANZAS";

        // Cualquier usuario con sesión: lo que es de cada quien (cambiar su propia contraseña)
        public const string Todos = SuperAdmin + "," + Tecnico + "," + JefeEjecutor + "," + Solicitante + "," + JefeAreaSolicitante + "," + JefeOficina + "," + SubdirAdmin + "," + Finanzas;

        // Grupos para [Authorize(Roles = ...)]. Qué ve cada uno lo decide el servicio con IUsuarioActual
        public const string VenSolicitudes = SuperAdmin + "," + JefeEjecutor + "," + Solicitante + "," + Tecnico + "," + JefeAreaSolicitante;
        public const string CreanSolicitudes = SuperAdmin + "," + Solicitante + "," + Tecnico + "," + JefeAreaSolicitante;
        public const string ResuelvenSolicitudes = SuperAdmin + "," + JefeEjecutor;                 // aceptar
        public const string ApruebanSolicitudes = SuperAdmin + "," + JefeAreaSolicitante;           // aprobar
        // SubdirAdmin y Finanzas ven solo las órdenes de su paso de autorización (lo decide OrdenesVisibles)
        public const string VenOrdenes = SuperAdmin + "," + JefeEjecutor + "," + JefeOficina + "," + Tecnico + "," + SubdirAdmin + "," + Finanzas;
        // Autorización del gasto (camino B y órdenes externas)
        public const string ValidanAutorizacion = SuperAdmin + "," + JefeEjecutor;
        public const string DanVistoBueno = SuperAdmin + "," + SubdirAdmin;
        public const string AutorizanGasto = SuperAdmin + "," + Finanzas;
        public const string RechazanAutorizacion = SuperAdmin + "," + JefeEjecutor + "," + SubdirAdmin + "," + Finanzas;
        public const string ResuelvenRechazo = SuperAdmin + "," + JefeEjecutor;   // reabrir o cancelar una autorización rechazada
        // Pausar, reanudar y finalizar: el técnico en las órdenes internas; el jefe ejecutor en las externas (el servicio decide cuál)
        public const string EjecutanOrden = SuperAdmin + "," + JefeEjecutor + "," + Tecnico;
        // Cierre de la orden (David, 2026-11-26): lo hace el jefe ejecutor (el Encargado); el solicitante no cierra
        public const string CierranOrden = SuperAdmin + "," + JefeEjecutor;
        // Cancelar una orden que todavía no está cerrada (RF-023)
        public const string CancelanOrden = SuperAdmin + "," + JefeEjecutor;
        public const string AsignanTecnico =SuperAdmin + "," + JefeEjecutor + "," + JefeOficina;
        public const string RechazanSolicitudes = SuperAdmin + "," + JefeEjecutor + "," + JefeAreaSolicitante;

        public int Id { get; set; }
        public string RolNombre { get; set; } = string.Empty;

        public ICollection<Usuario>? Usuarios { get; set; } = new List<Usuario>();
    }
}
