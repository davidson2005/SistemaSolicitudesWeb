using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SistemaSolicitudesWeb.Constantes;
using SistemaSolicitudesWeb.Controllers;
using SistemaSolicitudesWeb.Controllers.Admin;
using SistemaSolicitudesWeb.Controllers.JefeArea;
using SistemaSolicitudesWeb.Controllers.JefeOficina;
using SistemaSolicitudesWeb.Controllers.Tecnico;
using SistemaSolicitudesWeb.Controllers.Solicitante;
using SistemaSolicitudesWeb.Controllers.Encargado;
using SistemaSolicitudesWeb.Controllers.Finanzas;
using SistemaSolicitudesWeb.Controllers.Subdirector;
using SistemaSolicitudesWeb.Services.Menu;

namespace SistemaSolicitudes.Tests.Web
{
    public class MenuPorRolTests
    {
        private static readonly string[] TodosLosRoles =
        {
            Roles.SuperAdmin, Roles.Tecnico, Roles.JefeEjecutor, Roles.Solicitante,
            Roles.JefeAreaSolicitante, Roles.JefeOficina, Roles.SubdirAdmin, Roles.Finanzas
        };

        [Fact]
        public void TodosLosRolesPuedenCambiarSuContrasena()
        {
            foreach (var rol in TodosLosRoles)
                Assert.Contains(MenuPorRol.Para(rol, false).Opciones, o => o.Controlador == "Cuenta" && o.Accion == "CambiarContraseña");
        }

        [Fact]
        public void SuperAdminVeInicioSolicitudesOrdenesYBuscador()
        {
            var menu = MenuPorRol.Para(Roles.SuperAdmin, false);

            Assert.True(menu.Buscador);
            Assert.Equal(new[] { "Inicio", "Solicitudes", "Órdenes de Trabajo", "Usuarios", "Catálogos", "Áreas y jefes", "Inventario", "Compras recibidas", "Reportes", "Bitácora", "Cambiar contraseña" }, menu.Opciones.Select(o => o.Texto));
        }

        [Fact]
        public void SolicitanteVeMisSolicitudesYCambiarContrasenaSinBuscador()
        {
            var menu = MenuPorRol.Para(Roles.Solicitante, false);

            Assert.False(menu.Buscador);
            Assert.Equal(new[] { "Mis solicitudes", "Nueva solicitud", "Cambiar contraseña" }, menu.Opciones.Select(o => o.Texto));
            Assert.Equal(("Solicitante", "MisSolicitudes"), (menu.Opciones[0].Controlador, menu.Opciones[0].Accion));
            Assert.Equal(("Solicitante", "NuevaSolicitud"), (menu.Opciones[1].Controlador, menu.Opciones[1].Accion));
        }

        [Fact]
        public void ElSolicitanteTienePantallaYSuControladorExigeSoloEseRol()
        {
            Assert.True(Roles.TienePantalla(Roles.Solicitante));
            Assert.Equal(("MisSolicitudes", "Solicitante"), Roles.Destinos[Roles.Solicitante]);

            var controlador = typeof(SolicitanteController);
            Assert.True(typeof(ControladorPantalla).IsAssignableFrom(controlador));
            // El valor por defecto es el cerrado: una acción nueva sin [Authorize] propio no queda abierta a otro rol
            var autorizacion = Assert.Single(controlador.GetCustomAttributes(typeof(AuthorizeAttribute), true).Cast<AuthorizeAttribute>());
            Assert.Equal(Roles.Solicitante, autorizacion.Roles);
            Assert.All(controlador.GetMethods().Where(m => m.DeclaringType == controlador),
                m => Assert.Empty(m.GetCustomAttributes(typeof(AuthorizeAttribute), true)));
        }

        [Fact]
        public void ElJefeDeAreaVePorAprobarHistorialNuevaSolicitudYCambiarContrasenaSinBuscador()
        {
            var menu = MenuPorRol.Para(Roles.JefeAreaSolicitante, false);

            Assert.False(menu.Buscador);
            Assert.Equal(new[] { "Por aprobar", "Historial", "Mis solicitudes", "Nueva solicitud", "Cambiar contraseña" }, menu.Opciones.Select(o => o.Texto));
            Assert.Equal(("JefeArea", "PorAprobar"), (menu.Opciones[0].Controlador, menu.Opciones[0].Accion));
            Assert.Equal(("JefeArea", "Historial"), (menu.Opciones[1].Controlador, menu.Opciones[1].Accion));
            Assert.Equal(("JefeArea", "MisSolicitudes"), (menu.Opciones[2].Controlador, menu.Opciones[2].Accion));
            Assert.Equal(("JefeArea", "NuevaSolicitud"), (menu.Opciones[3].Controlador, menu.Opciones[3].Accion));
        }

        [Fact]
        public void ElJefeDeAreaTienePantallaYSuControladorExigeSoloEseRol()
        {
            Assert.True(Roles.TienePantalla(Roles.JefeAreaSolicitante));
            Assert.Equal(("PorAprobar", "JefeArea"), Roles.Destinos[Roles.JefeAreaSolicitante]);

            var controlador = typeof(JefeAreaController);
            Assert.True(typeof(ControladorPantalla).IsAssignableFrom(controlador));
            var autorizacion = Assert.Single(controlador.GetCustomAttributes(typeof(AuthorizeAttribute), true).Cast<AuthorizeAttribute>());
            Assert.Equal(Roles.JefeAreaSolicitante, autorizacion.Roles);
        }

        [Fact]
        public void ElJefeDeOficinaVeAsignarMiEquipoTerminadasYCambiarContrasenaSinBuscador()
        {
            var menu = MenuPorRol.Para(Roles.JefeOficina, false);

            Assert.False(menu.Buscador);
            Assert.Equal(new[] { "Asignar técnico", "Mi equipo", "Terminadas", "Mis solicitudes", "Nueva solicitud", "Cambiar contraseña" }, menu.Opciones.Select(o => o.Texto));
            Assert.Equal(("JefeOficina", "AsignarTecnico"), (menu.Opciones[0].Controlador, menu.Opciones[0].Accion));
            Assert.Equal(("JefeOficina", "MiEquipo"), (menu.Opciones[1].Controlador, menu.Opciones[1].Accion));
            Assert.Equal(("JefeOficina", "Terminadas"), (menu.Opciones[2].Controlador, menu.Opciones[2].Accion));
        }

        [Fact]
        public void ElJefeDeOficinaTienePantallaYSuControladorExigeSoloEseRol()
        {
            Assert.True(Roles.TienePantalla(Roles.JefeOficina));
            Assert.Equal(("AsignarTecnico", "JefeOficina"), Roles.Destinos[Roles.JefeOficina]);

            var controlador = typeof(JefeOficinaController);
            Assert.True(typeof(ControladorPantalla).IsAssignableFrom(controlador));
            // El valor por defecto es el cerrado: una acción nueva sin [Authorize] propio no queda abierta a otro rol
            var autorizacion = Assert.Single(controlador.GetCustomAttributes(typeof(AuthorizeAttribute), true).Cast<AuthorizeAttribute>());
            Assert.Equal(Roles.JefeOficina, autorizacion.Roles);
            Assert.All(controlador.GetMethods().Where(m => m.DeclaringType == controlador),
                m => Assert.Empty(m.GetCustomAttributes(typeof(AuthorizeAttribute), true)));
        }

        [Fact]
        public void ElTecnicoVeSusPantallasYCambiarContrasenaSinBuscador()
        {
            var menu = MenuPorRol.Para(Roles.Tecnico, false);

            Assert.False(menu.Buscador);
            Assert.Equal(new[] { "Mis órdenes", "Mis herramientas", "Terminadas", "Mis solicitudes", "Nueva solicitud", "Cambiar contraseña" }, menu.Opciones.Select(o => o.Texto));
            Assert.Equal(("Tecnico", "MisOrdenes"), (menu.Opciones[0].Controlador, menu.Opciones[0].Accion));
            Assert.Equal(("Tecnico", "MisHerramientas"), (menu.Opciones[1].Controlador, menu.Opciones[1].Accion));
            Assert.Equal(("Tecnico", "Terminadas"), (menu.Opciones[2].Controlador, menu.Opciones[2].Accion));
        }

        [Fact]
        public void ElTecnicoTienePantallaYSuControladorExigeSoloEseRol()
        {
            Assert.True(Roles.TienePantalla(Roles.Tecnico));
            Assert.Equal(("MisOrdenes", "Tecnico"), Roles.Destinos[Roles.Tecnico]);

            var controlador = typeof(TecnicoController);
            Assert.True(typeof(ControladorPantalla).IsAssignableFrom(controlador));
            // El valor por defecto es el cerrado: una acción nueva sin [Authorize] propio no queda abierta a otro rol
            var autorizacion = Assert.Single(controlador.GetCustomAttributes(typeof(AuthorizeAttribute), true).Cast<AuthorizeAttribute>());
            Assert.Equal(Roles.Tecnico, autorizacion.Roles);
            Assert.All(controlador.GetMethods().Where(m => m.DeclaringType == controlador),
                m => Assert.Empty(m.GetCustomAttributes(typeof(AuthorizeAttribute), true)));
        }

        [Fact]
        public void ElSubdirectorVeSusPantallasYCambiarContrasenaSinBuscador()
        {
            var menu = MenuPorRol.Para(Roles.SubdirAdmin, false);

            Assert.False(menu.Buscador);
            Assert.Equal(new[] { "Por dar visto bueno", "Historial", "Mis solicitudes", "Nueva solicitud", "Cambiar contraseña" }, menu.Opciones.Select(o => o.Texto));
            Assert.Equal(("Subdirector", "PorVistoBueno"), (menu.Opciones[0].Controlador, menu.Opciones[0].Accion));
            Assert.Equal(("Subdirector", "Historial"), (menu.Opciones[1].Controlador, menu.Opciones[1].Accion));
        }

        [Fact]
        public void ElSubdirectorTienePantallaYSuControladorExigeSoloEseRol()
        {
            Assert.True(Roles.TienePantalla(Roles.SubdirAdmin));
            Assert.Equal(("PorVistoBueno", "Subdirector"), Roles.Destinos[Roles.SubdirAdmin]);

            var controlador = typeof(SubdirectorController);
            Assert.True(typeof(ControladorPantalla).IsAssignableFrom(controlador));
            // El valor por defecto es el cerrado: una acción nueva sin [Authorize] propio no queda abierta a otro rol
            var autorizacion = Assert.Single(controlador.GetCustomAttributes(typeof(AuthorizeAttribute), true).Cast<AuthorizeAttribute>());
            Assert.Equal(Roles.SubdirAdmin, autorizacion.Roles);
            Assert.All(controlador.GetMethods().Where(m => m.DeclaringType == controlador),
                m => Assert.Empty(m.GetCustomAttributes(typeof(AuthorizeAttribute), true)));
        }

        [Fact]
        public void FinanzasVeSusPantallasYCambiarContrasenaSinBuscador()
        {
            var menu = MenuPorRol.Para(Roles.Finanzas, false);

            Assert.False(menu.Buscador);
            Assert.Equal(new[] { "Por autorizar", "Historial", "Mis solicitudes", "Nueva solicitud", "Cambiar contraseña" }, menu.Opciones.Select(o => o.Texto));
            Assert.Equal(("Finanzas", "PorAutorizar"), (menu.Opciones[0].Controlador, menu.Opciones[0].Accion));
            Assert.Equal(("Finanzas", "Historial"), (menu.Opciones[1].Controlador, menu.Opciones[1].Accion));
        }

        [Fact]
        public void FinanzasTienePantallaYSuControladorExigeSoloEseRol()
        {
            Assert.True(Roles.TienePantalla(Roles.Finanzas));
            Assert.Equal(("PorAutorizar", "Finanzas"), Roles.Destinos[Roles.Finanzas]);

            var controlador = typeof(FinanzasController);
            Assert.True(typeof(ControladorPantalla).IsAssignableFrom(controlador));
            var autorizacion = Assert.Single(controlador.GetCustomAttributes(typeof(AuthorizeAttribute), true).Cast<AuthorizeAttribute>());
            Assert.Equal(Roles.Finanzas, autorizacion.Roles);
            Assert.All(controlador.GetMethods().Where(m => m.DeclaringType == controlador),
                m => Assert.Empty(m.GetCustomAttributes(typeof(AuthorizeAttribute), true)));
        }

        [Fact]
        public void ElJefeEjecutorVeSusPantallasYLasCompartidasSinBuscador()
        {
            var menu = MenuPorRol.Para(Roles.JefeEjecutor, false);

            Assert.False(menu.Buscador);
            Assert.Equal(new[] { "Por aceptar", "Autorizaciones", "Por cerrar", "Préstamos", "Asignar técnico", "Compras recibidas", "Reportes", "Mis solicitudes", "Nueva solicitud", "Cambiar contraseña" },
                menu.Opciones.Select(o => o.Texto));
            Assert.All(menu.Opciones.Take(9), o => Assert.Equal("Encargado", o.Controlador));
        }

        [Fact]
        public void ElJefeEjecutorTienePantallaYSuControladorExigeSoloEseRol()
        {
            Assert.True(Roles.TienePantalla(Roles.JefeEjecutor));
            Assert.Equal(("PorAceptar", "Encargado"), Roles.Destinos[Roles.JefeEjecutor]);

            var controlador = typeof(EncargadoController);
            Assert.True(typeof(ControladorPantalla).IsAssignableFrom(controlador));
            var autorizacion = Assert.Single(controlador.GetCustomAttributes(typeof(AuthorizeAttribute), true).Cast<AuthorizeAttribute>());
            Assert.Equal(Roles.JefeEjecutor, autorizacion.Roles);
            Assert.All(controlador.GetMethods().Where(m => m.DeclaringType == controlador),
                m => Assert.Empty(m.GetCustomAttributes(typeof(AuthorizeAttribute), true)));
        }

        [Fact]
        public void TodosLosRolesTienenPantalla()
        {
            foreach (var rol in TodosLosRoles)
                Assert.True(Roles.TienePantalla(rol), rol);
        }

        [Fact]
        public void LosRolesSinPantallaNoTienenBuscador()
        {
            foreach (var rol in TodosLosRoles.Where(r => r != Roles.SuperAdmin))
                Assert.False(MenuPorRol.Para(rol, false).Buscador);
        }

        [Fact]
        public void ConContrasenaTemporalSoloQuedaCambiarla()
        {
            foreach (var rol in TodosLosRoles)
            {
                var menu = MenuPorRol.Para(rol, debeCambiarContrasena: true);

                Assert.False(menu.Buscador);
                Assert.Equal("Cambiar contraseña", Assert.Single(menu.Opciones).Texto);
            }
        }

        // Un enlace a una acción que no existe sería un 404 en el menú
        [Fact]
        public void NingunaOpcionApuntaAUnaAccionInexistente()
        {
            var ensamblado = typeof(AdminController).Assembly;

            foreach (var rol in TodosLosRoles)
            foreach (var opcion in MenuPorRol.Para(rol, false).Opciones)
            {
                var controlador = ensamblado.GetTypes().SingleOrDefault(t =>
                    t.Name == opcion.Controlador + "Controller" && typeof(Controller).IsAssignableFrom(t));
                Assert.True(controlador is not null, $"No existe {opcion.Controlador}Controller (rol {rol})");
                Assert.True(controlador!.GetMethods().Any(m => m.IsPublic && m.Name == opcion.Accion),
                    $"No existe {opcion.Controlador}.{opcion.Accion} (rol {rol})");
            }
        }

        [Fact]
        public void CadaRolTieneUnNombreLegibleDistintoDelTecnico()
        {
            foreach (var rol in TodosLosRoles)
            {
                var nombre = Roles.NombreLegible(rol);
                Assert.NotEmpty(nombre);
                Assert.NotEqual(rol, nombre);
                Assert.DoesNotContain('_', nombre);
            }
            Assert.Equal("ROL_RARO", Roles.NombreLegible("ROL_RARO"));
        }
    }
}
