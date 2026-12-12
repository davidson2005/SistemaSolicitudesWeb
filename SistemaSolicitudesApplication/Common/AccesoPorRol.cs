using SistemaSolicitudesApplication.Common.Interfaces;

namespace SistemaSolicitudesApplication.Common
{
    // La revisión que abre toda acción con consecuencias: hay sesión con Id, el rol del token está entre los permitidos y la cuenta
    // sigue activa con ese rol en la base (el token dura horas)
    public static class AccesoPorRol
    {
        public const string MensajeSesionAnterior = "Tu sesión es anterior a este cambio. Vuelve a iniciar sesión.";

        // rolesPermitidos usa el formato de los grupos de Rol ("A,B,C"). Devuelve el error, o null con el Id del usuario
        public static async Task<(ResultadoServicio? Error, int UsuarioId)> ComprobarAsync(
            IAplicacionDbContext contexto, IUsuarioActual usuario, string rolesPermitidos, string mensajeProhibido)
        {
            if (usuario.Id is not { } usuarioId)
                return (ResultadoServicio.NoAutorizado(MensajeSesionAnterior), 0);
            if (usuario.Rol is null || !rolesPermitidos.Split(',').Contains(usuario.Rol))
                return (ResultadoServicio.Prohibido(mensajeProhibido), 0);
            if (!await CuentaVigente.EsVigenteAsync(contexto, usuarioId, usuario.Rol))
                return (ResultadoServicio.NoAutorizado("Tu cuenta cambió o ya no está activa. Vuelve a iniciar sesión."), 0);
            return (null, usuarioId);
        }
    }
}
