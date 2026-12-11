using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Routing;
using SistemaSolicitudesCore.Entidades.Usuarios;
using SolicitudesApiWeb.Controllers;
using System.Reflection;

namespace SistemaSolicitudes.Tests.Controladores
{
    // Quién puede llamar a cada ruta. La clase y la acción se suman (hay que cumplir las dos), así que los roles efectivos son
    // los que están en todos los [Authorize]. Si se agrega, quita o cambia una acción hay que actualizar esta tabla a propósito
    public class PermisosDeControladoresTests
    {
        private const string Cualquiera = "*";          // exige sesión pero no un rol en particular
        private static readonly string[] SA = [Rol.SuperAdmin];

        private static string[] Roles(params string[] roles) => roles.OrderBy(r => r).ToArray();

        private static readonly string[] VenOrdenes = Roles(Rol.SuperAdmin, Rol.JefeEjecutor, Rol.JefeOficina, Rol.Tecnico, Rol.SubdirAdmin, Rol.Finanzas);
        // Todos piden servicios: cada quien crea, ve y cancela las suyas (qué ajenas ve lo decide SolicitudService)
        private static readonly string[] Todos = Roles(Rol.SuperAdmin, Rol.Tecnico, Rol.JefeEjecutor, Rol.Solicitante, Rol.JefeAreaSolicitante, Rol.JefeOficina, Rol.SubdirAdmin, Rol.Finanzas);
        private static readonly string[] VenSolicitudes = Todos;
        private static readonly string[] CreanSolicitudes = Todos;

        // null = sin autenticación
        private static readonly Dictionary<string, string[]?> Esperado = new()
        {
            ["Areas.Listar"] = SA,
            ["Areas.Crear"] = SA,
            ["Areas.Actualizar"] = SA,
            ["Areas.AsignarJefe"] = SA,

            ["Authenthi.Login"] = null,
            ["Recuperacion.Solicitar"] = null,
            ["Recuperacion.Restablecer"] = null,

            ["Bitacora.Purgar"] = SA,
            ["Bitacora.Consultar"] = SA,
            ["CatalogosAdmin.Listar"] = SA,
            ["CatalogosAdmin.Crear"] = SA,
            ["CatalogosAdmin.Actualizar"] = SA,
            ["CatalogosAdmin.Eliminar"] = SA,
            ["Busqueda.Buscar"] = SA,

            ["Catalogos.Areas"] = SA,
            ["Catalogos.Edificios"] = CreanSolicitudes,
            ["Catalogos.Lugares"] = CreanSolicitudes,
            ["Catalogos.TiposServicio"] = SA,
            ["Catalogos.Categorias"] = SA,
            ["Catalogos.Tecnicos"] = Roles(Rol.SuperAdmin, Rol.JefeEjecutor, Rol.JefeOficina),

            ["Usuarios.Listar"] = SA,
            ["Usuarios.Obtener"] = SA,
            ["Usuarios.Crear"] = SA,
            ["Usuarios.Actualizar"] = SA,
            ["Usuarios.Desactivar"] = SA,
            ["Usuarios.Reactivar"] = SA,
            ["Usuarios.RestablecerContrasena"] = SA,
            ["Cuenta.CambiarContrasena"] = Roles(Rol.SuperAdmin, Rol.Tecnico, Rol.JefeEjecutor, Rol.Solicitante, Rol.JefeAreaSolicitante, Rol.JefeOficina, Rol.SubdirAdmin, Rol.Finanzas),

            // Inventario: el administrador lo gestiona; el Encargado y el técnico lo consultan; el Encargado maneja los préstamos
            ["Herramientas.Listar"] = Roles(Rol.SuperAdmin, Rol.JefeEjecutor, Rol.Tecnico),
            ["Herramientas.Obtener"] = Roles(Rol.SuperAdmin, Rol.JefeEjecutor, Rol.Tecnico),
            ["Herramientas.Crear"] = SA,
            ["Herramientas.Actualizar"] = SA,
            ["Herramientas.AjustarPiezas"] = SA,
            ["Materiales.Listar"] = Roles(Rol.SuperAdmin, Rol.JefeEjecutor, Rol.Tecnico),
            ["Materiales.Obtener"] = Roles(Rol.SuperAdmin, Rol.JefeEjecutor, Rol.Tecnico),
            ["Materiales.Crear"] = SA,
            ["Materiales.Actualizar"] = SA,
            ["Materiales.RegistrarEntrada"] = SA,
            ["Compras.Registrar"] = Roles(Rol.SuperAdmin, Rol.JefeEjecutor),
            ["Compras.Listar"] = Roles(Rol.SuperAdmin, Rol.JefeEjecutor),
            ["Compras.Obtener"] = Roles(Rol.SuperAdmin, Rol.JefeEjecutor),
            ["Prestamos.Listar"] = Roles(Rol.SuperAdmin, Rol.JefeEjecutor, Rol.Tecnico),
            ["Prestamos.Pedir"] = Roles(Rol.SuperAdmin, Rol.JefeEjecutor, Rol.Tecnico),
            ["Prestamos.Entregar"] = Roles(Rol.SuperAdmin, Rol.JefeEjecutor),
            ["Prestamos.Rechazar"] = Roles(Rol.SuperAdmin, Rol.JefeEjecutor),
            ["Prestamos.Devolver"] = Roles(Rol.SuperAdmin, Rol.JefeEjecutor),
            ["Prestamos.ReportarPerdida"] = Roles(Rol.SuperAdmin, Rol.JefeEjecutor),
            ["Prestamos.Cobrar"] = Roles(Rol.SuperAdmin, Rol.JefeEjecutor),

            ["Reportes.Ordenes"] = Roles(Rol.SuperAdmin, Rol.JefeEjecutor),
            ["Reportes.Prestamos"] = Roles(Rol.SuperAdmin, Rol.JefeEjecutor),
            ["Reportes.Materiales"] = Roles(Rol.SuperAdmin, Rol.JefeEjecutor),

            ["Dashboard.Resumen"] = SA,
            ["Dashboard.SolicitudesRecientes"] = SA,

            ["Solicitudes.Listar"] = VenSolicitudes,
            ["Solicitudes.Resumen"] = VenSolicitudes,
            ["Solicitudes.Detalle"] = VenSolicitudes,
            ["Solicitudes.Crear"] = CreanSolicitudes,
            ["Solicitudes.Cancelar"] = CreanSolicitudes,
            ["Solicitudes.Aprobar"] = Roles(Rol.SuperAdmin, Rol.JefeAreaSolicitante),
            ["Solicitudes.Aceptar"] = Roles(Rol.SuperAdmin, Rol.JefeEjecutor),
            ["Solicitudes.Rechazar"] = Roles(Rol.SuperAdmin, Rol.JefeEjecutor, Rol.JefeAreaSolicitante),

            ["Ordenes.Listar"] = VenOrdenes,
            ["Ordenes.Detalle"] = VenOrdenes,
            ["Ordenes.CargaTecnicos"] = Roles(Rol.SuperAdmin, Rol.JefeEjecutor, Rol.JefeOficina),
            ["Ordenes.Materiales"] = VenOrdenes,
            ["Ordenes.ObtenerDictamen"] = VenOrdenes,
            ["Ordenes.FotoDelDictamen"] = VenOrdenes,
            ["Ordenes.ObtenerAutorizacion"] = VenOrdenes,
            ["Ordenes.Cotizacion"] = VenOrdenes,
            ["Ordenes.Pdf"] = VenOrdenes,
            ["Ordenes.Cancelar"] = Roles(Rol.SuperAdmin, Rol.JefeEjecutor),
            ["Ordenes.SolicitudesDisponibles"] = Roles(Rol.SuperAdmin, Rol.JefeEjecutor),
            ["Ordenes.Crear"] = Roles(Rol.SuperAdmin, Rol.JefeEjecutor),
            ["Ordenes.IniciarDiagnostico"] = Roles(Rol.Tecnico),
            ["Ordenes.EmitirDictamen"] = Roles(Rol.Tecnico),
            ["Ordenes.Pausar"] = Roles(Rol.SuperAdmin, Rol.JefeEjecutor, Rol.Tecnico),
            ["Ordenes.Reanudar"] = Roles(Rol.SuperAdmin, Rol.JefeEjecutor, Rol.Tecnico),
            ["Ordenes.Finalizar"] = Roles(Rol.SuperAdmin, Rol.JefeEjecutor, Rol.Tecnico),
            ["Ordenes.AsignarTecnico"] = Roles(Rol.SuperAdmin, Rol.JefeEjecutor, Rol.JefeOficina),
            ["Ordenes.ValidarAutorizacion"] = Roles(Rol.SuperAdmin, Rol.JefeEjecutor),
            ["Ordenes.DarVistoBueno"] = Roles(Rol.SuperAdmin, Rol.SubdirAdmin),
            ["Ordenes.Autorizar"] = Roles(Rol.SuperAdmin, Rol.Finanzas),
            ["Ordenes.RechazarAutorizacion"] = Roles(Rol.SuperAdmin, Rol.JefeEjecutor, Rol.SubdirAdmin, Rol.Finanzas),
            ["Ordenes.ReabrirAutorizacion"] = Roles(Rol.SuperAdmin, Rol.JefeEjecutor),
            ["Ordenes.CancelarPorRechazo"] = Roles(Rol.SuperAdmin, Rol.JefeEjecutor),

            // El cierre lo hace el jefe ejecutor (el Encargado); el solicitante no cierra. El servicio vuelve a revisar rol y cuenta en la base
            ["Cierre.Cerrar"] = Roles(Rol.SuperAdmin, Rol.JefeEjecutor),
            ["Cierre.Rechazar"] = Roles(Rol.SuperAdmin, Rol.JefeEjecutor),
        };

        private static IEnumerable<MethodInfo> Acciones() =>
            typeof(OrdenesController).Assembly.GetTypes()
                .Where(t => typeof(ControllerBase).IsAssignableFrom(t) && !t.IsAbstract)
                .SelectMany(t => t.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
                .Where(m => m.GetCustomAttributes<HttpMethodAttribute>().Any());

        private static string Nombre(MethodInfo accion) => $"{accion.DeclaringType!.Name.Replace("Controller", "")}.{accion.Name}";

        // Los roles que cumplen todos los [Authorize] de la clase y de la acción; null si cualquiera puede llamarla
        private static string[]? RolesEfectivos(MethodInfo accion)
        {
            if (accion.GetCustomAttributes<AllowAnonymousAttribute>(true).Any() || accion.DeclaringType!.GetCustomAttributes<AllowAnonymousAttribute>(true).Any())
                return null;

            var atributos = accion.DeclaringType!.GetCustomAttributes<AuthorizeAttribute>(true).Concat(accion.GetCustomAttributes<AuthorizeAttribute>(true)).ToList();
            if (atributos.Count == 0) return null;

            HashSet<string>? permitidos = null;
            foreach (var atributo in atributos.Where(a => !string.IsNullOrWhiteSpace(a.Roles)))
            {
                var roles = atributo.Roles!.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).ToHashSet();
                permitidos = permitidos is null ? roles : permitidos.Intersect(roles).ToHashSet();
            }
            return permitidos is null ? [Cualquiera] : permitidos.OrderBy(r => r).ToArray();
        }

        public static IEnumerable<object[]> Filas() => Esperado.Keys.Select(k => new object[] { k });

        [Theory]
        [MemberData(nameof(Filas))]
        public void CadaRutaLaPuedenLlamarSoloLosRolesEsperados(string accion)
        {
            var metodo = Acciones().SingleOrDefault(a => Nombre(a) == accion);

            Assert.NotNull(metodo);
            Assert.Equal(Esperado[accion], RolesEfectivos(metodo!));
        }

        [Fact]
        public void LaTablaCubreTodasLasAccionesDeLaApiYNingunaDeMas()
        {
            var reales = Acciones().Select(Nombre).OrderBy(n => n).ToArray();
            var tabla = Esperado.Keys.OrderBy(n => n).ToArray();

            Assert.Equal(tabla, reales);
        }

        [Fact]
        public void SoloElLoginSePuedeLlamarSinSesion()
        {
            var abiertas = Acciones().Where(a => RolesEfectivos(a) is null).Select(Nombre).ToArray();

            Assert.Equal(["Authenthi.Login", "Recuperacion.Restablecer", "Recuperacion.Solicitar"], abiertas.OrderBy(n => n));
        }

        [Fact]
        public void TodoControladorQueNoSeaElDeLoginExigeUnRolEnLaClase()
        {
            var controladores = typeof(OrdenesController).Assembly.GetTypes()
                .Where(t => typeof(ControllerBase).IsAssignableFrom(t) && !t.IsAbstract && t != typeof(AuthenthiController) && t != typeof(RecuperacionController));

            foreach (var controlador in controladores)
                Assert.Contains(controlador.GetCustomAttributes<AuthorizeAttribute>(true), a => !string.IsNullOrWhiteSpace(a.Roles));
        }

        [Fact]
        public void NingunaRutaQuedaAbiertaACualquierUsuarioConSesion()
        {
            Assert.DoesNotContain(Acciones().Where(a => RolesEfectivos(a) is not null), a => RolesEfectivos(a)!.Contains(Cualquiera));
        }

        [Fact]
        public void SuperAdminPuedeTodoSalvoLoQueEsExclusivoDelTecnico()
        {
            var sinSuperAdmin = Acciones().Where(a => RolesEfectivos(a) is { } r && !r.Contains(Rol.SuperAdmin)).Select(Nombre).OrderBy(n => n).ToArray();

            Assert.Equal(["Ordenes.EmitirDictamen", "Ordenes.IniciarDiagnostico"], sinSuperAdmin);
        }

        [Fact]
        public void ElSolicitanteYElJefeDeAreaNoTocanNingunaRutaDeOrdenes()
        {
            var rutas = Acciones().Where(a => a.DeclaringType == typeof(OrdenesController));

            Assert.All(rutas, a =>
            {
                Assert.DoesNotContain(Rol.Solicitante, RolesEfectivos(a)!);
                Assert.DoesNotContain(Rol.JefeAreaSolicitante, RolesEfectivos(a)!);
            });
        }

        [Fact]
        public void ElSubdirectorYFinanzasSoloEntranAAutorizacionALoQueNecesitanParaDecidirYASusSolicitudes()
        {
            // Cambiar la propia contraseña es de todos los roles y no cuenta como acceso a órdenes
            string[] Rutas(string rol) => Acciones().Where(a => RolesEfectivos(a) is { } r && r.Contains(rol) && a.DeclaringType != typeof(CuentaController)).Select(Nombre).OrderBy(n => n).ToArray();

            var consultas = new[] { "Ordenes.Listar", "Ordenes.Detalle", "Ordenes.Materiales", "Ordenes.ObtenerDictamen", "Ordenes.FotoDelDictamen",
                "Ordenes.ObtenerAutorizacion", "Ordenes.Cotizacion", "Ordenes.Pdf" };
            // Todos piden servicios: crean, ven y cancelan las suyas (SolicitudService les muestra solo las propias)
            string[] susSolicitudes = ["Solicitudes.Listar", "Solicitudes.Resumen", "Solicitudes.Detalle", "Solicitudes.Crear", "Solicitudes.Cancelar",
                "Catalogos.Edificios", "Catalogos.Lugares"];

            Assert.Equal(consultas.Concat(susSolicitudes).Concat(["Ordenes.DarVistoBueno", "Ordenes.RechazarAutorizacion"]).OrderBy(n => n).ToArray(), Rutas(Rol.SubdirAdmin));
            Assert.Equal(consultas.Concat(susSolicitudes).Concat(["Ordenes.Autorizar", "Ordenes.RechazarAutorizacion"]).OrderBy(n => n).ToArray(), Rutas(Rol.Finanzas));
        }
    }
}
