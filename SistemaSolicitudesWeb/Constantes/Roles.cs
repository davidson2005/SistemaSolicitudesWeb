namespace SistemaSolicitudesWeb.Constantes
{
    // Nombres de rol tal como los manda la API (Rol.RolNombre en la base).
    // Se usan en el claim de la cookie, en [Authorize] y en los valores del formulario de login
    public static class Roles
    {
        public const string SuperAdmin = "SUPER_ADMIN";
        public const string Tecnico = "TECNICO";
        public const string JefeEjecutor = "JEFE_EJECUTOR";
        public const string Solicitante = "SOLICITANTE";
        public const string JefeAreaSolicitante = "JEFE_AREA_SOLICITANTE";
        public const string JefeOficina = "JEFE_OFICINA";
        public const string SubdirAdmin = "SUBDIR_ADMIN";
        public const string Finanzas = "FINANZAS";

        private static readonly string[] Todos =
        {
            SuperAdmin, Tecnico, JefeEjecutor, Solicitante, JefeAreaSolicitante, JefeOficina, SubdirAdmin, Finanzas
        };

        // Única fuente de los roles con pantalla y de a dónde entra cada uno tras el login. Para habilitar un rol,
        // crea su controlador y agrégalo aquí. Los demás se rechazan en LoginService antes de firmar la cookie
        // (desde el 2026-12-11 los 8 roles tienen pantalla: FINANZAS y JEFE_EJECUTOR, con pantallas sin conectar)
        public static readonly IReadOnlyDictionary<string, (string Accion, string Controlador)> Destinos =
            new Dictionary<string, (string, string)>
            {
                [SuperAdmin] = ("DashBoardPrincipal", "Admin"),
                [Solicitante] = ("MisSolicitudes", "Solicitante"),
                [JefeAreaSolicitante] = ("PorAprobar", "JefeArea"),
                [JefeOficina] = ("AsignarTecnico", "JefeOficina"),
                [Tecnico] = ("MisOrdenes", "Tecnico"),
                [SubdirAdmin] = ("PorVistoBueno", "Subdirector"),
                [Finanzas] = ("PorAutorizar", "Finanzas"),
                [JefeEjecutor] = ("PorAceptar", "Encargado")
            };

        public static bool TienePantalla(string rol) => Destinos.ContainsKey(rol);

        // Texto para mostrar en pantalla; un rol desconocido se devuelve tal cual
        public static string NombreLegible(string rol) => rol switch
        {
            SuperAdmin => "Super administrador",
            Tecnico => "Técnico",
            JefeEjecutor => "Jefe ejecutor",
            Solicitante => "Solicitante",
            JefeAreaSolicitante => "Jefe de área",
            JefeOficina => "Jefe de oficina",
            SubdirAdmin => "Subdirector administrativo",
            Finanzas => "Finanzas",
            _ => rol
        };

        // Devuelve el nombre oficial del rol sin importar mayúsculas ni espacios, o vacío si no se reconoce
        public static string Normalizar(string? rol)
        {
            var limpio = rol?.Trim();
            return Todos.FirstOrDefault(r => string.Equals(r, limpio, StringComparison.OrdinalIgnoreCase)) ?? string.Empty;
        }
    }
}
