using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using SistemaSolicitudesApplication.Common;
using SistemaSolicitudesApplication.Common.Interfaces;
using SistemaSolicitudesApplication.Ordenes;
using SistemaSolicitudesCore.Entidades.Auditoria;
using SistemaSolicitudesCore.Entidades.Ordenes;
using SistemaSolicitudesCore.Entidades.Usuarios;
using SistemaSolicitudesInfrastructure.Data;
using System.Security.Cryptography;

namespace SistemaSolicitudes.Tests.Application
{
    public class DictamenServiceTests
    {
        private const int NumControl = 1;
        private const int AdminId = 1, JefeId = 2, SubdirId = 3, TecnicoId = 5, OtroTecnicoId = 8;
        private static readonly DateTime Ahora = RelojDePrueba.Ahora;

        private static DictamenService Servicio(AplicacionDbContext contexto, AlmacenDePrueba almacen, string? rol, int? id) =>
            new(contexto, new RelojDePrueba(), new UsuarioDePrueba(id, rol), almacen, NullLogger<DictamenService>.Instance);

        // Una orden interna del TecnicoId en el estado pedido y un servicio que actúa como el usuario dado
        private static (DictamenService Servicio, ContextoQueFalla Contexto, AlmacenDePrueba Almacen) Preparar(
            string? rol = Rol.Tecnico, int? usuarioId = TecnicoId, EstadoOrden estado = EstadoOrden.EnDiagnostico,
            AutorizacionOrden autorizacion = AutorizacionOrden.NoRequiere, int? tecnicoAsignado = TecnicoId)
        {
            var contexto = new ContextoQueFalla(BaseDePrueba.Opciones());
            foreach (var (id, nombre) in new[] { (AdminId, "Admin"), (JefeId, "Jefe"), (SubdirId, "Subdir"), (TecnicoId, "Tecnico"), (OtroTecnicoId, "Otro") })
                contexto.Usuarios.Add(new Usuario { Id = id, Nombre = nombre, Apellido = "Prueba", FechaCreacion = Ahora });
            contexto.OrdenesDeTrabajo.Add(new OrdenDePrueba
            {
                Num_control = NumControl,
                Folio_Solicitud = "SOL-26-001",
                TipoServicioId = 1,
                TecnicoIdAsignado = tecnicoAsignado,
                FechaRealizacion = Ahora,
                TrabajoARealizar = "Reparar el aire",
                Estado = estado,
                Autorizacion = autorizacion
            });
            contexto.SaveChanges();

            var almacen = new AlmacenDePrueba();
            return (Servicio(contexto, almacen, rol, usuarioId), contexto, almacen);
        }

        private static EmitirDictamenDto Datos(bool requiereCompra = false, decimal? costo = null, int dias = 3,
            string? descripcion = "Compresor sin gas", string? refacciones = null) => new()
        {
            Descripcion = descripcion!,
            RequiereCompra = requiereCompra,
            CostoEstimado = costo,
            Refacciones = refacciones,
            DiasEstimados = dias
        };

        private static IReadOnlyList<byte[]> Fotos(int cantidad = 1) =>
            Enumerable.Range(0, cantidad).Select(_ => ArchivosDePrueba.Jpg()).ToList();

        private static OrdenDeTrabajo Orden(AplicacionDbContext contexto) =>
            contexto.OrdenesDeTrabajo.AsNoTracking().Single(o => o.Num_control == NumControl);

        // Nada se guardó: ni dictamen, ni fotos, ni archivos, ni cambios en la orden
        private static void NadaCambio(AplicacionDbContext contexto, AlmacenDePrueba almacen, EstadoOrden estado = EstadoOrden.EnDiagnostico)
        {
            Assert.Empty(contexto.Dictamenes);
            Assert.Empty(contexto.EvidenciasDictamen);
            Assert.Empty(almacen.Archivos);
            Assert.Equal(estado, Orden(contexto).Estado);
            Assert.Null(Orden(contexto).DiasEstimados);
        }

        // ---------- IniciarDiagnostico ----------

        [Fact]
        public async Task IniciarDiagnosticoPasaDeAsignadaAEnDiagnosticoYLoRegistra()
        {
            var (servicio, contexto, _) = Preparar(estado: EstadoOrden.Asignada);

            Assert.True((await servicio.IniciarDiagnosticoAsync(NumControl)).Exito);

            Assert.Equal(EstadoOrden.EnDiagnostico, Orden(contexto).Estado);
            var registro = Assert.Single(contexto.Bitacora);
            Assert.Equal(AccionBitacora.DiagnosticoIniciado, registro.Accion);
            Assert.Equal(TecnicoId, registro.UsuarioId);
            Assert.Equal(Ahora, registro.Fecha);
        }

        [Fact]
        public async Task IniciarDiagnosticoSinSesionConIdEsNoAutorizado()
        {
            var (servicio, contexto, _) = Preparar(estado: EstadoOrden.Asignada, usuarioId: null);

            Assert.Equal(TipoError.NoAutorizado, (await servicio.IniciarDiagnosticoAsync(NumControl)).Error);
            Assert.Equal(EstadoOrden.Asignada, Orden(contexto).Estado);
        }

        [Theory]
        [InlineData(Rol.JefeEjecutor)]
        [InlineData(Rol.SuperAdmin)]
        [InlineData(Rol.Solicitante)]
        public async Task IniciarDiagnosticoEsSoloDelTecnico(string rol)
        {
            var (servicio, contexto, _) = Preparar(rol, IdDeRol(rol), EstadoOrden.Asignada);

            Assert.Equal(TipoError.Prohibido, (await servicio.IniciarDiagnosticoAsync(NumControl)).Error);
            Assert.Equal(EstadoOrden.Asignada, Orden(contexto).Estado);
        }

        private static int IdDeRol(string rol) => rol switch { Rol.SuperAdmin => AdminId, Rol.JefeEjecutor => JefeId, _ => 6 };

        [Fact]
        public async Task UnTecnicoNoEncuentraLaOrdenDeOtro()
        {
            var (servicio, contexto, _) = Preparar(usuarioId: OtroTecnicoId, estado: EstadoOrden.Asignada);

            Assert.Equal(TipoError.NoEncontrado, (await servicio.IniciarDiagnosticoAsync(NumControl)).Error);
            Assert.Equal(EstadoOrden.Asignada, Orden(contexto).Estado);
        }

        [Fact]
        public async Task IniciarDiagnosticoDeUnaOrdenQueNoExisteEsNoEncontrado()
        {
            var (servicio, _, _) = Preparar(estado: EstadoOrden.Asignada);

            Assert.Equal(TipoError.NoEncontrado, (await servicio.IniciarDiagnosticoAsync(99)).Error);
        }

        [Theory]
        [InlineData(EstadoOrden.PorAsignar)]
        [InlineData(EstadoOrden.EnDiagnostico)]
        [InlineData(EstadoOrden.EnProceso)]
        [InlineData(EstadoOrden.Cancelada)]
        public async Task IniciarDiagnosticoSoloEnUnaOrdenAsignada(EstadoOrden estado)
        {
            var (servicio, contexto, _) = Preparar(estado: estado);

            Assert.Equal(TipoError.Conflicto, (await servicio.IniciarDiagnosticoAsync(NumControl)).Error);
            Assert.Equal(estado, Orden(contexto).Estado);
            Assert.Empty(contexto.Bitacora);
        }

        [Fact]
        public async Task SiLaReasignaronMientrasTantoIniciarDiagnosticoEsConflicto()
        {
            var (servicio, contexto, _) = Preparar(estado: EstadoOrden.Asignada);
            contexto.Falla = new DbUpdateConcurrencyException("reasignada");

            var resultado = await servicio.IniciarDiagnosticoAsync(NumControl);

            Assert.Equal(TipoError.Conflicto, resultado.Error);
            Assert.Contains("cambió", resultado.Mensaje);
        }

        // ---------- EmitirDictamen: camino A (sin compra) ----------

        [Fact]
        public async Task SinCompraElDictamenSeGuardaConSusFotosYLaOrdenPasaAEnProceso()
        {
            var (servicio, contexto, almacen) = Preparar();
            var foto = ArchivosDePrueba.Jpg();

            var resultado = await servicio.EmitirDictamenAsync(NumControl, Datos(costo: 999m, descripcion: "  Compresor sin gas  "), [foto]);

            Assert.True(resultado.Exito);
            var orden = Orden(contexto);
            Assert.Equal(EstadoOrden.EnProceso, orden.Estado);
            Assert.Equal(AutorizacionOrden.NoRequiere, orden.Autorizacion);
            Assert.Equal(3, orden.DiasEstimados);

            var dictamen = contexto.Dictamenes.AsNoTracking().Single();
            Assert.Equal("Compresor sin gas", dictamen.Descripcion);
            Assert.False(dictamen.RequiereCompra);
            Assert.Null(dictamen.CostoEstimado);
            Assert.Equal(TecnicoId, dictamen.TecnicoId);
            Assert.Equal(Ahora, dictamen.Fecha);

            var evidencia = contexto.EvidenciasDictamen.AsNoTracking().Single();
            Assert.Equal("image/jpeg", evidencia.TipoContenido);
            Assert.Equal(foto.Length, evidencia.Tamano);
            Assert.Equal(Convert.ToHexString(SHA256.HashData(foto)).ToLowerInvariant(), evidencia.HashSha256);
            Assert.Equal(foto, almacen.Archivos[evidencia.NombreArchivo]);

            var registro = Assert.Single(contexto.Bitacora);
            Assert.Equal(AccionBitacora.DictamenEmitido, registro.Accion);
            Assert.Equal("Sin compra; 3 día(s); 1 foto(s).", registro.Detalle);
        }

        [Fact]
        public async Task ElResultadoDevuelveElDictamenConElTecnicoYLasFotos()
        {
            var (servicio, _, _) = Preparar();

            var dto = (await servicio.EmitirDictamenAsync(NumControl, Datos(), Fotos(2))).Valor!;

            Assert.Equal(NumControl, dto.NumControl);
            Assert.Equal("Tecnico Prueba", dto.Tecnico);
            Assert.Equal(3, dto.DiasEstimados);
            Assert.Equal(2, dto.Fotos.Count);
            Assert.All(dto.Fotos, f => Assert.Equal(64, f.HashSha256.Length));
        }

        // ---------- EmitirDictamen: camino B (con compra) ----------

        [Fact]
        public async Task ConCompraLaOrdenSeQuedaEnDiagnosticoYLaAutorizacionEmpiezaEnPorValidar()
        {
            var (servicio, contexto, _) = Preparar();

            var resultado = await servicio.EmitirDictamenAsync(NumControl,
                Datos(requiereCompra: true, costo: 1500.50m, dias: 5, refacciones: "  Compresor nuevo  "), Fotos(3));

            Assert.True(resultado.Exito);
            var orden = Orden(contexto);
            Assert.Equal(EstadoOrden.EnDiagnostico, orden.Estado);
            Assert.Equal(AutorizacionOrden.PorValidar, orden.Autorizacion);
            Assert.Equal(5, orden.DiasEstimados);

            var dictamen = contexto.Dictamenes.AsNoTracking().Single();
            Assert.True(dictamen.RequiereCompra);
            Assert.Equal(1500.50m, dictamen.CostoEstimado);
            Assert.Equal("Compresor nuevo", dictamen.Refacciones);
            Assert.Equal(3, contexto.EvidenciasDictamen.Count());
            Assert.Equal("Requiere compra; 5 día(s); 3 foto(s).", Assert.Single(contexto.Bitacora).Detalle);
        }

        [Fact]
        public async Task SeAceptanDeUnaASeisFotosYElCostoMaximo()
        {
            var (servicio, contexto, almacen) = Preparar();

            Assert.True((await servicio.EmitirDictamenAsync(NumControl, Datos(true, 99_999_999.99m), Fotos(6))).Exito);

            Assert.Equal(6, contexto.EvidenciasDictamen.Count());
            Assert.Equal(6, almacen.Archivos.Count);
            Assert.Equal(99_999_999.99m, contexto.Dictamenes.AsNoTracking().Single().CostoEstimado);
        }

        // ---------- EmitirDictamen: datos inválidos ----------

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("    ")]
        public async Task LaDescripcionEsObligatoria(string? descripcion)
        {
            var (servicio, contexto, almacen) = Preparar();

            Assert.Equal(TipoError.Invalido, (await servicio.EmitirDictamenAsync(NumControl, Datos(descripcion: descripcion), Fotos())).Error);
            NadaCambio(contexto, almacen);
        }

        [Fact]
        public async Task LaDescripcionDe1000CaracteresSeAceptaYLaDe1001No()
        {
            var (servicio, contexto, almacen) = Preparar();

            Assert.Equal(TipoError.Invalido,
                (await servicio.EmitirDictamenAsync(NumControl, Datos(descripcion: new string('a', 1001)), Fotos())).Error);
            NadaCambio(contexto, almacen);
            Assert.True((await servicio.EmitirDictamenAsync(NumControl, Datos(descripcion: new string('a', 1000)), Fotos())).Exito);
        }

        [Fact]
        public async Task LasRefaccionesNoPasanDe500Caracteres()
        {
            var (servicio, contexto, almacen) = Preparar();

            var resultado = await servicio.EmitirDictamenAsync(NumControl, Datos(true, 100m, refacciones: new string('r', 501)), Fotos());

            Assert.Equal(TipoError.Invalido, resultado.Error);
            NadaCambio(contexto, almacen);
        }

        [Theory]
        [InlineData(0)]
        [InlineData(-1)]
        [InlineData(366)]
        public async Task LosDiasEstimadosVanDe1A365(int dias)
        {
            var (servicio, contexto, almacen) = Preparar();

            Assert.Equal(TipoError.Invalido, (await servicio.EmitirDictamenAsync(NumControl, Datos(dias: dias), Fotos())).Error);
            NadaCambio(contexto, almacen);
        }

        [Theory]
        [InlineData(1)]
        [InlineData(365)]
        public async Task LosLimitesDeDiasSeAceptan(int dias)
        {
            var (servicio, contexto, _) = Preparar();

            Assert.True((await servicio.EmitirDictamenAsync(NumControl, Datos(dias: dias), Fotos())).Exito);
            Assert.Equal(dias, Orden(contexto).DiasEstimados);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("0")]
        [InlineData("-5")]
        [InlineData("1500.505")]
        [InlineData("100000000")]
        public async Task ConCompraElCostoDebeSerMayorACeroConDosDecimalesYBajoElTope(string? costo)
        {
            var (servicio, contexto, almacen) = Preparar();
            decimal? valor = costo is null ? null : decimal.Parse(costo, System.Globalization.CultureInfo.InvariantCulture);

            var resultado = await servicio.EmitirDictamenAsync(NumControl, Datos(requiereCompra: true, costo: valor), Fotos());

            Assert.Equal(TipoError.Invalido, resultado.Error);
            NadaCambio(contexto, almacen);
        }

        // ---------- EmitirDictamen: fotos ----------

        [Fact]
        public async Task SinFotosSeRechaza()
        {
            var (servicio, contexto, almacen) = Preparar();

            Assert.Equal(TipoError.Invalido, (await servicio.EmitirDictamenAsync(NumControl, Datos(), [])).Error);
            NadaCambio(contexto, almacen);
        }

        [Fact]
        public async Task ConSieteFotosSeRechaza()
        {
            var (servicio, contexto, almacen) = Preparar();

            Assert.Equal(TipoError.Invalido, (await servicio.EmitirDictamenAsync(NumControl, Datos(), Fotos(7))).Error);
            NadaCambio(contexto, almacen);
        }

        [Fact]
        public async Task UnaFotoVaciaSeRechazaSinGuardarLasDemas()
        {
            var (servicio, contexto, almacen) = Preparar();

            Assert.Equal(TipoError.Invalido, (await servicio.EmitirDictamenAsync(NumControl, Datos(), [ArchivosDePrueba.Jpg(), []])).Error);
            NadaCambio(contexto, almacen);
        }

        [Fact]
        public async Task UnaFotoDeMasDe5MbSeRechaza()
        {
            var (servicio, contexto, almacen) = Preparar();

            var resultado = await servicio.EmitirDictamenAsync(NumControl, Datos(), [new byte[Dictamen.MaximoBytesPorFoto + 1]]);

            Assert.Equal(TipoError.Invalido, resultado.Error);
            NadaCambio(contexto, almacen);
        }

        [Fact]
        public async Task UnaFotoDeExactamente5MbSeAcepta()
        {
            var (servicio, contexto, _) = Preparar();
            var foto = new byte[Dictamen.MaximoBytesPorFoto];
            foto[0] = 0xFF; foto[1] = 0xD8; foto[2] = 0xFF;
            foto[^2] = 0xFF; foto[^1] = 0xD9;

            Assert.True((await servicio.EmitirDictamenAsync(NumControl, Datos(), [foto])).Exito);
            Assert.Equal(Dictamen.MaximoBytesPorFoto, contexto.EvidenciasDictamen.AsNoTracking().Single().Tamano);
        }

        [Theory]
        [InlineData("html")]
        [InlineData("pdf")]
        [InlineData("texto")]
        public async Task UnArchivoQueNoEsJpgNiPngSeRechazaPorSuContenido(string tipo)
        {
            var (servicio, contexto, almacen) = Preparar();
            byte[] falso = tipo switch
            {
                "html" => ArchivosDePrueba.Html(),
                "pdf" => ArchivosDePrueba.Pdf(),
                _ => "esto no es una imagen"u8.ToArray()
            };

            var resultado = await servicio.EmitirDictamenAsync(NumControl, Datos(), [ArchivosDePrueba.Jpg(), falso]);

            Assert.Equal(TipoError.Invalido, resultado.Error);
            NadaCambio(contexto, almacen);
        }

        [Fact]
        public async Task UnaFotoPngSeAcepta()
        {
            var (servicio, contexto, _) = Preparar();

            Assert.True((await servicio.EmitirDictamenAsync(NumControl, Datos(), [ArchivosDePrueba.Png()])).Exito);
            Assert.Equal("image/png", contexto.EvidenciasDictamen.AsNoTracking().Single().TipoContenido);
        }

        // ---------- EmitirDictamen: permisos y estado ----------

        [Fact]
        public async Task EmitirSinSesionConIdEsNoAutorizado()
        {
            var (servicio, contexto, almacen) = Preparar(usuarioId: null);

            Assert.Equal(TipoError.NoAutorizado, (await servicio.EmitirDictamenAsync(NumControl, Datos(), Fotos())).Error);
            NadaCambio(contexto, almacen);
        }

        [Theory]
        [InlineData(Rol.JefeEjecutor)]
        [InlineData(Rol.SuperAdmin)]
        [InlineData(Rol.Finanzas)]
        public async Task SoloUnTecnicoPuedeEmitirElDictamen(string rol)
        {
            var (servicio, contexto, almacen) = Preparar(rol, IdDeRol(rol));

            Assert.Equal(TipoError.Prohibido, (await servicio.EmitirDictamenAsync(NumControl, Datos(), Fotos())).Error);
            NadaCambio(contexto, almacen);
        }

        [Fact]
        public async Task UnTecnicoNoPuedeEmitirElDictamenDeLaOrdenDeOtro()
        {
            var (servicio, contexto, almacen) = Preparar(usuarioId: OtroTecnicoId);

            Assert.Equal(TipoError.NoEncontrado, (await servicio.EmitirDictamenAsync(NumControl, Datos(), Fotos())).Error);
            NadaCambio(contexto, almacen);
        }

        [Theory]
        [InlineData(EstadoOrden.Asignada)]
        [InlineData(EstadoOrden.EnProceso)]
        [InlineData(EstadoOrden.Cancelada)]
        public async Task ElDictamenSoloSeEmiteDuranteElDiagnostico(EstadoOrden estado)
        {
            var (servicio, contexto, almacen) = Preparar(estado: estado);

            Assert.Equal(TipoError.Conflicto, (await servicio.EmitirDictamenAsync(NumControl, Datos(), Fotos())).Error);
            NadaCambio(contexto, almacen, estado);
        }

        [Fact]
        public async Task UnDictamenNoSeReemplaza()
        {
            var (servicio, contexto, almacen) = Preparar();
            Assert.True((await servicio.EmitirDictamenAsync(NumControl, Datos(true, 100m), Fotos())).Exito);
            var archivosAntes = almacen.Archivos.Count;

            var segundo = await servicio.EmitirDictamenAsync(NumControl, Datos(true, 200m), Fotos());

            Assert.Equal(TipoError.Conflicto, segundo.Error);
            Assert.Equal(100m, contexto.Dictamenes.AsNoTracking().Single().CostoEstimado);
            Assert.Equal(archivosAntes, almacen.Archivos.Count);
        }

        [Fact]
        public async Task PuedeEmitirDictamenRevisaLoMismoSinLeerFotos()
        {
            var (servicio, _, _) = Preparar();
            var (otroRol, _, _) = Preparar(Rol.JefeEjecutor, JefeId);
            var (ajeno, _, _) = Preparar(usuarioId: OtroTecnicoId);
            var (asignada, _, _) = Preparar(estado: EstadoOrden.Asignada);

            Assert.True((await servicio.PuedeEmitirDictamenAsync(NumControl)).Exito);
            Assert.Equal(TipoError.Prohibido, (await otroRol.PuedeEmitirDictamenAsync(NumControl)).Error);
            Assert.Equal(TipoError.NoEncontrado, (await ajeno.PuedeEmitirDictamenAsync(NumControl)).Error);
            Assert.Equal(TipoError.Conflicto, (await asignada.PuedeEmitirDictamenAsync(NumControl)).Error);
        }

        // ---------- EmitirDictamen: fallas al guardar ----------

        [Fact]
        public async Task SiFallaLaBaseSeDescartanLosArchivosYLaOrdenNoCambia()
        {
            var (servicio, contexto, almacen) = Preparar();
            contexto.Falla = new DbUpdateException("tiempo agotado");

            var resultado = await servicio.EmitirDictamenAsync(NumControl, Datos(), Fotos(3));

            Assert.Equal(TipoError.Conflicto, resultado.Error);
            Assert.Empty(almacen.Archivos);
            contexto.Falla = null;
            contexto.ChangeTracker.Clear();
            NadaCambio(contexto, almacen);
        }

        [Fact]
        public async Task SiOtraPeticionMovioLaOrdenEsConflictoYSeDescartanLosArchivos()
        {
            var (servicio, contexto, almacen) = Preparar();
            contexto.Falla = new DbUpdateConcurrencyException("la orden cambió");

            var resultado = await servicio.EmitirDictamenAsync(NumControl, Datos(), Fotos(2));

            Assert.Equal(TipoError.Conflicto, resultado.Error);
            Assert.Contains("cambió", resultado.Mensaje);
            Assert.Empty(almacen.Archivos);
        }

        [Fact]
        public async Task SiOtraPeticionYaEmitioElDictamenElMensajeLoDice()
        {
            var (servicio, contexto, almacen) = Preparar();
            contexto.Falla = new LlaveDuplicadaException("duplicado", new Exception());

            var resultado = await servicio.EmitirDictamenAsync(NumControl, Datos(), Fotos());

            Assert.Equal(TipoError.Conflicto, resultado.Error);
            Assert.Contains("ya tiene dictamen", resultado.Mensaje);
            Assert.Empty(almacen.Archivos);
        }

        [Fact]
        public async Task UnErrorInesperadoSePropagaPeroNoDejaArchivosHuerfanos()
        {
            var (servicio, contexto, almacen) = Preparar();
            contexto.Falla = new InvalidOperationException("inesperado");

            await Assert.ThrowsAsync<InvalidOperationException>(() => servicio.EmitirDictamenAsync(NumControl, Datos(), Fotos(2)));

            Assert.Empty(almacen.Archivos);
        }

        // ---------- ObtenerAsync y AbrirFotoAsync ----------

        private static async Task<(DictamenService Servicio, ContextoQueFalla Contexto, AlmacenDePrueba Almacen)> ConDictamen(
            string rol = Rol.Tecnico, int id = TecnicoId)
        {
            var (tecnico, contexto, almacen) = Preparar();
            Assert.True((await tecnico.EmitirDictamenAsync(NumControl, Datos(true, 1500.50m), Fotos(2))).Exito);
            return (Servicio(contexto, almacen, rol, id), contexto, almacen);
        }

        [Fact]
        public async Task ObtenerDevuelveElDictamenAlTecnicoYAlJefe()
        {
            var (tecnico, _, _) = await ConDictamen();
            var (jefe, _, _) = await ConDictamen(Rol.JefeEjecutor, JefeId);

            var dto = (await tecnico.ObtenerAsync(NumControl)).Valor!;
            Assert.Equal("Compresor sin gas", dto.Descripcion);
            Assert.Equal(1500.50m, dto.CostoEstimado);
            Assert.True(dto.RequiereCompra);
            Assert.Equal(2, dto.Fotos.Count);
            Assert.True((await jefe.ObtenerAsync(NumControl)).Exito);
        }

        [Fact]
        public async Task ObtenerDeUnaOrdenSinDictamenEsNoEncontrado()
        {
            var (servicio, _, _) = Preparar();

            Assert.Equal(TipoError.NoEncontrado, (await servicio.ObtenerAsync(NumControl)).Error);
        }

        [Fact]
        public async Task UnTecnicoAjenoNoVeElDictamen()
        {
            var (_, contexto, almacen) = await ConDictamen();

            Assert.Equal(TipoError.NoEncontrado, (await Servicio(contexto, almacen, Rol.Tecnico, OtroTecnicoId).ObtenerAsync(NumControl)).Error);
        }

        [Fact]
        public async Task ElSubdirectorVeElDictamenSoloCuandoLaOrdenLlegaASuPaso()
        {
            var (_, contexto, almacen) = await ConDictamen();
            var subdir = Servicio(contexto, almacen, Rol.SubdirAdmin, SubdirId);

            // Recién emitido: la autorización está en PorValidar y el subdirector no la ve
            Assert.Equal(TipoError.NoEncontrado, (await subdir.ObtenerAsync(NumControl)).Error);

            var orden = await contexto.OrdenesDeTrabajo.SingleAsync();
            orden.AvanzarAutorizacion(AutorizacionOrden.PorValidar, AutorizacionOrden.PorVoBo);
            await contexto.SaveChangesAsync();

            Assert.True((await subdir.ObtenerAsync(NumControl)).Exito);
        }

        [Fact]
        public async Task AbrirFotoDevuelveElArchivoConSuTipo()
        {
            var (servicio, contexto, almacen) = await ConDictamen();
            var evidencia = contexto.EvidenciasDictamen.AsNoTracking().First();

            var resultado = await servicio.AbrirFotoAsync(NumControl, evidencia.Id);

            Assert.True(resultado.Exito);
            Assert.Equal("image/jpeg", resultado.Valor!.TipoContenido);
            using var memoria = new MemoryStream();
            await resultado.Valor.Contenido.CopyToAsync(memoria);
            Assert.Equal(almacen.Archivos[evidencia.NombreArchivo], memoria.ToArray());
        }

        [Fact]
        public async Task AbrirUnaFotoQueNoExisteEsNoEncontrado()
        {
            var (servicio, _, _) = await ConDictamen();

            Assert.Equal(TipoError.NoEncontrado, (await servicio.AbrirFotoAsync(NumControl, 999)).Error);
        }

        [Fact]
        public async Task AbrirUnaFotoPidiendolaPorOtraOrdenEsNoEncontrado()
        {
            var (servicio, contexto, _) = await ConDictamen();
            var evidencia = contexto.EvidenciasDictamen.AsNoTracking().First();

            Assert.Equal(TipoError.NoEncontrado, (await servicio.AbrirFotoAsync(77, evidencia.Id)).Error);
        }

        [Fact]
        public async Task UnTecnicoAjenoNoAbreLasFotos()
        {
            var (_, contexto, almacen) = await ConDictamen();
            var evidencia = contexto.EvidenciasDictamen.AsNoTracking().First();

            var resultado = await Servicio(contexto, almacen, Rol.Tecnico, OtroTecnicoId).AbrirFotoAsync(NumControl, evidencia.Id);

            Assert.Equal(TipoError.NoEncontrado, resultado.Error);
        }

        [Fact]
        public async Task SiFaltaElArchivoEnElAlmacenAbrirLaFotoEsNoEncontrado()
        {
            var (servicio, contexto, almacen) = await ConDictamen();
            var evidencia = contexto.EvidenciasDictamen.AsNoTracking().First();
            almacen.Archivos.Remove(evidencia.NombreArchivo);

            var resultado = await servicio.AbrirFotoAsync(NumControl, evidencia.Id);

            Assert.Equal(TipoError.NoEncontrado, resultado.Error);
            Assert.Contains("almacén", resultado.Mensaje);
        }
    }
}
