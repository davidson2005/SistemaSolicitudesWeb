# Compras recibidas y reportes por edificio y lugar: plan de implementación

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Registrar las compras que llegan al almacén (varias partidas que suben existencias y piezas, con su movimiento ligado) y filtrar los reportes por edificio y lugar.

**Architecture:** Entidades nuevas `Compra` y `CompraPartida`, de solo creación y protegidas por triggers. `MovimientoInventario` gana `CompraId`. `CompraService` aplica cada partida con `Material.Recibir` o `Herramienta.AgregarPiezas` en una transacción. `ComprasController` expone registrar, lista y detalle. `FiltroReporte` gana `EdificioId` y `LugarId`.

**Tech Stack:** .NET 10, EF Core 10 (SQL Server), ASP.NET Core API, xUnit con base en memoria, SQL Server local para la verificación.

**Spec:** `docs/superpowers/specs/2026-12-08-compras-recibidas-design.md`

## Global Constraints

- Sin pantallas web en este tramo: solo API, más `Compras` en `RutaProxy.Permitidos`.
- `Compra`, `CompraPartida` y los movimientos no se editan ni se borran: triggers INSTEAD OF UPDATE, DELETE, con las FK en `Restrict` (nunca cascada) y DENY en `docs\permisos-cuenta-api.sql`.
- Topes: de 1 a 50 partidas; cantidad de 1 a 1 000 000 en materiales; en herramientas, la cantidad más las piezas existentes no pasa de 100 000 (`MaximoPiezas` de `HerramientaService`).
- Textos: `Proveedor` 100, `NumeroFactura` 30 (obligatorios, sin espacios sobrantes), `NumeroOrdenCompra` 30 y `Observaciones` 300 (opcionales). `CostoUnitario` decimal(12,2), opcional, mayor que 0.
- `FechaRecepcion` es solo fecha: no futura y no anterior a 365 días.
- Roles: registra y consulta `Rol.RegistranCompras = SuperAdmin + JefeEjecutor`. Las entradas sueltas siguen solo con el SUPER_ADMIN.
- Una compra repetida (mismo proveedor y factura) responde 409. La crea un índice único `IX_Compras_Proveedor_NumeroFactura`.
- Las respuestas de éxito siguen el patrón de la API (`ComoRespuesta`, 200 con el cuerpo).
- Mensajes en español. Commits sin `Co-Authored-By`, sin `.vscode/` ni `Scripts/crear-perfil-vscode.ps1`. Parar los servidores de David antes de compilar y avisarle.
- Context7 antes de código de EF Core nuevo: triggers con `HasTrigger`, CHECK compuesto e índice único.

## Review Focus

1. **Dos compras a la vez sobre el mismo material:** una suma y la otra recibe 409, sin pérdidas. Lo cubre `UnConflictoDeConcurrenciaNoGuardaNada` (Task 3) en memoria y la verificación de la Task 6 contra SQL Server.
2. **Una partida inválida entre varias válidas:** nada queda aplicado, ni existencias ni movimientos ni bitácora. Lo cubre `UnaPartidaInvalidaNoAplicaNinguna` (Task 3) y la Task 6.
3. **La misma factura con otras mayúsculas o espacios:** se considera repetida. Lo cubre `LaMismaFacturaDelMismoProveedorEsConflicto` (Task 3), con " a-1 " contra "A-1".
4. **Herramienta con número de serie o dada de baja en una partida:** 400 y nada aplicado. Task 3.
5. **Filtrar el reporte con un lugar de otro edificio:** 400. Solo con el lugar (sin edificio), filtra por ese lugar. Task 5.

---

### Task 1: Herramientas sin número de serie con 0 piezas

**Files:**
- Modify: `SistemaSolicitudesCore/Entidades/Inventario/Herramienta.cs` (`Crear`)
- Modify: `SistemaSolicitudesApplication/Inventario/HerramientaService.cs` (`CrearAsync`, mensaje de la cantidad)
- Test: `SistemaSolicitudes.Tests/Application/InventarioServiceTests.cs` y el archivo de Core donde se prueba `Herramienta.Crear` (`SistemaSolicitudes.Tests/Core/PrestamosYUsuarioTests.cs` o el que lo contenga)

**Interfaces:**
- Produces: `Herramienta.Crear(..., int cantidad, ...)` acepta `cantidad == 0` sin número de serie y no deja movimiento. Con número de serie exige 1.

- [ ] **Step 1: Pruebas que fallan:**
  - Core `CrearSinSerieConCeroPiezasNoDejaMovimiento`: `Crear(..., numeroSerie: null, cantidad: 0, ...)` da `Cantidad == 0` y `Movimientos` vacío.
  - Core `CrearConSerieSigueExigiendoUnaPieza`: con serie y cantidad 0, `ArgumentException`.
  - Application `UnaHerramientaSinSerieSePuedeDarDeAltaSinPiezas`: `CrearAsync` con `Cantidad = 0` y sin serie tiene éxito, con 0 piezas, 0 movimientos y la bitácora "x 0".
  - En la teoría de validaciones existente (línea ~144): `Cantidad = 0` pasa a válido. Se cambia por `d.Cantidad = -1` (inválido) y se agrega `{ d.Cantidad = 0; d.NumeroSerie = "SN-0"; }` (inválido).
- [ ] **Step 2:** Correr `--filter "FullyQualifiedName~InventarioServiceTests|FullyQualifiedName~Core"`: fallan las nuevas.
- [ ] **Step 3:** Implementar:
  - `Crear`: `cantidad < 0` lanza; con serie, `cantidad != 1` lanza; registra la entrada solo si `cantidad > 0`.
  - `CrearAsync`: rechaza `< 0` con "La cantidad no puede ser negativa.". El caso con serie lo cubre `ValidarAsync`; comprobar que su regla rechaza serie con cantidad 0.
- [ ] **Step 4:** Esas pruebas pasan.
- [ ] **Step 5:** Commit `Inventario: una herramienta sin número de serie se da de alta sin piezas (llegan con la compra)`.

### Task 2: Entidades `Compra` y `CompraPartida`, `MovimientoInventario.CompraId` y migración

**Files:**
- Create: `SistemaSolicitudesCore/Entidades/Inventario/Compra.cs` (con `CompraPartida` en el mismo archivo, como `Dictamen` con `EvidenciaDictamen`)
- Modify: `SistemaSolicitudesCore/Entidades/Inventario/MovimientoInventario.cs` (`CompraId`, `Compra`, ambos con setter privado)
- Create: `SistemaSolicitudesInfrastructure/Data/Configuraciones/Inventario/CompraConfiguracion.cs`
- Modify: `MovimientoInventarioConfiguracion.cs`, `IAplicacionDbContext.cs`, `AplicacionDbContext.cs` (`Compras`, `CompraPartidas`)
- Create: migración `ComprasRecibidas`
- Test: `SistemaSolicitudes.Tests/Core/CompraTests.cs`

**Interfaces:**
- Produces:
  - `record PartidaCompra(int? MaterialId, int? CodHerramientas, int Cantidad, decimal? CostoUnitario)` en Core.
  - `Compra.Crear(DateTime fechaRecepcion, string proveedor, string numeroFactura, string? numeroOrdenCompra, int? numControl, string? observaciones, int usuarioId, DateTime fechaRegistro, IReadOnlyList<PartidaCompra> partidas) : Compra`.
  - `Compra.LigarMovimiento(MovimientoInventario movimiento)`: lo agrega a la colección privada `Movimientos`, y EF llena `CompraId` al guardar.
  - Propiedades `Id`, `FechaRecepcion`, `Proveedor`, `NumeroFactura`, `NumeroOrdenCompra`, `Num_Control`, `Observaciones`, `UsuarioId`, `Usuario`, `FechaRegistro`, `Partidas` y `Movimientos`.
  - `CompraPartida`: `Id`, `CompraId`, `MaterialId`, `Material`, `Cod_Herramientas`, `Herramienta`, `Cantidad` y `CostoUnitario`.
  - `IAplicacionDbContext.Compras` y `.CompraPartidas`.

- [ ] **Step 0: Context7** (EF Core): `HasTrigger`, `HasCheckConstraint`, índice único compuesto y FK `Restrict` de una colección dependiente. Anotar lo consultado.
- [ ] **Step 1: Pruebas que fallan** (`CompraTests`):
  - `CrearGuardaElEncabezadoSinEspaciosYLasPartidas`.
  - `CrearSinPartidasOConMasDe50Falla`.
  - `UnaPartidaConLosDosArticulosOSinNingunoFalla`.
  - `UnaPartidaConCantidadCeroOCostoCeroFalla`.
  - `CrearSinProveedorOSinFacturaFalla`.
  - `LigarMovimientoLoAgregaALaCompra`.
  - Estas son reglas de dominio: `ArgumentException`. Los mensajes amables y los topes de largo los da el servicio en la Task 3.
- [ ] **Step 2:** `dotnet build SistemaSolicitudes.Tests` falla: `Compra` no existe.
- [ ] **Step 3:** Implementar las entidades y `CompraConfiguracion`:
  - Tablas `Compras` y `CompraPartidas`.
  - Largos de los textos; `FechaRecepcion` como `date`; `CostoUnitario` `decimal(12,2)`.
  - `HasIndex(c => new { c.Proveedor, c.NumeroFactura }).IsUnique()`.
  - FK `Restrict` de partidas a compra, de compra a orden y usuario, y de partidas a material y herramienta.
  - CHECK `CK_CompraPartida_Articulo` (exactamente uno, igual que en `MovimientoInventario`), `CK_CompraPartida_Cantidad` (`> 0`) y `CK_CompraPartida_Costo` (`IS NULL OR > 0`).
  - `HasTrigger("TR_Compras_Inmutable")` y `HasTrigger("TR_CompraPartidas_Inmutable")`.
  - En `MovimientoInventarioConfiguracion`: `HasOne(m => m.Compra).WithMany(c => c.Movimientos).HasForeignKey(m => m.CompraId).OnDelete(Restrict)`.
- [ ] **Step 4:** Las pruebas de `CompraTests` pasan.
- [ ] **Step 5:** `dotnet ef migrations add ComprasRecibidas` y recompilar. Agregar a mano en `Up` los dos `CREATE TRIGGER ... INSTEAD OF UPDATE, DELETE` con `THROW` y los códigos siguientes libres (buscar `THROW 500` en `Migrations\`), y sus `DROP TRIGGER` en `Down`. Revisar que la migración solo cree lo esperado y agregue `MovimientosInventario.CompraId`.
- [ ] **Step 6:** Commit `Compras: entidades de compra recibida, partidas y movimiento ligado (migración ComprasRecibidas)`.

### Task 3: Registrar una compra (`CompraService.RegistrarAsync`)

**Files:**
- Create: `SistemaSolicitudesApplication/Inventario/CompraService.cs` y `CompraDtos.cs`
- Modify: `SistemaSolicitudesCore/Entidades/Usuarios/Rol.cs` (`RegistranCompras`), `SistemaSolicitudesCore/Entidades/Auditoria/RegistroBitacora.cs` (`EntidadBitacora.Compra`, `AccionBitacora.CompraRegistrada = "Compra registrada"`), `SistemaSolicitudesApplication/DependencyInjection.cs`
- Test: `SistemaSolicitudes.Tests/Application/CompraServiceTests.cs`

**Interfaces:**
- Consumes: Task 2 (`Compra.Crear`, `LigarMovimiento`, `PartidaCompra`) y Task 1.
- Produces:
  - `ICompraService.RegistrarAsync(RegistrarCompraDto datos) : Task<ResultadoServicio<CompraDetalleDto>>`.
  - `RegistrarCompraDto { DateTime FechaRecepcion; string Proveedor; string NumeroFactura; string? NumeroOrdenCompra; int? NumControl; string? Observaciones; List<PartidaCompraDto> Partidas }`.
  - `PartidaCompraDto { int? MaterialId; int? CodHerramientas; int Cantidad; decimal? CostoUnitario }`.
  - `CompraDetalleDto { int Id; DateTime FechaRecepcion; string Proveedor; string NumeroFactura; string? NumeroOrdenCompra; int? NumControl; string? Observaciones; string RegistradaPor; DateTime FechaRegistro; List<PartidaDetalleDto> Partidas; decimal? Total }`.
  - `PartidaDetalleDto { string Tipo ("Material"|"Herramienta"); int ArticuloId; string Codigo; string Nombre; string? UnidadOMarca; int Cantidad; decimal? CostoUnitario; decimal? Importe }`.

- [ ] **Step 1: Pruebas que fallan** (`CompraServiceTests`, base en memoria con materiales, herramientas y los estados "Activa" y "Dada de baja"):
  - `RegistrarSumaExistenciasYPiezasYDejaMovimientosLigadosYBitacora`: 2 partidas (material +10, herramienta +3). Comprueba los saldos, dos movimientos `Entrada` con `CompraId`, una bitácora `Compra registrada` y el detalle devuelto con el total.
  - `ElJefeEjecutorRegistraYElTecnicoNo`: Tecnico da `Prohibido`.
  - `ValidaElEncabezado`, una aserción por caso:
    - fecha futura, de hace más de 365 días y `default`;
    - proveedor vacío o de 101 caracteres;
    - factura vacía o de 31;
    - orden de compra de 31;
    - observaciones de 301;
    - `NumControl` inexistente o de una orden cancelada.
  - `ValidaLasPartidas`, con su mensaje cada una:
    - 0 o 51 partidas;
    - artículo repetido;
    - partida sin artículo o con los dos;
    - material o herramienta inexistente;
    - cantidad 0 o mayor a 1 000 000;
    - herramienta que pasaría de 100 000 piezas;
    - costo 0 o negativo.
  - `UnaHerramientaConNumeroDeSerieODadaDeBajaSeRechaza`.
  - `UnaPartidaInvalidaNoAplicaNinguna`: la segunda partida es inválida; saldos, movimientos, compras y bitácora sin cambios.
  - `LaMismaFacturaDelMismoProveedorEsConflicto`: la segunda con " a-1 " y el proveedor con otras mayúsculas da `Conflicto`. Mensaje: "Esa factura de ese proveedor ya está registrada (compra N)."
  - `ElChoqueDelIndiceUnicoTambienEsConflicto`: con `ContextoQueFalla` lanzando `LlaveDuplicadaException`.
  - `UnConflictoDeConcurrenciaNoGuardaNada`: `ContextoQueFalla` con `DbUpdateConcurrencyException` da `Conflicto` con "Otra persona cambió el inventario al mismo tiempo. Vuelve a registrar la compra.".
- [ ] **Step 2:** Correr el filtro `CompraServiceTests`: no compila (falta el servicio).
- [ ] **Step 3:** Implementar `RegistrarAsync`:
  1. `AccesoPorRol.ComprobarAsync(..., Rol.RegistranCompras, "Tu rol no registra compras.")`.
  2. Validaciones en el orden de las pruebas.
  3. Revisar la repetida con `Proveedor.ToLower() == x && NumeroFactura.ToLower() == y`.
  4. Cargar con seguimiento los materiales y herramientas de las partidas (con `EstadoActual`).
  5. Crear la compra y aplicar cada partida (`Recibir` o `AgregarPiezas`), llamando `compra.LigarMovimiento(mov)`.
  6. Transacción: guardar, agregar la bitácora con el `Id` y guardar de nuevo, igual que `HerramientaService.CrearAsync`.
  7. `catch LlaveDuplicadaException` y `DbUpdateConcurrencyException` devuelven 409.
  8. Devolver el detalle (Task 4 lo reutiliza: `LeerAsync(int id)` privado).
- [ ] **Step 4:** `CompraServiceTests` pasa.
- [ ] **Step 5:** Commit `Compras: registrar una compra recibida suma existencias y piezas con sus movimientos`.

### Task 4: Consultar compras y `ComprasController`

**Files:**
- Modify: `CompraService.cs` y `CompraDtos.cs`
- Create: `SolicitudesApiWeb/Controllers/ComprasController.cs`
- Modify: `SistemaSolicitudesWeb/Services/Api/RutaProxy.cs` (`"Compras"` en `Permitidos`)
- Test: `CompraServiceTests.cs`, `SistemaSolicitudes.Tests/Controladores/PermisosDeControladoresTests.cs`, `SistemaSolicitudes.Tests/Controladores/ServiciosDePrueba.cs` si el controlador se prueba ahí, `SistemaSolicitudes.Tests/Web/RutaProxyTests.cs`

**Interfaces:**
- Produces:
  - `ICompraService.ListarAsync(FiltroCompras filtro) : Task<ResultadoServicio<PaginaDto<CompraResumenDto>>>`.
  - `ICompraService.ObtenerAsync(int id) : Task<ResultadoServicio<CompraDetalleDto>>`.
  - `FiltroCompras { DateTime? Desde; DateTime? Hasta; string? Texto; int Pagina = 1; int TamanoPagina = 20 }`.
  - `CompraResumenDto { int Id; DateTime FechaRecepcion; string Proveedor; string NumeroFactura; string? NumeroOrdenCompra; int? NumControl; int Partidas; decimal? Total }`.
  - Rutas `POST api/Compras` (`Registrar`), `GET api/Compras` (`Listar`) y `GET api/Compras/{id:int}` (`Obtener`), las tres con `[Authorize(Roles = Rol.RegistranCompras)]`.

- [ ] **Step 1: Pruebas que fallan:**
  - `ListarFiltraPorFechasYTextoYOrdenaDeLaMasReciente`: `Texto` busca en proveedor, factura y orden de compra.
  - `ListarPagina`: el tamaño queda entre 1 y 100, con el mismo criterio de `SolicitudService`.
  - `ObtenerTraeLasPartidasConSuArticuloEImporte`.
  - `ObtenerUnaQueNoExisteEsNoEncontrado`.
  - `ElTecnicoNoConsulta`.
  - Permisos: `["Compras.Registrar"]`, `["Compras.Listar"]` y `["Compras.Obtener"]` igual a `Roles(Rol.SuperAdmin, Rol.JefeEjecutor)`.
  - RutaProxy: `[InlineData("Compras/3", "api/Compras/3")]`.
- [ ] **Step 2:** Correr: fallan.
- [ ] **Step 3:** Implementar el servicio y el controlador (`ComoRespuesta()`, sin lógica). El total es la suma de `Cantidad * CostoUnitario` de las partidas con costo; null si ninguna lo trae.
- [ ] **Step 4:** Pasan.
- [ ] **Step 5:** Commit `Compras: lista con filtros, detalle y rutas api/Compras`.

### Task 5: Reportes por edificio y lugar

**Files:**
- Modify: `SistemaSolicitudesApplication/Reportes/ReporteService.cs` (`FiltroReporte`, los tres reportes, `Descripcion` y la validación)
- Test: el archivo de pruebas de `ReporteService` (buscar `ReporteServiceTests`)

**Interfaces:**
- Produces: `FiltroReporte.EdificioId` y `FiltroReporte.LugarId` (`int?`), aplicados con `Solicitud.EdificioId` y `Solicitud.LugarId` igual que `AreaId`.

- [ ] **Step 1: Pruebas que fallan:**
  - `LosReportesFiltranPorEdificio` y `LosReportesFiltranPorLugar`, en los tres reportes, con solicitudes en dos edificios y una con "Otro" (sin `LugarId`).
  - `ElLugarDeOtroEdificioEsInvalido`: 400 "El lugar no es de ese edificio.".
  - `ElEncabezadoNombraEdificioYLugar`: `Filtros` contiene "Edificio: …" y "Lugar: …".
- [ ] **Step 2:** Correr: fallan.
- [ ] **Step 3:** Implementar. En el reporte de materiales (consumo), filtrar las órdenes visibles por su solicitud, igual que `AreaId`.
- [ ] **Step 4:** Pasan.
- [ ] **Step 5:** Commit `Reportes: filtros por edificio y lugar de la falla`.

### Task 6: Verificación en SQL Server, documentación y prueba de humo

**Files:**
- Modify: `docs/permisos-cuenta-api.sql` (DENY UPDATE, DELETE, ALTER en `Compras` y `CompraPartidas`), `docs/diccionario-datos.md`, `docs/diccionario-datos.docx` (regenerado con el script del tramo anterior: `md-a-docx.js` de docx-js), `docs/modelo-bd.sql`, `Scripts/PruebaDeHumo.py`, `docs/SRS_SistemaSolicitudesWeb_ISO29148_v3.0.docx` (RF-032 nuevo después de RF-031, y una precisión en el alcance)
- Diagrama ER: https://claude.ai/artifact/GAQYbHk8Y2tCpi7C5QBUmv (de 24 a 26 tablas)

- [ ] **Step 1: Base temporal en SQL Server**, aplicando todas las migraciones y `DatosPrueba.sql` (copiado con el nombre de la base temporal). Comprobar:
  - Los triggers rechazan UPDATE y DELETE en `Compras` y `CompraPartidas`.
  - Los CHECK rechazan una partida sin artículo, con los dos, con cantidad 0 o con costo 0.
  - El índice único rechaza la misma factura del mismo proveedor (también con otras mayúsculas).
  - La API real, levantada contra la base temporal:
    - registra una compra con material y herramienta, y saldos y movimientos quedan ligados;
    - una segunda compra con la misma factura da 409;
    - una compra con una partida inválida no aplica nada;
    - dos compras simultáneas sobre el mismo material (dos hilos) suman bien o una da 409, nunca una suma perdida;
    - el reporte filtra por edificio y lugar.
  - Borrar la base temporal.
- [ ] **Step 2: Documentación:**
  - Tablas `Compras` y `CompraPartidas`, columna `MovimientosInventario.CompraId`, y la nota de que una herramienta sin serie admite 0 piezas.
  - Regenerar el `.docx`.
  - `modelo-bd.sql`, diagrama ER y permisos.
  - SRS:
    - RF-032 "El sistema debe permitir al Administrador y al Encargado registrar las compras recibidas en el almacén (fecha de recepción, proveedor, factura o remisión, orden de compra y OT opcionales, y de 1 a 50 partidas de materiales o herramientas con cantidad y costo unitario opcional), aumentando la existencia o las piezas de cada partida en el mismo acto, sin permitir registrar dos veces la misma factura del mismo proveedor ni modificar o borrar la compra";
    - en el alcance: "del proceso de compra solo se registra la recepción en el almacén".
- [ ] **Step 3: Prueba de humo:** en `Scripts/PruebaDeHumo.py`, después de la entrada de material, registrar una compra (material y herramienta), comprobar los saldos y que la repetida da 409. Ajustar el conteo de comprobaciones.
- [ ] **Step 4:** Commit `Compras: documentación, permisos de la cuenta y prueba de humo`.

### Task 7: Cierre

- [ ] **Step 1:** Parar los servidores de David y correr `dotnet test` completo (más de 1559) y `node --test SistemaSolicitudes.Tests/Web/Js`.
- [ ] **Step 2:** Aplicar la migración a la base local `SistemaSolicitudes` y correr la prueba de humo contra la base de prueba (`--base-de-prueba`, según su ayuda).
- [ ] **Step 3:** Revisor final de solo lectura (general-purpose, modelo `fable`, sin Bash salvo `git`) sobre toda la rama desde el commit del plan. Arreglar lo Important con su prueba; preguntar a David por los menores.
- [ ] **Step 4:** Actualizar la memoria del proyecto y dar el resumen a David, con las rutas completas.
