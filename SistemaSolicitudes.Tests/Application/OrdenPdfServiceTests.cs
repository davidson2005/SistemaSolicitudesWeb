using SistemaSolicitudesApplication.Common;
using SistemaSolicitudesApplication.Common.Interfaces;
using SistemaSolicitudesApplication.Ordenes;
using SistemaSolicitudesCore.Entidades.Auditoria;
using SistemaSolicitudesCore.Entidades.Catalogos;
using SistemaSolicitudesCore.Entidades.Inventario;
using SistemaSolicitudesCore.Entidades.Ordenes;
using SistemaSolicitudesCore.Entidades.Solicitudes;
using SistemaSolicitudesCore.Entidades.Usuarios;
using SistemaSolicitudesInfrastructure.Data;

namespace SistemaSolicitudes.Tests.Application
{
    public class OrdenPdfServiceTests
    {
        private const int NumControl = 1;
        private const string Folio = "SOL-26-001";
        private const int SuperAdminId = 1;
        private const int SolicitanteId = 10;
        private const int TecnicoId = 30;
        private const int OtroTecnicoId = 31;
        private const int JefeEjecutorId = 40;
        private const int FinanzasId = 50;
        private const int SubdirId = 60;
        private static readonly DateTime Ahora = RelojDePrueba.Ahora;

        // Guarda el expediente que recibe y devuelve unos bytes reconocibles
        private sealed class GeneradorDePrueba : IGeneradorPdfOrden
        {
            public ExpedienteOrdenDto? Recibido;
            public static readonly byte[] Bytes = "%PDF-de-prueba"u8.ToArray();

            public byte[] Generar(ExpedienteOrdenDto expediente)
            {
                Recibido = expediente;
                return Bytes;
            }
        }

        private sealed record Escenario(OrdenPdfService Servicio, AplicacionDbContext Contexto, GeneradorDePrueba Generador);

        // La orden 1 (de la solicitud SOL-26-001) y todo lo que el PDF consulta, sembrado con los usuarios y catálogos que hacen falta
        // (la base en memoria descarta la fila si una navegación de la proyección no existe)
        private static Escenario Preparar(int? usuarioId = SuperAdminId, string? rol = Rol.SuperAdmin,
            EstadoOrden estado = EstadoOrden.Cerrada, AutorizacionOrden autorizacion = AutorizacionOrden.Autorizada,
            bool conDictamen = true, bool conDecisiones = true)
        {
            var c = BaseDePrueba.Nueva();
            int rolId = 1;
            var roles = new Dictionary<string, Rol>();
            foreach (var nombre in new[] { Rol.SuperAdmin, Rol.Solicitante, Rol.Tecnico, Rol.JefeEjecutor, Rol.Finanzas, Rol.SubdirAdmin })
            {
                roles[nombre] = new Rol { Id = rolId++, RolNombre = nombre };
                c.Roles.Add(roles[nombre]);
            }

            void Usuario(int id, string nombre, string rolNombre) => c.Usuarios.Add(new Usuario
            {
                Id = id, Nombre = nombre, Apellido = "Prueba", Correo = $"u{id}@t.mx", Contrasena = "x",
                RolId = roles[rolNombre].Id, Rol = roles[rolNombre], FechaCreacion = Ahora
            });
            Usuario(SuperAdminId, "Super", Rol.SuperAdmin);
            Usuario(SolicitanteId, "Sol", Rol.Solicitante);
            Usuario(TecnicoId, "Tec", Rol.Tecnico);
            Usuario(OtroTecnicoId, "Otro", Rol.Tecnico);
            Usuario(JefeEjecutorId, "Jefe", Rol.JefeEjecutor);
            Usuario(FinanzasId, "Fin", Rol.Finanzas);
            Usuario(SubdirId, "Sub", Rol.SubdirAdmin);

            c.Edificios.Add(new Edificio { Id = 1, Nombre = "Edificio A" });
            c.Areas.Add(new Area { Id = 1, Nombre = "Sistemas", EdificioId = 1 });
            c.TiposDeServicio.Add(new TipoServicio { Id = 1, Nombre = "Electricidad" });
            c.Solicitudes.Add(Solicitud.Crear(Folio, "No hay luz en el pasillo", 1, SolicitanteId, TipoEjecucion.Interno, Ahora.AddDays(-9),
                requiereAprobacion: false, edificioId: 1, lugarFalla: "Pasillo"));
            c.OrdenesDeTrabajo.Add(new OrdenDePrueba
            {
                Num_control = NumControl,
                Folio_Solicitud = Folio,
                TipoServicioId = 1,
                TecnicoIdAsignado = TecnicoId,
                FechaRealizacion = Ahora.AddDays(-8),
                TrabajoARealizar = "Cambiar la lámpara",
                TrabajoRealizado = estado is EstadoOrden.FinalizadaTecnico or EstadoOrden.Cerrada ? "Lámpara cambiada" : null,
                Estado = estado,
                Autorizacion = autorizacion,
                Partida = autorizacion == AutorizacionOrden.Autorizada ? "35101" : null,
                MontoAutorizado = autorizacion == AutorizacionOrden.Autorizada ? 1500.5m : null,
                DiasEstimados = 3,
                UsuarioId_Verificador = estado == EstadoOrden.Cerrada ? SolicitanteId : null,
                FechaVerificacion = estado == EstadoOrden.Cerrada ? Ahora : null
            });

            if (conDictamen)
            {
                var dictamen = Dictamen.Crear(NumControl, TecnicoId, "Lámpara fundida", true, 1400m, "Lámpara LED", Ahora.AddDays(-7));
                dictamen.AgregarEvidencia("a.jpg", "image/jpeg", 2048, new string('a', 64), Ahora.AddDays(-7));
                dictamen.AgregarEvidencia("b.png", "image/png", 4096, new string('b', 64), Ahora.AddDays(-7));
                c.Dictamenes.Add(dictamen);
                c.CotizacionesOrden.Add(CotizacionOrden.Crear(NumControl, FinanzasId, "c.pdf", "application/pdf", 3000, new string('c', 64), Ahora.AddDays(-5)));
            }

            if (conDecisiones)
            {
                // Se siembran desordenadas: el expediente las entrega en orden cronológico
                c.DecisionesAutorizacion.Add(DecisionAutorizacion.Crear(NumControl, AutorizacionOrden.PorPresupuesto, ResolucionAutorizacion.Aprobada,
                    FinanzasId, Ahora.AddDays(-4), "Incluye flete", "35101", 1500.5m));
                c.DecisionesAutorizacion.Add(DecisionAutorizacion.Crear(NumControl, AutorizacionOrden.PorValidar, ResolucionAutorizacion.Aprobada,
                    JefeEjecutorId, Ahora.AddDays(-6)));
                c.DecisionesAutorizacion.Add(DecisionAutorizacion.Crear(NumControl, AutorizacionOrden.PorVoBo, ResolucionAutorizacion.Aprobada,
                    SubdirId, Ahora.AddDays(-5)));
            }

            c.Materiales.Add(new MaterialDePrueba { Id = 1, Codigo = "M-1", Nombre = "Tornillos", UnidadMedida = "Pieza", CantidadDisponible = 50 });
            c.Materiales.Add(new MaterialDePrueba { Id = 2, Codigo = "M-2", Nombre = "Cable", UnidadMedida = "Metro", CantidadDisponible = 50 });
            c.OrdenMateriales.Add(new OrdenMaterialDePrueba { Num_Control = NumControl, MaterialId = 1, Cantidad_Utilizada = 8 });
            c.OrdenMateriales.Add(new OrdenMaterialDePrueba { Num_Control = NumControl, MaterialId = 2, Cantidad_Utilizada = 3 });
            c.SaveChanges();

            var generador = new GeneradorDePrueba();
            return new Escenario(new OrdenPdfService(c, new RelojDePrueba(), new UsuarioDePrueba(usuarioId, rol), generador), c, generador);
        }

        private static void Registrar(AplicacionDbContext c, string entidad, string clave, string accion, DateTime fecha, string? detalle = null)
        {
            c.Bitacora.Add(RegistroBitacora.Crear(entidad, clave, accion, SolicitanteId, fecha, detalle));
            c.SaveChanges();
        }

        [Fact]
        public async Task EntregaElPdfDelGeneradorConElNombreDeLaOrden()
        {
            var e = Preparar();

            var resultado = await e.Servicio.GenerarAsync(NumControl);

            Assert.True(resultado.Exito);
            Assert.Equal("orden-1.pdf", resultado.Valor!.NombreArchivo);
            Assert.Equal(GeneradorDePrueba.Bytes, resultado.Valor.Contenido);
        }

        [Fact]
        public async Task ElExpedienteTraeLosDatosDeLaOrdenYDeLaSolicitudConTextosListosParaImprimir()
        {
            var e = Preparar();

            await e.Servicio.GenerarAsync(NumControl);

            var x = e.Generador.Recibido!;
            Assert.Equal(1, x.NumControl);
            Assert.Equal(Folio, x.Folio);
            Assert.Equal("Cerrada", x.Estado);
            Assert.Equal("Autorizada", x.Autorizacion);
            Assert.Equal("Electricidad", x.TipoServicio);
            Assert.Equal("Tec Prueba", x.Tecnico);
            Assert.Equal("Cambiar la lámpara", x.TrabajoARealizar);
            Assert.Equal("Lámpara cambiada", x.TrabajoRealizado);
            Assert.Equal("Sol Prueba", x.Solicitante);
            Assert.Equal("Sistemas", x.Area);
            Assert.Equal("Edificio A", x.Edificio);
            Assert.Equal("Pasillo", x.LugarFalla);
            Assert.Equal("No hay luz en el pasillo", x.DescripcionSolicitud);
            Assert.Equal("35101", x.Partida);
            Assert.Equal(1500.5m, x.MontoAutorizado);
            Assert.Equal("Sol Prueba", x.ConformidadPor);
            Assert.Equal(Ahora, x.FechaConformidad);
            Assert.Equal("Super Prueba", x.GeneradoPor);
            Assert.Equal(Ahora, x.Generado);
        }

        [Theory]
        [InlineData(EstadoOrden.FinalizadaTecnico, "Finalizada por el técnico")]
        [InlineData(EstadoOrden.EnDiagnostico, "En diagnóstico")]
        [InlineData(EstadoOrden.PorAsignar, "Por asignar")]
        public async Task LosEstadosSeEscribenEnEspanolLegible(EstadoOrden estado, string texto)
        {
            var e = Preparar(estado: estado, autorizacion: AutorizacionOrden.PorPresupuesto);

            await e.Servicio.GenerarAsync(NumControl);

            Assert.Equal(texto, e.Generador.Recibido!.Estado);
            Assert.Equal("Por presupuesto", e.Generador.Recibido.Autorizacion);
            Assert.Null(e.Generador.Recibido.ConformidadPor);
            Assert.Null(e.Generador.Recibido.FechaConformidad);
        }

        [Fact]
        public async Task ElDictamenLlevaElHashDeCadaFotoYLaCotizacionSuHash()
        {
            var e = Preparar();

            await e.Servicio.GenerarAsync(NumControl);

            var d = e.Generador.Recibido!.Dictamen!;
            Assert.Equal("Tec Prueba", d.Tecnico);
            Assert.Equal("Lámpara fundida", d.Descripcion);
            Assert.True(d.RequiereCompra);
            Assert.Equal(1400m, d.CostoEstimado);
            Assert.Equal(3, d.DiasEstimados);
            Assert.Equal([new string('a', 64), new string('b', 64)], d.Fotos.Select(f => f.HashSha256).ToArray());
            var cotizacion = e.Generador.Recibido.Cotizacion!;
            Assert.Equal(new string('c', 64), cotizacion.HashSha256);
            Assert.Equal("application/pdf", cotizacion.TipoContenido);
        }

        [Fact]
        public async Task LasDecisionesSalenEnOrdenCronologicoConElPasoEnEspanol()
        {
            var e = Preparar();

            await e.Servicio.GenerarAsync(NumControl);

            var decisiones = e.Generador.Recibido!.Decisiones;
            Assert.Equal(["Por validar", "Por visto bueno", "Por presupuesto"], decisiones.Select(d => d.Paso).ToArray());
            Assert.Equal(["Jefe Prueba", "Sub Prueba", "Fin Prueba"], decisiones.Select(d => d.Usuario).ToArray());
            Assert.All(decisiones, d => Assert.Equal("Aprobada", d.Resolucion));
            var finanzas = decisiones[2];
            Assert.Equal("Incluye flete", finanzas.Motivo);
            Assert.Equal("35101", finanzas.Partida);
            Assert.Equal(1500.5m, finanzas.MontoAutorizado);
        }

        [Fact]
        public async Task SiLaOrdenNoTieneDictamenCotizacionNiDecisionesVanVaciosSinFallar()
        {
            var e = Preparar(estado: EstadoOrden.Asignada, autorizacion: AutorizacionOrden.NoRequiere, conDictamen: false, conDecisiones: false);

            var resultado = await e.Servicio.GenerarAsync(NumControl);

            Assert.True(resultado.Exito);
            var x = e.Generador.Recibido!;
            Assert.Null(x.Dictamen);
            Assert.Null(x.Cotizacion);
            Assert.Empty(x.Decisiones);
            Assert.Null(x.Partida);
        }

        [Fact]
        public async Task ElMaterialUsadoSaleOrdenadoPorNombre()
        {
            var e = Preparar();

            await e.Servicio.GenerarAsync(NumControl);

            var materiales = e.Generador.Recibido!.Materiales;
            Assert.Equal(["Cable", "Tornillos"], materiales.Select(m => m.Nombre).ToArray());
            Assert.Equal([3, 8], materiales.Select(m => m.Cantidad).ToArray());
            Assert.Equal("Metro", materiales[0].UnidadMedida);
        }

        [Fact]
        public async Task LaBitacoraJuntaLaDeLaOrdenYLaDeSuSolicitudEnOrdenYSinLaDeOtras()
        {
            var e = Preparar();
            Registrar(e.Contexto, EntidadBitacora.Orden, "1", AccionBitacora.TrabajoFinalizado, Ahora.AddDays(-1));
            Registrar(e.Contexto, EntidadBitacora.Solicitud, Folio, AccionBitacora.Creada, Ahora.AddDays(-9));
            Registrar(e.Contexto, EntidadBitacora.Orden, "1", AccionBitacora.DictamenEmitido, Ahora.AddDays(-7), "nota");
            Registrar(e.Contexto, EntidadBitacora.Orden, "2", AccionBitacora.Creada, Ahora.AddDays(-3));            // otra orden
            Registrar(e.Contexto, EntidadBitacora.Solicitud, "SOL-26-002", AccionBitacora.Creada, Ahora.AddDays(-3)); // otra solicitud
            Registrar(e.Contexto, EntidadBitacora.Solicitud, "1", AccionBitacora.Creada, Ahora.AddDays(-3));           // clave de orden usada como folio

            await e.Servicio.GenerarAsync(NumControl);

            var x = e.Generador.Recibido!;
            Assert.Equal([AccionBitacora.Creada, AccionBitacora.DictamenEmitido, AccionBitacora.TrabajoFinalizado], x.Historial.Select(h => h.Accion).ToArray());
            Assert.Equal(["Solicitud", "Orden", "Orden"], x.Historial.Select(h => h.Ambito).ToArray());
            Assert.Equal("nota", x.Historial[1].Detalle);
            Assert.Equal("Sol Prueba", x.Historial[0].Usuario);
            Assert.Equal(0, x.HistorialOmitido);
        }

        [Fact]
        public async Task ConMasDe500RegistrosLlevaLosMasRecientesEnOrdenYDiceCuantosOmite()
        {
            var e = Preparar();
            for (var i = 0; i < 505; i++)
                e.Contexto.Bitacora.Add(RegistroBitacora.Crear(EntidadBitacora.Orden, "1", AccionBitacora.ReparacionPausada, SolicitanteId,
                    Ahora.AddMinutes(-1000 + i), $"n{i}"));
            e.Contexto.SaveChanges();

            await e.Servicio.GenerarAsync(NumControl);

            var x = e.Generador.Recibido!;
            Assert.Equal(500, x.Historial.Count);
            Assert.Equal(5, x.HistorialOmitido);
            // Se quedan los 500 más nuevos (del 5 al 504), de más antiguo a más reciente
            Assert.Equal("n5", x.Historial[0].Detalle);
            Assert.Equal("n504", x.Historial[^1].Detalle);
            Assert.Equal(x.Historial.OrderBy(h => h.Fecha).Select(h => h.Detalle).ToArray(), x.Historial.Select(h => h.Detalle).ToArray());
        }

        // ---------- Quién puede pedirlo ----------

        [Fact]
        public async Task ElTecnicoAsignadoYElJefeEjecutorPuedenPedirlo()
        {
            Assert.True((await Preparar(TecnicoId, Rol.Tecnico).Servicio.GenerarAsync(NumControl)).Exito);
            Assert.True((await Preparar(JefeEjecutorId, Rol.JefeEjecutor).Servicio.GenerarAsync(NumControl)).Exito);
        }

        [Fact]
        public async Task UnTecnicoAjenoALaOrdenRecibeNoExiste()
        {
            var e = Preparar(OtroTecnicoId, Rol.Tecnico);

            var resultado = await e.Servicio.GenerarAsync(NumControl);

            Assert.Equal(TipoError.NoEncontrado, resultado.Error);
            Assert.Null(e.Generador.Recibido);
        }

        [Fact]
        public async Task ElSolicitanteNoLoPuedePedirYNoDescubreSiLaOrdenExiste()
        {
            var e = Preparar(SolicitanteId, Rol.Solicitante);

            var resultado = await e.Servicio.GenerarAsync(NumControl);

            Assert.Equal(TipoError.NoEncontrado, resultado.Error);
            Assert.Null(e.Generador.Recibido);
        }

        [Fact]
        public async Task ElSubdirectorYFinanzasSoloPidenLasOrdenesDeSuPaso()
        {
            // La orden ya pasó por el visto bueno y por Finanzas: ambos ven su expediente
            Assert.True((await Preparar(SubdirId, Rol.SubdirAdmin).Servicio.GenerarAsync(NumControl)).Exito);
            Assert.True((await Preparar(FinanzasId, Rol.Finanzas).Servicio.GenerarAsync(NumControl)).Exito);

            // Sin decisiones y sin estar en su paso, no es de ellos
            var sinPaso = Preparar(SubdirId, Rol.SubdirAdmin, EstadoOrden.EnProceso, AutorizacionOrden.NoRequiere, conDecisiones: false);
            Assert.Equal(TipoError.NoEncontrado, (await sinPaso.Servicio.GenerarAsync(NumControl)).Error);
            var finanzasSinPaso = Preparar(FinanzasId, Rol.Finanzas, EstadoOrden.EnProceso, AutorizacionOrden.NoRequiere, conDecisiones: false);
            Assert.Equal(TipoError.NoEncontrado, (await finanzasSinPaso.Servicio.GenerarAsync(NumControl)).Error);
        }

        [Fact]
        public async Task UnTokenSinIdPideVolverAIniciarSesionYNoConsultaNada()
        {
            var e = Preparar(usuarioId: null);

            var resultado = await e.Servicio.GenerarAsync(NumControl);

            Assert.Equal(TipoError.NoAutorizado, resultado.Error);
            Assert.Null(e.Generador.Recibido);
        }

        [Fact]
        public async Task UnaOrdenQueNoExisteEsNoEncontrada()
        {
            var e = Preparar();

            Assert.Equal(TipoError.NoEncontrado, (await e.Servicio.GenerarAsync(99)).Error);
            Assert.Null(e.Generador.Recibido);
        }
    }
}
