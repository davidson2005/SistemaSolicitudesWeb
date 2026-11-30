using Microsoft.EntityFrameworkCore;
using SistemaSolicitudesApplication.Common;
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
    public class OrdenServiceTests
    {
        private const int AdminId = 1, JefeEjecId = 2, JefeOficinaId = 3, Tecnico5 = 5, Tecnico6 = 6, JefeSinRolId = 9, TecnicoInactivoId = 7, SolicitanteId = 8;
        private static readonly DateTime Ahora = RelojDePrueba.Ahora;

        private static OrdenDeTrabajo Nueva(int numero, EstadoOrden estado, int? tecnico, DateTime fecha, TipoEjecucion ejecucion = TipoEjecucion.Interno,
            string? proveedor = null) => new OrdenDePrueba
            {
                Num_control = numero,
                Folio_Solicitud = $"SOL-26-{numero:D3}",
                TipoServicioId = 1,
                TecnicoIdAsignado = tecnico,
                FechaRealizacion = fecha,
                TrabajoARealizar = $"Trabajo {numero}",
                Ejecucion = ejecucion,
                ProveedorExterno = proveedor,
                TipoGestion = GestionMantenimiento.Correctivo,
                Estado = estado
            };

        // 1 por asignar (hace 2 días); 2 asignada al técnico 5 (hace 1 día); 3 en proceso del técnico 6 (hoy, con 2 materiales);
        // 4 externa (hace 1 día)
        private static (OrdenService Servicio, ContextoQueFalla Contexto) Preparar(string? rol = Rol.JefeOficina, int? usuarioId = JefeOficinaId)
        {
            var contexto = new ContextoQueFalla(BaseDePrueba.Opciones());
            var tecnico = new Rol { Id = 1, RolNombre = Rol.Tecnico };
            var jefe = new Rol { Id = 2, RolNombre = Rol.JefeEjecutor };
            contexto.Roles.AddRange(tecnico, jefe);
            contexto.TiposDeServicio.Add(new TipoServicio { Id = 1, Nombre = "Electricidad" });
            contexto.Usuarios.AddRange(
                new Usuario { Id = Tecnico5, Nombre = "Ana", Apellido = "Pérez", Rol = tecnico, RolId = 1, FechaCreacion = Ahora },
                new Usuario { Id = Tecnico6, Nombre = "Beto", Apellido = "Ruiz", Rol = tecnico, RolId = 1, FechaCreacion = Ahora },
                new Usuario { Id = TecnicoInactivoId, Nombre = "Inés", Apellido = "Baja", Rol = tecnico, RolId = 1, activo = false, FechaCreacion = Ahora },
                new Usuario { Id = JefeSinRolId, Nombre = "Jefe", Apellido = "Ejec", Rol = jefe, RolId = 2, FechaCreacion = Ahora });
            contexto.OrdenesDeTrabajo.AddRange(
                Nueva(1, EstadoOrden.PorAsignar, null, Ahora.AddDays(-2)),
                Nueva(2, EstadoOrden.Asignada, Tecnico5, Ahora.AddDays(-1)),
                Nueva(3, EstadoOrden.EnProceso, Tecnico6, Ahora),
                Nueva(4, EstadoOrden.Asignada, null, Ahora.AddDays(-1), TipoEjecucion.Externo, "ACME"));
            contexto.Materiales.AddRange(
                new MaterialDePrueba { Id = 1, Codigo = "M1", Nombre = "Foco", UnidadMedida = "Pieza", CantidadDisponible = 10 },
                new MaterialDePrueba { Id = 2, Codigo = "M2", Nombre = "Cable", UnidadMedida = "Metro", CantidadDisponible = 10 });
            contexto.OrdenMateriales.AddRange(
                new OrdenMaterialDePrueba { Num_Control = 3, MaterialId = 1, Cantidad_Utilizada = 2 },
                new OrdenMaterialDePrueba { Num_Control = 3, MaterialId = 2, Cantidad_Utilizada = 15 });
            contexto.SaveChanges();
            return (new OrdenService(contexto, new RelojDePrueba(), new UsuarioDePrueba(usuarioId, rol)), contexto);
        }

        // Lo mismo, más la solicitud de cada orden (SOL-26-00N): la 1 con edificio y lugar; las demás sin ellos (solicitudes anteriores a esos
        // campos). Solo las pruebas del detalle las necesitan: las de CrearAsync insertan las suyas con los mismos folios
        private static (OrdenService Servicio, ContextoQueFalla Contexto) PrepararConSolicitudes(string? rol = Rol.JefeOficina, int? usuarioId = JefeOficinaId)
        {
            var (servicio, contexto) = Preparar(rol, usuarioId);
            var solicitante = new Rol { Id = 3, RolNombre = Rol.Solicitante };
            contexto.Roles.Add(solicitante);
            contexto.Areas.Add(new Area { Id = 1, Nombre = "Sistemas" });
            contexto.Edificios.Add(new Edificio { Id = 1, Nombre = "Edificio A" });
            contexto.Usuarios.Add(new Usuario { Id = SolicitanteId, Nombre = "Sara", Apellido = "Gómez", Rol = solicitante, RolId = 3, FechaCreacion = Ahora });
            for (var n = 1; n <= 4; n++)
                contexto.Solicitudes.Add(Solicitud.Crear($"SOL-26-{n:D3}", $"Falla {n}", 1, SolicitanteId,
                    n == 4 ? TipoEjecucion.Externo : TipoEjecucion.Interno, Ahora.AddDays(-3), false,
                    n == 1 ? 1 : null, n == 1 ? "Aula 7" : null));
            contexto.SaveChanges();
            return (servicio, contexto);
        }

        private static int[] Numeros(ResultadoServicio<PaginaDto<OrdenListaDto>> resultado) =>
            resultado.Valor!.Datos.Select(d => d.NumControl).ToArray();

        // ---------- Listar ----------

        [Theory]
        [InlineData(Rol.SuperAdmin)]
        [InlineData(Rol.JefeEjecutor)]
        [InlineData(Rol.JefeOficina)]
        public async Task LosJefesVenTodasLasOrdenesDeLaMasRecienteALaMasAntigua(string rol)
        {
            var (servicio, _) = Preparar(rol);

            var resultado = await servicio.ListarAsync(new FiltroOrdenes());

            // Las del mismo día se desempatan por número de control, de mayor a menor
            Assert.Equal(new[] { 3, 4, 2, 1 }, Numeros(resultado));
            Assert.Equal(4, resultado.Valor!.Total);
        }

        [Fact]
        public async Task ListarPuedeOrdenarDeLasMasAntiguasALasMasRecientes()
        {
            var (servicio, _) = Preparar();

            Assert.Equal(new[] { 1, 2, 4, 3 }, Numeros(await servicio.ListarAsync(new FiltroOrdenes { Orden = "antiguas" })));
        }

        [Fact]
        public async Task UnTecnicoSoloVeSusOrdenes()
        {
            var (servicio, _) = Preparar(Rol.Tecnico, Tecnico5);

            var resultado = await servicio.ListarAsync(new FiltroOrdenes());

            Assert.Equal(new[] { 2 }, Numeros(resultado));
            Assert.Equal(1, resultado.Valor!.Total);
        }

        [Theory]
        [InlineData(Rol.Solicitante)]
        [InlineData(Rol.JefeAreaSolicitante)]
        [InlineData(null)]
        public async Task LosRolesSinPermisoVenUnaListaVacia(string? rol)
        {
            var (servicio, _) = Preparar(rol);

            var resultado = await servicio.ListarAsync(new FiltroOrdenes());

            Assert.Empty(resultado.Valor!.Datos);
            Assert.Equal(0, resultado.Valor.Total);
        }

        [Fact]
        public async Task ListarFiltraPorElDiaSinImportarLaHora()
        {
            var (servicio, _) = Preparar();

            var ayer = await servicio.ListarAsync(new FiltroOrdenes { Fecha = Ahora.AddDays(-1).Date.AddHours(23) });
            var hoy = await servicio.ListarAsync(new FiltroOrdenes { Fecha = Ahora.Date });

            Assert.Equal(new[] { 4, 2 }, Numeros(ayer));
            Assert.Equal(new[] { 3 }, Numeros(hoy));
            Assert.Equal(1, hoy.Valor!.Total);
        }

        [Fact]
        public async Task ListarPaginaYElTotalEsElDeTodasLasPaginas()
        {
            var (servicio, _) = Preparar();

            var segunda = await servicio.ListarAsync(new FiltroOrdenes { Pagina = 2, TamanoPagina = 3 });

            Assert.Equal(new[] { 1 }, Numeros(segunda));
            Assert.Equal(4, segunda.Valor!.Total);
            Assert.Equal(2, segunda.Valor.Pagina);
        }

        [Theory]
        [InlineData(0, 10)]
        [InlineData(-1, 10)]
        [InlineData(51, 10)]
        [InlineData(50, 50)]
        [InlineData(1, 1)]
        public async Task UnTamanoDePaginaFueraDeRangoVuelveAlPredeterminado(int pedido, int esperado)
        {
            var (servicio, _) = Preparar();

            Assert.Equal(esperado, (await servicio.ListarAsync(new FiltroOrdenes { TamanoPagina = pedido })).Valor!.TamanoPagina);
        }

        [Fact]
        public async Task UnaPaginaMenorAUnoSeTomaComoLaPrimera()
        {
            var (servicio, _) = Preparar();

            Assert.Equal(1, (await servicio.ListarAsync(new FiltroOrdenes { Pagina = 0 })).Valor!.Pagina);
        }

        [Fact]
        public async Task ListarMuestraElTecnicoElProveedorLosMaterialesYLosEstadosComoTexto()
        {
            var (servicio, _) = Preparar();

            var filas = (await servicio.ListarAsync(new FiltroOrdenes())).Valor!.Datos.ToDictionary(d => d.NumControl);

            Assert.Equal("Beto Ruiz", filas[3].Tecnico);
            Assert.Equal(2, filas[3].CantidadMateriales);
            Assert.Equal("EnProceso", filas[3].Estado);
            Assert.Equal("Correctivo", filas[3].TipoGestion);
            Assert.Equal("Electricidad", filas[3].TipoServicio);
            Assert.Equal("Normal", filas[3].Prioridad);
            Assert.Null(filas[4].Tecnico);
            Assert.Equal("ACME", filas[4].ProveedorExterno);
            Assert.Null(filas[1].Tecnico);
            Assert.Equal("PorAsignar", filas[1].Estado);
            Assert.Equal(0, filas[1].CantidadMateriales);
        }

        // ---------- Listar: filtro por estado ----------

        [Fact]
        public async Task ListarFiltraPorUnEstado()
        {
            var (servicio, _) = Preparar();

            Assert.Equal(new[] { 1 }, Numeros(await servicio.ListarAsync(new FiltroOrdenes { Estado = "PorAsignar" })));
        }

        [Fact]
        public async Task ListarFiltraPorVariosEstadosSinImportarMayusculasNiEspacios()
        {
            var (servicio, _) = Preparar();

            var resultado = await servicio.ListarAsync(new FiltroOrdenes { Estado = " asignada , PORASIGNAR " });

            Assert.Equal(new[] { 4, 2, 1 }, Numeros(resultado));
            Assert.Equal(3, resultado.Valor!.Total);
        }

        [Fact]
        public async Task ListarIgnoraLosHuecosEntreComasYLosEstadosRepetidos()
        {
            var (servicio, _) = Preparar();

            Assert.Equal(new[] { 4, 2, 1 }, Numeros(await servicio.ListarAsync(new FiltroOrdenes { Estado = "PorAsignar,,Asignada,asignada," })));
        }

        [Theory]
        [InlineData("Inventado")]
        [InlineData("1")]
        [InlineData("PorAsignar,Inventado")]
        public async Task ListarConUnEstadoQueNoExisteEsInvalidoYNoDevuelveTodas(string estado)
        {
            var (servicio, _) = Preparar();

            var resultado = await servicio.ListarAsync(new FiltroOrdenes { Estado = estado });

            Assert.False(resultado.Exito);
            Assert.Equal(TipoError.Invalido, resultado.Error);
            Assert.StartsWith("Estado no válido: ", resultado.Mensaje);
        }

        [Fact]
        public async Task ElMensajeDeEstadoInvalidoDiceCualEstado()
        {
            var (servicio, _) = Preparar();

            Assert.Equal("Estado no válido: Inventado.", (await servicio.ListarAsync(new FiltroOrdenes { Estado = "PorAsignar, Inventado" })).Mensaje);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        [InlineData(",")]
        public async Task ListarSinEstadoDevuelveTodas(string? estado)
        {
            var (servicio, _) = Preparar();

            Assert.Equal(4, (await servicio.ListarAsync(new FiltroOrdenes { Estado = estado })).Valor!.Total);
        }

        [Fact]
        public async Task ElFiltroPorEstadoRespetaLoQueElRolVe()
        {
            var (servicio, _) = Preparar(Rol.Tecnico, Tecnico5);

            // La orden 3 está en proceso pero es del técnico 6
            Assert.Empty((await servicio.ListarAsync(new FiltroOrdenes { Estado = "EnProceso" })).Valor!.Datos);
            Assert.Equal(new[] { 2 }, Numeros(await servicio.ListarAsync(new FiltroOrdenes { Estado = "Asignada" })));
        }

        // ---------- Detalle ----------

        [Fact]
        public async Task ElDetalleTraeLaOrdenYLosDatosDeSuSolicitud()
        {
            var (servicio, _) = PrepararConSolicitudes();

            var resultado = await servicio.ObtenerDetalleAsync(1);

            Assert.True(resultado.Exito);
            var d = resultado.Valor!;
            Assert.Equal((1, "SOL-26-001", "PorAsignar", "Correctivo", "Normal", "Interno"),
                (d.NumControl, d.FolioSolicitud, d.Estado, d.TipoGestion, d.Prioridad, d.Ejecucion));
            Assert.Equal(("Electricidad", "Trabajo 1", Ahora.AddDays(-2)), (d.TipoServicio, d.TrabajoARealizar, d.FechaRealizacion));
            Assert.Equal(("Sara Gómez", "Sistemas", "Edificio A", "Aula 7", "Falla 1"),
                (d.Solicitante, d.Area, d.Edificio, d.LugarFalla, d.DescripcionSolicitud));
            Assert.Null(d.Tecnico);
            Assert.Null(d.TecnicoId);
            Assert.Null(d.Programa);
            Assert.Null(d.ProveedorExterno);
        }

        // El detalle lo ven roles que no ven la autorización del gasto ni el contacto del proveedor: si alguien agrega uno de estos campos al DTO, falla
        [Fact]
        public void ElDetalleNoTieneCamposDeAutorizacionDelGastoNiContactoDelProveedor()
        {
            string[] prohibidos = ["Contacto", "Partida", "Monto", "Cotizacion", "Decision", "Autorizacion", "Verific", "Aprob"];

            var presentes = typeof(OrdenDetalleDto).GetProperties().Select(p => p.Name)
                .Where(n => prohibidos.Any(x => n.Contains(x, StringComparison.OrdinalIgnoreCase))).ToArray();

            Assert.Empty(presentes);
        }

        [Fact]
        public async Task ElDetalleDeUnaOrdenConTecnicoTraeSuNombreYSuId()
        {
            var (servicio, _) = PrepararConSolicitudes();

            var d = (await servicio.ObtenerDetalleAsync(2)).Valor!;

            Assert.Equal("Ana Pérez", d.Tecnico);
            Assert.Equal(Tecnico5, d.TecnicoId);
            Assert.Equal("Asignada", d.Estado);
        }

        [Fact]
        public async Task ElDetalleDeUnaOrdenExternaNoTraeTecnicoYTraeElProveedor()
        {
            var (servicio, _) = PrepararConSolicitudes();

            var d = (await servicio.ObtenerDetalleAsync(4)).Valor!;

            Assert.Equal("Externo", d.Ejecucion);
            Assert.Equal("ACME", d.ProveedorExterno);
            Assert.Null(d.Tecnico);
            Assert.Null(d.TecnicoId);
        }

        [Fact]
        public async Task ElDetalleDeUnaSolicitudSinEdificioTraeEdificioYLugarNulos()
        {
            var (servicio, _) = PrepararConSolicitudes();

            var d = (await servicio.ObtenerDetalleAsync(2)).Valor!;

            Assert.Null(d.Edificio);
            Assert.Null(d.LugarFalla);
            Assert.Equal("Falla 2", d.DescripcionSolicitud);
        }

        [Theory]
        [InlineData(Rol.SuperAdmin)]
        [InlineData(Rol.JefeEjecutor)]
        [InlineData(Rol.JefeOficina)]
        public async Task LosJefesVenElDetalleDeCualquierOrden(string rol)
        {
            var (servicio, _) = PrepararConSolicitudes(rol);

            foreach (var numero in new[] { 1, 2, 3, 4 })
                Assert.True((await servicio.ObtenerDetalleAsync(numero)).Exito, $"orden {numero}");
        }

        [Fact]
        public async Task UnTecnicoSoloVeElDetalleDeSusOrdenesYLaDeOtroSaleIgualQueUnaQueNoExiste()
        {
            var (servicio, _) = PrepararConSolicitudes(Rol.Tecnico, Tecnico5);

            Assert.True((await servicio.ObtenerDetalleAsync(2)).Exito);
            var ajena = await servicio.ObtenerDetalleAsync(3);
            var inexistente = await servicio.ObtenerDetalleAsync(99);

            Assert.Equal(TipoError.NoEncontrado, ajena.Error);
            Assert.Equal(TipoError.NoEncontrado, inexistente.Error);
            // El mensaje no delata cuál existe: solo cambia el número que la persona pidió
            Assert.Equal("No existe la orden 3.", ajena.Mensaje);
            Assert.Equal("No existe la orden 99.", inexistente.Mensaje);
        }

        [Theory]
        [InlineData(Rol.Solicitante)]
        [InlineData(Rol.JefeAreaSolicitante)]
        [InlineData(null)]
        public async Task LosRolesSinPermisoNoVenNingunDetalle(string? rol)
        {
            var (servicio, _) = PrepararConSolicitudes(rol, SolicitanteId);

            Assert.Equal(TipoError.NoEncontrado, (await servicio.ObtenerDetalleAsync(1)).Error);
        }

        // ---------- Carga de los técnicos ----------

        private static (int Id, string Nombre, int Abiertas)[] Carga(ResultadoServicio<List<CargaTecnicoDto>> resultado) =>
            resultado.Valor!.Select(c => (c.TecnicoId, c.Nombre, c.OrdenesAbiertas)).ToArray();

        [Fact]
        public async Task LaCargaListaALosTecnicosActivosConSusOrdenesAbiertasPorNombre()
        {
            var (servicio, _) = Preparar();

            var resultado = await servicio.ListarCargaTecnicosAsync();

            Assert.True(resultado.Exito);
            // La orden 2 está asignada a Ana y la 3 en proceso con Beto; Inés está inactiva; la 4 es externa y la 1 no tiene técnico
            Assert.Equal([(Tecnico5, "Ana Pérez", 1), (Tecnico6, "Beto Ruiz", 1)], Carga(resultado));
        }

        [Fact]
        public async Task LaCargaSoloCuentaLasOrdenesAbiertasDelTecnico()
        {
            var (servicio, contexto) = Preparar();
            contexto.OrdenesDeTrabajo.AddRange(
                Nueva(10, EstadoOrden.Cerrada, Tecnico5, Ahora),
                Nueva(11, EstadoOrden.Cancelada, Tecnico5, Ahora),
                Nueva(12, EstadoOrden.FinalizadaTecnico, Tecnico5, Ahora));
            contexto.SaveChanges();

            // Cerrada, cancelada y finalizada por el técnico (espera el cierre del jefe ejecutor) no son carga
            Assert.Equal(1, (await servicio.ListarCargaTecnicosAsync()).Valor![0].OrdenesAbiertas);

            contexto.OrdenesDeTrabajo.AddRange(
                Nueva(13, EstadoOrden.EnDiagnostico, Tecnico5, Ahora),
                Nueva(14, EstadoOrden.EnPausa, Tecnico5, Ahora));
            contexto.SaveChanges();

            Assert.Equal(3, (await servicio.ListarCargaTecnicosAsync()).Valor![0].OrdenesAbiertas);
        }

        [Fact]
        public async Task UnTecnicoSinOrdenesApareceConCeroYLaOrdenPorAsignarNoEsCargaDeNadie()
        {
            var (servicio, contexto) = Preparar();
            contexto.Usuarios.Add(new Usuario { Id = 10, Nombre = "Zoe", Apellido = "Sin", Rol = contexto.Roles.First(r => r.RolNombre == Rol.Tecnico), RolId = 1, FechaCreacion = Ahora });
            // Una orden PorAsignar que ya trae técnico (aún no empieza): tampoco es carga
            contexto.OrdenesDeTrabajo.Add(Nueva(15, EstadoOrden.PorAsignar, Tecnico5, Ahora));
            contexto.SaveChanges();

            var carga = Carga(await servicio.ListarCargaTecnicosAsync());

            Assert.Equal((10, "Zoe Sin", 0), carga.Last());
            Assert.Equal(1, carga.Single(c => c.Id == Tecnico5).Abiertas);
        }

        [Theory]
        [InlineData(Rol.SuperAdmin)]
        [InlineData(Rol.JefeEjecutor)]
        [InlineData(Rol.JefeOficina)]
        public async Task LaCargaLaVenQuienesAsignanTecnico(string rol)
        {
            var (servicio, _) = Preparar(rol);

            Assert.True((await servicio.ListarCargaTecnicosAsync()).Exito);
        }

        [Theory]
        [InlineData(Rol.Tecnico)]
        [InlineData(Rol.Solicitante)]
        [InlineData(Rol.JefeAreaSolicitante)]
        [InlineData(Rol.SubdirAdmin)]
        [InlineData(Rol.Finanzas)]
        [InlineData(null)]
        public async Task LosDemasRolesNoVenLaCarga(string? rol)
        {
            var (servicio, _) = Preparar(rol);

            var resultado = await servicio.ListarCargaTecnicosAsync();

            Assert.Equal(TipoError.Prohibido, resultado.Error);
            Assert.Null(resultado.Valor);
        }

        // ---------- Materiales ----------

        [Fact]
        public async Task LosMaterialesDeUnaOrdenSalenPorNombreConCantidadYUnidad()
        {
            var (servicio, _) = Preparar();

            var resultado = await servicio.ObtenerMaterialesAsync(3);

            Assert.True(resultado.Exito);
            Assert.Equal(["Cable", "Foco"], resultado.Valor!.Select(m => m.Nombre).ToArray());
            Assert.Equal((15, "Metro"), (resultado.Valor[0].Cantidad, resultado.Valor[0].UnidadMedida));
            Assert.Equal((2, "Pieza"), (resultado.Valor[1].Cantidad, resultado.Valor[1].UnidadMedida));
        }

        [Fact]
        public async Task UnaOrdenSinMaterialesDevuelveUnaListaVacia()
        {
            var (servicio, _) = Preparar();

            var resultado = await servicio.ObtenerMaterialesAsync(1);

            Assert.True(resultado.Exito);
            Assert.Empty(resultado.Valor!);
        }

        [Fact]
        public async Task LosMaterialesDeUnaOrdenQueNoExisteSonNoEncontrado()
        {
            var (servicio, _) = Preparar();

            Assert.Equal(TipoError.NoEncontrado, (await servicio.ObtenerMaterialesAsync(99)).Error);
        }

        [Fact]
        public async Task UnTecnicoNoVeLosMaterialesDeLaOrdenDeOtro()
        {
            var (servicio, _) = Preparar(Rol.Tecnico, Tecnico5);

            Assert.Equal(TipoError.NoEncontrado, (await servicio.ObtenerMaterialesAsync(3)).Error);
        }

        [Fact]
        public async Task UnRolSinPermisoNoVeLosMaterialesDeNingunaOrden()
        {
            var (servicio, _) = Preparar(Rol.Solicitante, 6);

            Assert.Equal(TipoError.NoEncontrado, (await servicio.ObtenerMaterialesAsync(3)).Error);
        }

        // ---------- AsignarTecnico ----------

        [Fact]
        public async Task AsignarUnTecnicoPasaLaOrdenDePorAsignarAAsignadaYLoRegistra()
        {
            var (servicio, contexto) = Preparar();

            Assert.True((await servicio.AsignarTecnicoAsync(1, Tecnico5)).Exito);

            var orden = contexto.OrdenesDeTrabajo.AsNoTracking().Single(o => o.Num_control == 1);
            Assert.Equal(EstadoOrden.Asignada, orden.Estado);
            Assert.Equal(Tecnico5, orden.TecnicoIdAsignado);
            var registro = Assert.Single(contexto.Bitacora);
            Assert.Equal(AccionBitacora.TecnicoAsignado, registro.Accion);
            Assert.Equal(EntidadBitacora.Orden, registro.Entidad);
            Assert.Equal("1", registro.Clave);
            Assert.Equal("Ana Pérez", registro.Detalle);
            Assert.Equal(JefeOficinaId, registro.UsuarioId);
            Assert.Equal(Ahora, registro.Fecha);
        }

        [Fact]
        public async Task CambiarDeTecnicoGuardaQuienEraYQuienEs()
        {
            var (servicio, contexto) = Preparar();

            Assert.True((await servicio.AsignarTecnicoAsync(2, Tecnico6)).Exito);

            Assert.Equal(Tecnico6, contexto.OrdenesDeTrabajo.AsNoTracking().Single(o => o.Num_control == 2).TecnicoIdAsignado);
            Assert.Equal("Ana Pérez → Beto Ruiz", Assert.Single(contexto.Bitacora).Detalle);
        }

        [Fact]
        public async Task ElegirAlMismoTecnicoNoCambiaNadaNiRegistra()
        {
            var (servicio, contexto) = Preparar();

            Assert.True((await servicio.AsignarTecnicoAsync(2, Tecnico5)).Exito);

            Assert.Empty(contexto.Bitacora);
        }

        [Theory]
        [InlineData(Rol.SuperAdmin, AdminId)]
        [InlineData(Rol.JefeEjecutor, JefeEjecId)]
        [InlineData(Rol.JefeOficina, JefeOficinaId)]
        public async Task AsignanTecnicoElJefeDeOficinaElJefeEjecutorYSuperAdmin(string rol, int id)
        {
            var (servicio, _) = Preparar(rol, id);

            Assert.True((await servicio.AsignarTecnicoAsync(1, Tecnico5)).Exito);
        }

        [Theory]
        [InlineData(Rol.Tecnico)]
        [InlineData(Rol.Solicitante)]
        [InlineData(Rol.SubdirAdmin)]
        [InlineData(Rol.Finanzas)]
        [InlineData(Rol.JefeAreaSolicitante)]
        public async Task LosDemasRolesNoPuedenAsignarNiSiquieraSabenSiLaOrdenExiste(string rol)
        {
            var (servicio, contexto) = Preparar(rol, 6);

            Assert.Equal(TipoError.Prohibido, (await servicio.AsignarTecnicoAsync(1, Tecnico5)).Error);
            Assert.Equal(TipoError.Prohibido, (await servicio.AsignarTecnicoAsync(999, Tecnico5)).Error);
            Assert.Null(contexto.OrdenesDeTrabajo.AsNoTracking().Single(o => o.Num_control == 1).TecnicoIdAsignado);
        }

        [Fact]
        public async Task SinIdEnElTokenPideVolverAIniciarSesion()
        {
            var (servicio, _) = Preparar(usuarioId: null);

            Assert.Equal(TipoError.NoAutorizado, (await servicio.AsignarTecnicoAsync(1, Tecnico5)).Error);
        }

        [Fact]
        public async Task AsignarEnUnaOrdenQueNoExisteEsNoEncontrado()
        {
            var (servicio, _) = Preparar();

            Assert.Equal(TipoError.NoEncontrado, (await servicio.AsignarTecnicoAsync(999, Tecnico5)).Error);
        }

        [Fact]
        public async Task UnaOrdenExternaNoLlevaTecnico()
        {
            var (servicio, contexto) = Preparar();

            Assert.Equal(TipoError.Conflicto, (await servicio.AsignarTecnicoAsync(4, Tecnico5)).Error);
            Assert.Null(contexto.OrdenesDeTrabajo.AsNoTracking().Single(o => o.Num_control == 4).TecnicoIdAsignado);
        }

        [Theory]
        [InlineData(EstadoOrden.EnDiagnostico)]
        [InlineData(EstadoOrden.EnProceso)]
        [InlineData(EstadoOrden.EnPausa)]
        [InlineData(EstadoOrden.Cerrada)]
        [InlineData(EstadoOrden.Cancelada)]
        public async Task ElTecnicoSoloSeCambiaAntesDeQueEmpieceElDiagnostico(EstadoOrden estado)
        {
            var (servicio, contexto) = Preparar();
            OrdenDePrueba.Fijar(contexto.OrdenesDeTrabajo.Single(o => o.Num_control == 2), nameof(OrdenDeTrabajo.Estado), estado);
            contexto.SaveChanges();

            Assert.Equal(TipoError.Conflicto, (await servicio.AsignarTecnicoAsync(2, Tecnico6)).Error);
            Assert.Equal(Tecnico5, contexto.OrdenesDeTrabajo.AsNoTracking().Single(o => o.Num_control == 2).TecnicoIdAsignado);
        }

        [Theory]
        [InlineData(99)]                   // no existe
        [InlineData(TecnicoInactivoId)]    // inactivo
        [InlineData(JefeSinRolId)]         // no es técnico
        public async Task ElTecnicoElegidoDebeExistirEstarActivoYSerTecnico(int tecnicoId)
        {
            var (servicio, contexto) = Preparar();

            Assert.Equal(TipoError.Invalido, (await servicio.AsignarTecnicoAsync(1, tecnicoId)).Error);
            Assert.Equal(EstadoOrden.PorAsignar, contexto.OrdenesDeTrabajo.AsNoTracking().Single(o => o.Num_control == 1).Estado);
            Assert.Empty(contexto.Bitacora);
        }

        [Fact]
        public async Task SiLaOrdenCambioMientrasTantoAsignarEsConflicto()
        {
            var (servicio, contexto) = Preparar();
            contexto.Falla = new DbUpdateConcurrencyException("otra persona la movió");

            var resultado = await servicio.AsignarTecnicoAsync(1, Tecnico5);

            Assert.Equal(TipoError.Conflicto, resultado.Error);
            Assert.Contains("cambió", resultado.Mensaje);
        }

        // ---------- Crear ----------

        private static (OrdenService Servicio, ContextoQueFalla Contexto) PrepararCrear(string? rol = Rol.JefeEjecutor, int? id = JefeEjecId,
            EstadoSolicitud estado = EstadoSolicitud.Aceptada, bool conOrden = false)
        {
            var (_, contexto) = Preparar();
            contexto.OrdenesDeTrabajo.RemoveRange(contexto.OrdenesDeTrabajo);
            contexto.OrdenMateriales.RemoveRange(contexto.OrdenMateriales);
            var solicitud = SistemaSolicitudesCore.Entidades.Solicitudes.Solicitud.Crear("SOL-26-100", "Falla", 1, 6, TipoEjecucion.Interno, Ahora, false);
            if (estado == EstadoSolicitud.Aceptada) solicitud.Aceptar(Ahora);
            else if (estado == EstadoSolicitud.Rechazada) solicitud.Rechazar("No", Ahora);
            contexto.Solicitudes.Add(solicitud);
            contexto.Areas.Add(new Area { Id = 1, Nombre = "Sistemas" });
            if (conOrden)
            {
                var existente = Nueva(50, EstadoOrden.PorAsignar, null, Ahora);
                OrdenDePrueba.Fijar(existente, nameof(OrdenDeTrabajo.Folio_Solicitud), "SOL-26-100");
                contexto.OrdenesDeTrabajo.Add(existente);
            }
            contexto.SaveChanges();
            return (new OrdenService(contexto, new RelojDePrueba(), new UsuarioDePrueba(id, rol)), contexto);
        }

        private static CrearOrdenDto Datos(string ejecucion = "Interno", int? tecnico = null, string? proveedor = null, string gestion = "Correctivo",
            string? programa = null, string? prioridad = null, string trabajo = "Cambiar el compresor", int tipoServicio = 1, string folio = "SOL-26-100",
            string? contacto = "981 555 0100") => new()
            {
                FolioSolicitud = folio,
                TipoServicioId = tipoServicio,
                TrabajoARealizar = trabajo,
                TipoGestion = gestion,
                Programa = programa,
                Prioridad = prioridad,
                Ejecucion = ejecucion,
                TecnicoId = tecnico,
                ProveedorExterno = proveedor,
                ContactoProveedor = contacto
            };

        [Fact]
        public async Task UnaInternaConTecnicoNaceAsignadaConLaFechaDeHoy()
        {
            var (servicio, contexto) = PrepararCrear();

            var resultado = await servicio.CrearAsync(Datos(tecnico: Tecnico5, prioridad: "urgente"));

            Assert.True(resultado.Exito);
            var orden = contexto.OrdenesDeTrabajo.AsNoTracking().Single();
            Assert.Equal(EstadoOrden.Asignada, orden.Estado);
            Assert.Equal(Tecnico5, orden.TecnicoIdAsignado);
            Assert.Equal(PrioridadOrden.Urgente, orden.Prioridad);
            Assert.Equal(Ahora, orden.FechaRealizacion);
            Assert.Equal("Cambiar el compresor", orden.TrabajoARealizar);
            Assert.Equal(AutorizacionOrden.NoRequiere, orden.Autorizacion);
            Assert.Equal(AccionBitacora.Creada, Assert.Single(contexto.Bitacora).Accion);
        }

        [Fact]
        public async Task UnaInternaSinTecnicoNaceEsperandoQueLeAsignenUno()
        {
            var (servicio, contexto) = PrepararCrear();

            Assert.True((await servicio.CrearAsync(Datos())).Exito);

            Assert.Equal(EstadoOrden.PorAsignar, contexto.OrdenesDeTrabajo.AsNoTracking().Single().Estado);
            Assert.Equal("Espera que le asignen técnico.", Assert.Single(contexto.Bitacora).Detalle);
        }

        [Fact]
        public async Task UnaProgramadaGuardaSuPrograma()
        {
            var (servicio, contexto) = PrepararCrear();

            Assert.True((await servicio.CrearAsync(Datos(gestion: "Programada", programa: "Trimestral"))).Exito);

            Assert.Equal(ProgramaMantenimiento.Trimestral, contexto.OrdenesDeTrabajo.AsNoTracking().Single().Programa);
        }

        [Fact]
        public async Task SiNoEsProgramadaElProgramaSeIgnora()
        {
            var (servicio, contexto) = PrepararCrear();

            Assert.True((await servicio.CrearAsync(Datos(programa: "Anual"))).Exito);

            Assert.Null(contexto.OrdenesDeTrabajo.AsNoTracking().Single().Programa);
        }

        [Fact]
        public async Task SinSesionConIdPideVolverAIniciarSesion()
        {
            var (servicio, _) = PrepararCrear(id: null);

            Assert.Equal(TipoError.NoAutorizado, (await servicio.CrearAsync(Datos())).Error);
        }

        [Theory]
        [InlineData("")]
        [InlineData("   ")]
        public async Task ElTrabajoARealizarEsObligatorio(string trabajo)
        {
            var (servicio, contexto) = PrepararCrear();

            Assert.Equal(TipoError.Invalido, (await servicio.CrearAsync(Datos(trabajo: trabajo))).Error);
            Assert.Empty(contexto.OrdenesDeTrabajo);
        }

        [Theory]
        [InlineData("", null)]
        [InlineData("Inventada", null)]
        [InlineData("99", null)]
        [InlineData("Programada", null)]
        [InlineData("Programada", "Inventado")]
        public async Task ElTipoDeMantenimientoYSuProgramaDebenSerValidos(string gestion, string? programa)
        {
            var (servicio, _) = PrepararCrear();

            Assert.Equal(TipoError.Invalido, (await servicio.CrearAsync(Datos(gestion: gestion, programa: programa))).Error);
        }

        [Theory]
        [InlineData("Alta")]
        [InlineData("99")]
        public async Task LaPrioridadDebeSerValida(string prioridad)
        {
            var (servicio, _) = PrepararCrear();

            Assert.Equal(TipoError.Invalido, (await servicio.CrearAsync(Datos(prioridad: prioridad))).Error);
        }

        [Theory]
        [InlineData("")]
        [InlineData("Otro")]
        [InlineData("0")]
        public async Task LaEjecucionDebeSerInternoOExterno(string ejecucion)
        {
            var (servicio, _) = PrepararCrear();

            Assert.Equal(TipoError.Invalido, (await servicio.CrearAsync(Datos(ejecucion: ejecucion))).Error);
        }

        [Theory]
        [InlineData(TecnicoInactivoId)]
        [InlineData(JefeSinRolId)]
        [InlineData(99)]
        public async Task ElTecnicoElegidoDebeSerUnTecnicoActivo(int tecnico)
        {
            var (servicio, contexto) = PrepararCrear();

            Assert.Equal(TipoError.Invalido, (await servicio.CrearAsync(Datos(tecnico: tecnico))).Error);
            Assert.Empty(contexto.OrdenesDeTrabajo);
        }

        [Fact]
        public async Task UnaExternaNecesitaElNombreDelProveedor()
        {
            var (servicio, _) = PrepararCrear();

            Assert.Equal(TipoError.Invalido, (await servicio.CrearAsync(Datos("Externo", proveedor: null))).Error);
        }

        [Fact]
        public async Task UnaExternaIgnoraElTecnicoQueLeMandenYGuardaAlProveedor()
        {
            var (servicio, contexto) = PrepararCrear();

            Assert.True((await servicio.CrearAsync(Datos("Externo", tecnico: Tecnico5, proveedor: "  ACME  "))).Exito);

            var orden = contexto.OrdenesDeTrabajo.AsNoTracking().Single();
            Assert.Null(orden.TecnicoIdAsignado);
            Assert.Equal("ACME", orden.ProveedorExterno);
            Assert.Equal("981 555 0100", orden.ContactoProveedor);
        }

        [Fact]
        public async Task UnaExternaGuardaElContactoSinEspacios()
        {
            var (servicio, contexto) = PrepararCrear();

            Assert.True((await servicio.CrearAsync(Datos("Externo", proveedor: "ACME", contacto: "  compras@acme.mx  "))).Exito);

            Assert.Equal("compras@acme.mx", contexto.OrdenesDeTrabajo.AsNoTracking().Single().ContactoProveedor);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("     ")]
        public async Task UnaExternaSinContactoDelProveedorEsInvalidaYNoCreaNada(string? contacto)
        {
            var (servicio, contexto) = PrepararCrear();

            var resultado = await servicio.CrearAsync(Datos("Externo", proveedor: "ACME", contacto: contacto));

            Assert.Equal(TipoError.Invalido, resultado.Error);
            Assert.Contains("contacto", resultado.Mensaje);
            Assert.Empty(contexto.OrdenesDeTrabajo.Where(o => o.Folio_Solicitud == "SOL-26-100"));
        }

        [Fact]
        public async Task ElProveedorYSuContactoAceptan100CaracteresPeroNo101()
        {
            var (servicio, contexto) = PrepararCrear();

            Assert.Equal(TipoError.Invalido, (await servicio.CrearAsync(Datos("Externo", proveedor: new string('a', 101)))).Error);
            Assert.Equal(TipoError.Invalido, (await servicio.CrearAsync(Datos("Externo", proveedor: "ACME", contacto: new string('b', 101)))).Error);
            Assert.True((await servicio.CrearAsync(Datos("Externo", proveedor: new string('a', 100), contacto: new string('b', 100)))).Exito);
        }

        [Fact]
        public async Task UnaInternaIgnoraElContactoDelProveedor()
        {
            var (servicio, contexto) = PrepararCrear();

            Assert.True((await servicio.CrearAsync(Datos(tecnico: Tecnico5, proveedor: "ACME", contacto: "981 555 0100"))).Exito);

            var orden = contexto.OrdenesDeTrabajo.AsNoTracking().Single(o => o.Folio_Solicitud == "SOL-26-100");
            Assert.Null(orden.ProveedorExterno);
            Assert.Null(orden.ContactoProveedor);
        }

        [Fact]
        public async Task ElTipoDeServicioDebeExistirYEstarActivo()
        {
            var (servicio, contexto) = PrepararCrear();
            contexto.TiposDeServicio.Add(new TipoServicio { Id = 2, Nombre = "Viejo", Activo = false });
            contexto.SaveChanges();

            Assert.Equal(TipoError.Invalido, (await servicio.CrearAsync(Datos(tipoServicio: 99))).Error);
            Assert.Equal(TipoError.Invalido, (await servicio.CrearAsync(Datos(tipoServicio: 2))).Error);
        }

        [Fact]
        public async Task LaSolicitudDebeExistir()
        {
            var (servicio, _) = PrepararCrear();

            Assert.Equal(TipoError.NoEncontrado, (await servicio.CrearAsync(Datos(folio: "SOL-26-999"))).Error);
        }

        [Theory]
        [InlineData(EstadoSolicitud.Pendiente)]
        [InlineData(EstadoSolicitud.Rechazada)]
        public async Task SoloSeGeneranOrdenesDeSolicitudesAceptadas(EstadoSolicitud estado)
        {
            var (servicio, contexto) = PrepararCrear(estado: estado);

            Assert.Equal(TipoError.Conflicto, (await servicio.CrearAsync(Datos())).Error);
            Assert.Empty(contexto.OrdenesDeTrabajo);
        }

        [Fact]
        public async Task UnaSolicitudNoTieneDosOrdenes()
        {
            var (servicio, contexto) = PrepararCrear(conOrden: true);

            Assert.Equal(TipoError.Conflicto, (await servicio.CrearAsync(Datos())).Error);
            Assert.Single(contexto.OrdenesDeTrabajo);
        }

        [Fact]
        public async Task LasSolicitudesAceptadasSinOrdenSonLasQueSeOfrecen()
        {
            var (servicio, _) = PrepararCrear();

            var lista = await servicio.ListarSolicitudesSinOrdenAsync();

            Assert.Equal("SOL-26-100", Assert.Single(lista).Folio);
        }

        [Fact]
        public async Task UnaSolicitudQueYaTieneOrdenNoSeOfrece()
        {
            var (servicio, _) = PrepararCrear(conOrden: true);

            Assert.Empty(await servicio.ListarSolicitudesSinOrdenAsync());
        }
    }
}
