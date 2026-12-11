using SistemaSolicitudesWeb.Constantes;

namespace SistemaSolicitudesWeb.Services.Menu
{
    // Icono es la clase de Bootstrap Icons (bi-...)
    public sealed record OpcionMenu(string Texto, string Icono, string Controlador, string Accion);

    public sealed record MenuRol(IReadOnlyList<OpcionMenu> Opciones, bool Buscador);

    // Menú lateral de cada rol. "Cerrar sesión" no va aquí: el layout lo dibuja como formulario POST.
    // Una opción solo se declara cuando su acción existe; las de cada rol llegan con su pantalla.
    public static class MenuPorRol
    {
        private static readonly OpcionMenu CambiarContrasena =
            new("Cambiar contraseña", "bi-key-fill", "Cuenta", "CambiarContraseña");

        private static readonly OpcionMenu[] OpcionesSuperAdmin =
        {
            new("Inicio", "bi-house-door-fill", "Admin", "DashBoardPrincipal"),
            new("Solicitudes", "bi-file-text-fill", "Admin", "Solicitudes"),
            new("Órdenes de Trabajo", "bi-receipt-cutoff", "Admin", "Ordenes"),
            new("Usuarios", "bi-people-fill", "Admin", "Usuarios"),
            new("Catálogos", "bi-tags-fill", "Admin", "Catalogos"),
            new("Áreas y jefes", "bi-diagram-3-fill", "Admin", "Areas"),
            new("Inventario", "bi-box-seam-fill", "Admin", "Inventario"),
            new("Compras recibidas", "bi-truck", "Admin", "Compras"),
            new("Reportes", "bi-file-earmark-bar-graph-fill", "Admin", "Reportes"),
            new("Bitácora", "bi-journal-text", "Admin", "Bitacora")
        };

        private static readonly OpcionMenu[] OpcionesSolicitante =
        {
            new("Mis solicitudes", "bi-card-list", "Solicitante", "MisSolicitudes"),
            new("Nueva solicitud", "bi-plus-circle", "Solicitante", "NuevaSolicitud")
        };

        private static readonly OpcionMenu[] OpcionesJefeArea =
        {
            new("Por aprobar", "bi-inbox", "JefeArea", "PorAprobar"),
            new("Historial", "bi-clock-history", "JefeArea", "Historial"),
            new("Nueva solicitud", "bi-plus-circle", "JefeArea", "NuevaSolicitud")
        };

        private static readonly OpcionMenu[] OpcionesJefeOficina =
        {
            new("Asignar técnico", "bi-person-check", "JefeOficina", "AsignarTecnico"),
            new("Mi equipo", "bi-people", "JefeOficina", "MiEquipo"),
            new("Terminadas", "bi-check2-circle", "JefeOficina", "Terminadas")
        };

        private static readonly OpcionMenu[] OpcionesSubdirector =
        {
            new("Por dar visto bueno", "bi-inbox", "Subdirector", "PorVistoBueno"),
            new("Historial", "bi-clock-history", "Subdirector", "Historial")
        };

        private static readonly OpcionMenu[] OpcionesFinanzas =
        {
            new("Por autorizar", "bi-cash-coin", "Finanzas", "PorAutorizar"),
            new("Historial", "bi-clock-history", "Finanzas", "Historial")
        };

        // El jefe ejecutor (Encargado). Las tres últimas son pantallas de otros roles que la API también le permite
        private static readonly OpcionMenu[] OpcionesJefeEjecutor =
        {
            new("Por aceptar", "bi-inbox", "Encargado", "PorAceptar"),
            new("Autorizaciones", "bi-clipboard-check", "Encargado", "Autorizaciones"),
            new("Por cerrar", "bi-flag", "Encargado", "PorCerrar"),
            new("Préstamos", "bi-tools", "Encargado", "Prestamos"),
            new("Asignar técnico", "bi-person-gear", "Encargado", "AsignarTecnico"),
            new("Compras recibidas", "bi-truck", "Encargado", "Compras"),
            new("Reportes", "bi-file-earmark-bar-graph-fill", "Encargado", "Reportes")
        };

        private static readonly OpcionMenu[] OpcionesTecnico =
        {
            new("Mis órdenes", "bi-wrench-adjustable", "Tecnico", "MisOrdenes"),
            new("Mis herramientas", "bi-tools", "Tecnico", "MisHerramientas"),
            new("Terminadas", "bi-check2-circle", "Tecnico", "Terminadas")
        };

        public static MenuRol Para(string rol, bool debeCambiarContrasena)
        {
            // Con contraseña temporal el middleware rechaza todo lo demás: no se ofrecen enlaces que no pueden usarse
            if (debeCambiarContrasena)
                return new MenuRol(new[] { CambiarContrasena }, Buscador: false);

            return rol switch
            {
                Roles.SuperAdmin => new MenuRol(OpcionesSuperAdmin.Append(CambiarContrasena).ToArray(), Buscador: true),
                Roles.Solicitante => new MenuRol(OpcionesSolicitante.Append(CambiarContrasena).ToArray(), Buscador: false),
                Roles.JefeAreaSolicitante => new MenuRol(OpcionesJefeArea.Append(CambiarContrasena).ToArray(), Buscador: false),
                Roles.JefeOficina => new MenuRol(OpcionesJefeOficina.Append(CambiarContrasena).ToArray(), Buscador: false),
                Roles.Tecnico => new MenuRol(OpcionesTecnico.Append(CambiarContrasena).ToArray(), Buscador: false),
                Roles.SubdirAdmin => new MenuRol(OpcionesSubdirector.Append(CambiarContrasena).ToArray(), Buscador: false),
                Roles.Finanzas => new MenuRol(OpcionesFinanzas.Append(CambiarContrasena).ToArray(), Buscador: false),
                Roles.JefeEjecutor => new MenuRol(OpcionesJefeEjecutor.Append(CambiarContrasena).ToArray(), Buscador: false),
                _ => new MenuRol(new[] { CambiarContrasena }, Buscador: false)
            };
        }
    }
}
