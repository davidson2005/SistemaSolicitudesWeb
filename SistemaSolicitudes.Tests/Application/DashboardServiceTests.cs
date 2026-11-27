using SistemaSolicitudesApplication.Dashboard;
using SistemaSolicitudesCore.Entidades.Inventario;
using SistemaSolicitudesCore.Entidades.Ordenes;
using SistemaSolicitudesCore.Entidades.Solicitudes;
using SistemaSolicitudesCore.Entidades.Usuarios;
using SistemaSolicitudesInfrastructure.Data;

namespace SistemaSolicitudes.Tests.Application
{
    public class DashboardServiceTests
    {
        private static readonly DateTime Ahora = RelojDePrueba.Ahora;   // 25/11/2026 10:30

        private static int _folio;

        private static void Solicitud(AplicacionDbContext c, EstadoSolicitud estado, DateTime fecha)
        {
            var solicitud = SistemaSolicitudesCore.Entidades.Solicitudes.Solicitud.Crear($"SOL-26-{++_folio % 999 + 1:D3}", "Falla", 1, 1,
                TipoEjecucion.Interno, fecha, requiereAprobacion: estado == EstadoSolicitud.PorAprobar);
            if (estado == EstadoSolicitud.Aceptada) solicitud.Aceptar(fecha);
            c.Solicitudes.Add(solicitud);
        }

        private static int _numero;

        private static void Orden(AplicacionDbContext c, EstadoOrden estado, int? tecnico = null, DateTime? fecha = null) =>
            c.OrdenesDeTrabajo.Add(new OrdenDePrueba
            {
                Num_control = ++_numero,
                Folio_Solicitud = "SOL-26-001",
                TipoServicioId = 1,
                TecnicoIdAsignado = tecnico,
                FechaRealizacion = fecha ?? Ahora,
                TrabajoARealizar = "Trabajo",
                Estado = estado
            });

        private static void Tecnico(AplicacionDbContext c, int id, bool activo = true, string rol = Rol.Tecnico)
        {
            var existente = c.Roles.Local.FirstOrDefault(r => r.RolNombre == rol);
            if (existente is null) { existente = new Rol { Id = c.Roles.Local.Count + 1, RolNombre = rol }; c.Roles.Add(existente); }
            c.Usuarios.Add(new Usuario { Id = id, Nombre = $"T{id}", Apellido = "X", Rol = existente, RolId = existente.Id, activo = activo, FechaCreacion = Ahora });
        }

        private static DashboardService Servicio(AplicacionDbContext c)
        {
            c.SaveChanges();
            return new DashboardService(c, new RelojDePrueba());
        }

        [Fact]
        public async Task SinDatosTodoEsCeroYNoHayAlertas()
        {
            var resumen = await Servicio(BaseDePrueba.Nueva()).ObtenerResumenAsync();

            Assert.Equal(0, resumen.SolicitudesPendientes);
            Assert.Equal(0, resumen.OrdenesActivas);
            Assert.Equal(0, resumen.HerramientasDisponibles);
            Assert.Equal(0, resumen.EficienciaMes);
            Assert.Equal(85, resumen.ObjetivoEficiencia);
            Assert.Empty(resumen.Alertas);
        }

        [Fact]
        public async Task CuentaLasSolicitudesPendientesYLasDeHoy()
        {
            var c = BaseDePrueba.Nueva();
            Solicitud(c, EstadoSolicitud.Pendiente, Ahora);                    // hoy, pendiente
            Solicitud(c, EstadoSolicitud.Pendiente, Ahora.AddDays(-3));        // pendiente, no atrasada todavía
            Solicitud(c, EstadoSolicitud.Aceptada, Ahora.AddHours(-1));        // hoy, no pendiente
            Solicitud(c, EstadoSolicitud.PorAprobar, Ahora.AddDays(-1));       // no es "pendiente" para el departamento

            var resumen = await Servicio(c).ObtenerResumenAsync();

            Assert.Equal(2, resumen.SolicitudesPendientes);
            Assert.Equal(2, resumen.SolicitudesHoy);
        }

        [Fact]
        public async Task ClasificaLasOrdenesPorEstado()
        {
            var c = BaseDePrueba.Nueva();
            Orden(c, EstadoOrden.PorAsignar);
            Orden(c, EstadoOrden.Asignada, 5);
            Orden(c, EstadoOrden.EnDiagnostico, 5);
            Orden(c, EstadoOrden.EnProceso, 6);
            Orden(c, EstadoOrden.EnProceso, 6);
            Orden(c, EstadoOrden.EnPausa, 7);
            Orden(c, EstadoOrden.FinalizadaTecnico, 5);
            Orden(c, EstadoOrden.Cerrada, 5);
            Orden(c, EstadoOrden.Cancelada, 5);

            var resumen = await Servicio(c).ObtenerResumenAsync();

            Assert.Equal(6, resumen.OrdenesActivas);          // por asignar, asignada, diagnóstico, 2 en proceso y en pausa
            Assert.Equal(3, resumen.OrdenesPendientes);       // por asignar, asignada y en pausa
            Assert.Equal(3, resumen.OrdenesEnProceso);        // diagnóstico y 2 en proceso
            Assert.Equal(1, resumen.MantenimientosFinalizados);   // solo la cerrada
            Assert.Equal(1, resumen.OrdenesPorCerrar);       // la finalizada por el técnico, sin cerrar
        }

        [Fact]
        public async Task CuentaTecnicosActivosYLosQueTienenUnaOrdenEnCurso()
        {
            var c = BaseDePrueba.Nueva();
            Tecnico(c, 5); Tecnico(c, 6); Tecnico(c, 7); Tecnico(c, 8);
            Tecnico(c, 9, activo: false);
            Tecnico(c, 10, rol: Rol.JefeEjecutor);
            Orden(c, EstadoOrden.Asignada, 5);
            Orden(c, EstadoOrden.EnProceso, 5);        // el mismo técnico dos veces cuenta una
            Orden(c, EstadoOrden.EnPausa, 6);
            Orden(c, EstadoOrden.Cerrada, 7);          // terminada: no cuenta
            Orden(c, EstadoOrden.PorAsignar);          // sin técnico

            var resumen = await Servicio(c).ObtenerResumenAsync();

            Assert.Equal(4, resumen.TotalTecnicos);
            Assert.Equal(2, resumen.TecnicosAsignados);
        }

        [Fact]
        public async Task LaEficienciaDelMesEsLoTerminadoSobreLoDelMesSinContarCanceladas()
        {
            var c = BaseDePrueba.Nueva();
            Orden(c, EstadoOrden.Cerrada);
            Orden(c, EstadoOrden.FinalizadaTecnico);
            Orden(c, EstadoOrden.EnProceso);
            Orden(c, EstadoOrden.Asignada);
            Orden(c, EstadoOrden.Cancelada);                                              // no cuenta
            Orden(c, EstadoOrden.Cerrada, fecha: new DateTime(2026, 10, 31, 23, 0, 0));    // del mes pasado: no cuenta

            var resumen = await Servicio(c).ObtenerResumenAsync();

            Assert.Equal(25, resumen.EficienciaMes);                // 1 de 4: la finalizada por el técnico sin firmar no cuenta
            Assert.Equal(2, resumen.MantenimientosFinalizados);     // las dos cerradas, también la del mes pasado
            Assert.Equal(1, resumen.OrdenesPorCerrar);
        }

        [Theory]
        [InlineData(1, 3, 33)]
        [InlineData(2, 3, 67)]
        [InlineData(3, 3, 100)]
        [InlineData(0, 2, 0)]
        public async Task LaEficienciaSeRedondeaAlEntero(int terminadas, int total, int esperado)
        {
            var c = BaseDePrueba.Nueva();
            for (var i = 0; i < total; i++)
                Orden(c, i < terminadas ? EstadoOrden.Cerrada : EstadoOrden.EnProceso);

            Assert.Equal(esperado, (await Servicio(c).ObtenerResumenAsync()).EficienciaMes);
        }

        [Fact]
        public async Task LasHerramientasDisponiblesSonLasPiezasMenosLasPrestadas()
        {
            var c = BaseDePrueba.Nueva();
            Herramientas(c, 5, 3);
            Prestamo(c, 1, 2, EstadoPrestamo.Prestada);
            Prestamo(c, 2, 1, EstadoPrestamo.Prestada);
            Prestamo(c, 1, 1, EstadoPrestamo.Devuelta);    // ya regresó: no resta
            Prestamo(c, 2, 1, EstadoPrestamo.Perdida);     // perdida: tampoco está prestada

            Assert.Equal(5, (await Servicio(c).ObtenerResumenAsync()).HerramientasDisponibles);
        }

        [Fact]
        public async Task LasHerramientasDisponiblesNuncaSonNegativas()
        {
            var c = BaseDePrueba.Nueva();
            Herramientas(c, 1);
            Prestamo(c, 1, 3, EstadoPrestamo.Prestada);

            Assert.Equal(0, (await Servicio(c).ObtenerResumenAsync()).HerramientasDisponibles);
        }

        private static void Herramientas(AplicacionDbContext c, params int[] cantidades)
        {
            for (var i = 0; i < cantidades.Length; i++)
                c.Herramientas.Add(new Herramienta { Cod_Herramientas = i + 1, Nombre_Herramientas = $"H{i + 1}", Cantidad = cantidades[i], Fecha_Adquisicion = Ahora });
        }

        private static void Prestamo(AplicacionDbContext c, int herramienta, int cantidad, EstadoPrestamo estado, int diasAtras = 1)
        {
            Orden(c, EstadoOrden.EnProceso);
            c.OrdenHerramientas.Add(new OrdenHerramienta
            {
                Num_Control = _numero,
                Cod_Herramientas = herramienta,
                Cantidad_Utilizada = cantidad,
                TecnicoId = 5,
                FechaPrestamo = Ahora.AddDays(-diasAtras),
                Estado = estado
            });
        }

        // ---------- Alertas ----------

        [Fact]
        public async Task AlertaDeMaterialesAgotadosYPorAgotarseOrdenadosDelMasCriticoAlMenos()
        {
            var c = BaseDePrueba.Nueva();
            c.Materiales.AddRange(
                new MaterialDePrueba { Id = 1, Codigo = "A", Nombre = "Foco", UnidadMedida = "Pieza", CantidadDisponible = 3, CantidadMinima = 5 },
                new MaterialDePrueba { Id = 2, Codigo = "B", Nombre = "Cinta", UnidadMedida = "Rollo", CantidadDisponible = 0, CantidadMinima = 5 },
                new MaterialDePrueba { Id = 3, Codigo = "C", Nombre = "Cable", UnidadMedida = "Metro", CantidadDisponible = 100, CantidadMinima = 5 });

            var alertas = (await Servicio(c).ObtenerResumenAsync()).Alertas;

            Assert.Equal(2, alertas.Count);
            Assert.Equal(SeveridadAlerta.Alta, alertas[0].Severidad);
            Assert.Equal("Material agotado: Cinta.", alertas[0].Mensaje);
            Assert.Equal(SeveridadAlerta.Media, alertas[1].Severidad);
            Assert.Equal("Material por agotarse: Foco (quedan 3 Pieza).", alertas[1].Mensaje);
        }

        [Fact]
        public async Task SoloSeAvisaDeLos5MaterialesMasBajos()
        {
            var c = BaseDePrueba.Nueva();
            for (var i = 1; i <= 8; i++)
                c.Materiales.Add(new MaterialDePrueba { Id = i, Codigo = $"M{i}", Nombre = $"Material {i}", UnidadMedida = "Pieza", CantidadDisponible = i, CantidadMinima = 10 });

            Assert.Equal(5, (await Servicio(c).ObtenerResumenAsync()).Alertas.Count);
        }

        [Fact]
        public async Task AlertaDeOrdenesEnPausa()
        {
            var c = BaseDePrueba.Nueva();
            Orden(c, EstadoOrden.EnPausa);
            Orden(c, EstadoOrden.EnPausa);

            var alerta = Assert.Single((await Servicio(c).ObtenerResumenAsync()).Alertas);

            Assert.Equal(SeveridadAlerta.Media, alerta.Severidad);
            Assert.Equal("2 orden(es) de trabajo en pausa.", alerta.Mensaje);
        }

        [Fact]
        public async Task AlertaDeSolicitudesSinAtenderConMasDeTresDiasHabiles()
        {
            // Hoy es miércoles 25/11 10:30: hace 3 días hábiles es el viernes 20/11 10:30 (el fin de semana no cuenta)
            var c = BaseDePrueba.Nueva();
            Solicitud(c, EstadoSolicitud.Pendiente, new DateTime(2026, 11, 19, 10, 30, 0));    // jueves: 4 días hábiles
            Solicitud(c, EstadoSolicitud.PorAprobar, new DateTime(2026, 11, 20, 9, 0, 0));     // viernes antes de las 10:30
            Solicitud(c, EstadoSolicitud.Pendiente, new DateTime(2026, 11, 20, 11, 0, 0));     // viernes después de las 10:30: en plazo
            Solicitud(c, EstadoSolicitud.Pendiente, new DateTime(2026, 11, 21, 12, 0, 0));     // sábado: en plazo
            Solicitud(c, EstadoSolicitud.Aceptada, new DateTime(2026, 10, 1, 12, 0, 0));       // ya atendida

            var alerta = Assert.Single((await Servicio(c).ObtenerResumenAsync()).Alertas);

            Assert.Equal(SeveridadAlerta.Alta, alerta.Severidad);
            Assert.Equal("2 solicitud(es) pendiente(s) o por aprobar con más de 3 días hábiles sin atender.", alerta.Mensaje);
        }

        [Fact]
        public async Task UnaSolicitudDelFinDeSemanaNoAlertaAunqueTengaMasDeTresDiasNaturales()
        {
            // Sábado 21/11 a las 12:00: son 4 días naturales pero solo 2 hábiles (lunes y martes) y una fracción del miércoles
            var c = BaseDePrueba.Nueva();
            Solicitud(c, EstadoSolicitud.Pendiente, new DateTime(2026, 11, 21, 12, 0, 0));

            Assert.Empty((await Servicio(c).ObtenerResumenAsync()).Alertas);
        }

        [Fact]
        public async Task AlertaDeHerramientasPerdidasPendientesDeCobro()
        {
            var c = BaseDePrueba.Nueva();
            Herramientas(c, 10);
            Prestamo(c, 1, 1, EstadoPrestamo.Perdida, diasAtras: 2);
            Prestamo(c, 1, 1, EstadoPrestamo.Perdida, diasAtras: 3);
            Prestamo(c, 1, 1, EstadoPrestamo.Cobrada, diasAtras: 4);      // ya cobrada: no alerta
            Prestamo(c, 1, 1, EstadoPrestamo.Devuelta, diasAtras: 5);

            var alerta = Assert.Single((await Servicio(c).ObtenerResumenAsync()).Alertas);

            Assert.Equal(SeveridadAlerta.Media, alerta.Severidad);
            Assert.Equal("2 préstamo(s) de herramienta perdido(s) pendiente(s) de cobro.", alerta.Mensaje);
        }

        [Fact]
        public async Task AlertaDePrestamosDeHerramientaConMasDeSieteDias()
        {
            var c = BaseDePrueba.Nueva();
            Herramientas(c, 10);
            Prestamo(c, 1, 1, EstadoPrestamo.Prestada, diasAtras: 8);
            Prestamo(c, 1, 1, EstadoPrestamo.Prestada, diasAtras: 2);
            Prestamo(c, 1, 1, EstadoPrestamo.Devuelta, diasAtras: 20);

            var alerta = Assert.Single((await Servicio(c).ObtenerResumenAsync()).Alertas);

            Assert.Equal(SeveridadAlerta.Media, alerta.Severidad);
            Assert.Equal("1 préstamo(s) de herramienta con más de 7 días sin devolver.", alerta.Mensaje);
        }
    }
}
