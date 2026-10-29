namespace SistemaSolicitudesWeb.Constantes
{
    // Nombres de rol tal como los manda la API (Rol.RolNombre en la base).
    // Se usan en el claim de la cookie, en [Authorize] y en los valores del formulario de login
    public static class Roles
    {
        public const string Administrador = "Administrador";
        public const string Tecnico = "Tecnico";
        public const string Encargado = "Encargado";
        public const string Solicitante = "Solicitante";

        private static readonly string[] Todos = { Administrador, Tecnico, Encargado, Solicitante };

        // Devuelve el nombre oficial del rol sin importar mayúsculas ni espacios, o vacío si no se reconoce
        public static string Normalizar(string? rol)
        {
            var limpio = rol?.Trim();
            return Todos.FirstOrDefault(r => string.Equals(r, limpio, StringComparison.OrdinalIgnoreCase)) ?? string.Empty;
        }
    }
}
