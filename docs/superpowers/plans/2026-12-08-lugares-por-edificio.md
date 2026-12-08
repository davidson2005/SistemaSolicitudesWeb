# Lugares por edificio: plan de implementación

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Al crear una solicitud, después de elegir el edificio solo se pueden elegir los lugares de ese edificio, o "Otro" para escribirlo.

**Architecture:** Catálogo `Lugares` (cada lugar con su edificio) y `Solicitud.LugarId` opcional; `LugarFalla` sigue guardando el texto que se muestra (el nombre del catálogo o lo escrito en "Otro"), así que las listas y el PDF no cambian. La API valida que el lugar sea del edificio; la Web carga los lugares al elegir el edificio.

**Tech Stack:** .NET 10, EF Core 10 (SQL Server), ASP.NET Core MVC y API, JavaScript sin framework, Bootstrap en el modal del administrador, xUnit y `node:test`.

**Spec:** `docs/superpowers/specs/2026-12-08-lugares-por-edificio-design.md`

## Global Constraints

- El cambio en la API solo agrega: un cliente que manda solo `lugarFalla` (sin `lugarId`) funciona igual que hoy.
- `Lugar.Nombre` y `LugarFalla`: nvarchar(100). El texto de "Otro" tiene un máximo de 100 caracteres.
- Con `lugarId`, `LugarFalla = Lugar.Nombre`: el texto del cliente se ignora.
- Texto de la opción: `Otro (escríbelo)`. Mensajes: "El lugar seleccionado no es de ese edificio." y "El lugar seleccionado no existe o ya no está disponible.".
- FKs nuevas con `DeleteBehavior.Restrict`. Los catálogos no se encapsulan (`Edificio` y `TipoServicio` tienen setters públicos); `Solicitud.LugarId` sí lleva setter privado, como el resto de `Solicitud`.
- Sin `innerHTML` en JS (lo vigila `SistemaSolicitudes.Tests/Web/Js/sinInnerHTML.test.js`).
- Commits en español, sin línea `Co-Authored-By`; nunca agregar `.vscode/` ni `Scripts/crear-perfil-vscode.ps1`. Commits, migración local y `dotnet test` solo con la autorización de David.
- Navegador mínimo: Chrome o Edge actuales; la Web funciona en celular y en computadora.

## Review Focus

1. **Cambiar de edificio después de elegir un lugar:** el lugar y el texto de "Otro" se vacían y una respuesta tardía del edificio anterior no pisa la lista nueva. Lo cubre la verificación en navegador de las Tasks 6 y 7, con la red lenta de DevTools.
2. **"Otro" oculto con `required`:** un campo invisible y obligatorio bloquearía el envío sin mostrar el error. Lo cubre la Task 5 (`datosDelLugar` ignora el texto si no se eligió "Otro") y el navegador.
3. **Un lugar desactivado entre que se cargó la lista y se envió:** la API responde 400 con su mensaje y el formulario queda editable. Prueba `UnLugarInactivoSeRechaza` en la Task 3.
4. **Un edificio con lugares que se intenta eliminar:** mensaje de "en uso" en vez de un error de FK. Prueba `UnEdificioConLugaresCuentaComoEnUso` en la Task 4.
5. **El modal del administrador pierde `lugarId`:** `AdminController` arma su propio cuerpo. Prueba `CrearSolicitudReenviaElLugarId` en la Task 7.

---

### Task 1: Entidad `Lugar`, `Solicitud.LugarId` y migración

**Files:**
- Create: `SistemaSolicitudesCore/Entidades/Catalogos/Lugar.cs`
- Create: `SistemaSolicitudesInfrastructure/Data/Configuraciones/Catalogos/LugarConfiguracion.cs`
- Modify: `SistemaSolicitudesCore/Entidades/Catalogos/Edificio.cs` (colección `Lugares`)
- Modify: `SistemaSolicitudesCore/Entidades/Solicitudes/Solicitud.cs` (`LugarId`, `Lugar` y el parámetro de `Crear`)
- Modify: `SistemaSolicitudesInfrastructure/Data/Configuraciones/Solicitudes/SolicitudConfiguracion.cs`
- Modify: `SistemaSolicitudesApplication/Common/Interfaces/IAplicacionDbContext.cs` y `SistemaSolicitudesInfrastructure/Data/AplicacionDbContext.cs` (`DbSet<Lugar> Lugares`)
- Create: migración `SistemaSolicitudesInfrastructure/Migrations/*_LugaresPorEdificio.cs`
- Test: `SistemaSolicitudes.Tests/Core/SolicitudTests.cs`

**Interfaces:**
- Produces: `class Lugar { int Id; string Nombre; int EdificioId; Edificio? Edificio; bool Activo = true; }`; `Edificio.Lugares : ICollection<Lugar>`; `Solicitud.LugarId : int?` (setter privado) y `Solicitud.Lugar : Lugar?`; `Solicitud.Crear(..., int? edificioId = null, string? lugarFalla = null, int? lugarId = null)`; `IAplicacionDbContext.Lugares`.

- [ ] **Step 0: Consultar Context7** (EF Core 10): índice único compuesto con `HasIndex(...).IsUnique()`, FK opcional con `OnDelete(DeleteBehavior.Restrict)` y `migrations add`. Anotar lo consultado para el resumen final.
- [ ] **Step 1: Prueba que falla:** `CrearGuardaElLugarDelCatalogo`: `Solicitud.Crear("SOL-26-001", "x", 1, 1, TipoEjecucion.Interno, Ahora, false, 1, "Aula B-101", lugarId: 7)` y `Assert.Equal(7, s.LugarId)`. También `SinLugarDelCatalogoElLugarIdEsNulo` (sin `lugarId`, `Assert.Null(s.LugarId)`).
- [ ] **Step 2:** `dotnet build SistemaSolicitudes.Tests` falla porque `lugarId` no existe.
- [ ] **Step 3:** Implementar la entidad y la configuración. `LugarConfiguracion`: `Nombre` nvarchar(100); `HasIndex(l => new { l.EdificioId, l.Nombre }).IsUnique()`; `HasOne(l => l.Edificio).WithMany(e => e.Lugares).HasForeignKey(l => l.EdificioId).OnDelete(Restrict)`. En `SolicitudConfiguracion`: `HasOne(s => s.Lugar).WithMany().HasForeignKey(s => s.LugarId).OnDelete(Restrict)`.
- [ ] **Step 4:** Correr las pruebas de Core (`dotnet test --filter "FullyQualifiedName~SolicitudTests"`, pidiendo antes permiso a David si las pruebas no están autorizadas): pasan.
- [ ] **Step 5:** `dotnet ef migrations add LugaresPorEdificio --project SistemaSolicitudesInfrastructure --startup-project SolicitudesApiWeb` y recompilar. Revisar que la migración solo cree `Lugares` (con su índice único) y agregue `Solicitudes.LugarId` nula con su índice y FK `NoAction`/`Restrict`, sin tocar otras tablas.
- [ ] **Step 6:** Commit `Lugares: catálogo de lugares por edificio y LugarId en la solicitud`.

### Task 2: API: lista de lugares de un edificio

**Files:**
- Modify: `SistemaSolicitudesApplication/Catalogos/CatalogoService.cs`
- Modify: `SolicitudesApiWeb/Controllers/CatalogosController.cs`
- Test: `SistemaSolicitudes.Tests/Application/CatalogoServiceTests.cs`, `SistemaSolicitudes.Tests/Controladores/PermisosDeControladoresTests.cs`, `SistemaSolicitudes.Tests/Web/RutaProxyTests.cs`

**Interfaces:**
- Consumes: `IAplicacionDbContext.Lugares` (Task 1).
- Produces: `ICatalogoService.ListarLugaresAsync(int edificioId) : Task<List<OpcionDto>>`; `GET api/Catalogos/Edificios/{id:int}/Lugares` (acción `Lugares`, roles `Rol.CreanSolicitudes`).

- [ ] **Step 1: Pruebas que fallan:**
  - `LosLugaresSonSoloLosActivosDelEdificioOrdenadosPorNombre`: edificio 1 con "Aula B-102", "Aula B-101" y "Bodega" (inactiva); edificio 2 con "Taller". `ListarLugaresAsync(1)` da `["Aula B-101", "Aula B-102"]`.
  - `UnEdificioQueNoExisteNoTieneLugares`: `ListarLugaresAsync(99)` está vacío.
  - En permisos: `["Catalogos.Lugares"] = Roles(Rol.SuperAdmin, Rol.Solicitante, Rol.Tecnico, Rol.JefeAreaSolicitante)`, igual que `Catalogos.Edificios`.
  - En `RutaProxyTests`: `[InlineData("Catalogos/Edificios/3/Lugares", "api/Catalogos/Edificios/3/Lugares")]`.
- [ ] **Step 2:** Compilar o correr: fallan.
- [ ] **Step 3:** Implementar `ListarLugaresAsync` (`Where(EdificioId == id && Activo)`, `OrderBy(Nombre)`, `AsNoTracking`) y la acción `[HttpGet("Edificios/{id:int}/Lugares")] [Authorize(Roles = Rol.CreanSolicitudes)]`. Agregar el servicio de prueba que pida `ServiciosDePrueba.cs` si implementa `ICatalogoService`.
- [ ] **Step 4:** Las pruebas pasan.
- [ ] **Step 5:** Commit `Lugares: la API lista los lugares activos de un edificio`.

### Task 3: Crear solicitud con `lugarId`

**Files:**
- Modify: `SistemaSolicitudesApplication/Solicitudes/SolicitudDtos.cs` (`CrearSolicitudDto`)
- Modify: `SistemaSolicitudesApplication/Solicitudes/SolicitudService.cs` (`CrearAsync`)
- Test: `SistemaSolicitudes.Tests/Application/SolicitudServiceTests.cs`

**Interfaces:**
- Consumes: `Solicitud.Crear(..., lugarId)` (Task 1).
- Produces: `CrearSolicitudDto.LugarId : int?`; `LugarFalla` sin `[Required]`, con `[StringLength(100)]`.

- [ ] **Step 1: Pruebas que fallan.** En `Base()` agregar el edificio 2 y los lugares 1 "Aula B-101" (edificio 1), 2 "Taller" (edificio 2) y 3 "Bodega" (edificio 1, inactivo). Agregar el parámetro `int? lugarId = null` a `Datos(...)`.
  - `ConUnLugarDelEdificioGuardaSuIdYSuNombre`: `Datos(lugar: "lo que sea", lugarId: 1)` da éxito, `LugarId == 1` y `LugarFalla == "Aula B-101"`.
  - `UnLugarDeOtroEdificioSeRechaza`: `lugarId: 2` con `edificio: 1` da `TipoError.Invalido` y el mensaje "El lugar seleccionado no es de ese edificio."; no se crea ninguna solicitud.
  - `UnLugarQueNoExisteSeRechaza` (`lugarId: 99`) y `UnLugarInactivoSeRechaza` (`lugarId: 3`): `Invalido`, "El lugar seleccionado no existe o ya no está disponible.".
  - `ConLugarDelCatalogoNoHaceFaltaEscribirElLugar`: `Datos(lugar: "", lugarId: 1)` da éxito.
  - Las pruebas que ya existen de `ElLugarDeLaFallaEsObligatorio` y `ElLugarDe100CaracteresSeAceptaYElDe101No` (sin `lugarId`) siguen pasando sin cambios: son el camino "Otro".
- [ ] **Step 2:** Correr el filtro `SolicitudServiceTests`: fallan las nuevas.
- [ ] **Step 3:** Implementar en `CrearAsync`, después de validar el edificio: si `datos.LugarId` trae valor, leer `Lugares.Where(Id == lugarId).Select(new { EdificioId, Nombre, Activo })`; si no existe o está inactivo, el mensaje de "no existe"; si su edificio no es `EdificioId`, el de "otro edificio"; si todo está bien, `lugar = Nombre`. Si no trae valor, se queda la validación actual del texto. Pasar `lugarId` a `Solicitud.Crear`. Quitar `[Required]` de `LugarFalla` en el DTO.
- [ ] **Step 4:** `SolicitudServiceTests` completo pasa.
- [ ] **Step 5:** Commit `Lugares: la solicitud acepta un lugar del catálogo y valida que sea del edificio`.

### Task 4: Administración del catálogo `lugares`

**Files:**
- Modify: `SistemaSolicitudesApplication/Catalogos/CatalogoAdminService.cs`
- Modify: `SolicitudesApiWeb/Controllers/CatalogosAdminController.cs` (solo los comentarios con la lista de catálogos)
- Test: `SistemaSolicitudes.Tests/Application/CatalogosYBitacoraTests.cs`

**Interfaces:**
- Produces: catálogo `"lugares"` (`Definicion("lugares", 100, TieneActivo: true)`); `CatalogoItemDto.EdificioId : int?` y `CatalogoItemDto.Edificio : string?` ("solo lugares"); `GuardarCatalogoDto.EdificioId : int?`.

- [ ] **Step 1: Pruebas que fallan:**
  - `CreaUnLugarEnSuEdificioYLoListaConElNombreDelEdificio`: crear "Aula 1" en el edificio 1; el listado trae `EdificioId == 1`, `Edificio == "Edificio A"` y `Activo == true`; queda en la bitácora con la clave `lugares:{id}`.
  - `UnLugarNecesitaUnEdificioQueExista`: sin `EdificioId` o con 99 da `Invalido` ("Selecciona el edificio del lugar." y "El edificio seleccionado no existe.").
  - `ElNombreDelLugarNoSeRepiteEnElMismoEdificioPeroSiEnOtro`: "Aula 1" dos veces en el edificio 1 da `Conflicto`; en el edificio 2 da éxito; " aula 1 " en el 1 da `Conflicto`.
  - `UnLugarEnUsoNoSeEliminaSeDesactiva`: con una solicitud que lo usa (`Solicitud.Crear(..., lugarId)`), `EnUso == 1`, `EliminarAsync` da `Conflicto` y `ActualizarAsync` con `Activo = false` da éxito.
  - `UnLugarEnUsoNoCambiaDeEdificio`: pasarlo al edificio 2 da `Conflicto`; uno sin uso sí cambia.
  - `UnEdificioConLugaresCuentaComoEnUso`: un edificio con un lugar y sin solicitudes tiene `EnUso == 1` y `EliminarAsync` da `Conflicto`.
  - `[InlineData("lugares", 100)]` en `ValidaElNombreSuLargoYQueNoSeRepita` (enviando un `EdificioId` válido si la prueba lo necesita).
- [ ] **Step 2:** Correr el filtro `CatalogosYBitacoraTests`: fallan.
- [ ] **Step 3:** Implementar `lugares` en `Buscar`, `ListarAsync` (con `Include` o proyección del nombre del edificio), `CrearAsync`, `ActualizarAsync` (también `EdificioId` y `Activo`), `EliminarAsync`, `ValidarAsync` (nombre único por edificio y que el edificio exista), `NombreActualAsync`, `EnUsoAsync` y `EnUsoPorIdAsync`; sumar los lugares al uso de `edificios`. Poner el texto "El catálogo debe ser edificios, lugares, tipos-servicio, categorias, condiciones o estados." en un solo lugar.
- [ ] **Step 4:** `CatalogosYBitacoraTests` completo pasa.
- [ ] **Step 5:** Commit `Lugares: el administrador gestiona los lugares de cada edificio`.

### Task 5: Lógica pura del campo lugar (JS)

**Files:**
- Modify: `SistemaSolicitudesWeb/wwwroot/js/Solicitante/formulario.js`
- Test: `SistemaSolicitudes.Tests/Web/Js/formulario.test.js`

**Interfaces:**
- Produces: `FormularioSolicitud.VALOR_OTRO = 'otro'`; `FormularioSolicitud.opcionesDeLugar(lista) -> Array<{ texto, valor }>`; `FormularioSolicitud.datosDelLugar(valorElegido, textoOtro) -> { lugarId: number|null, lugarFalla: string }`.

- [ ] **Step 0: Consultar modern-web-guidance** (`search "dependent select options"` y `search "conditional form field accessible"`) y anotar las guías usadas; aplicarlas también en las Tasks 6 y 7.
- [ ] **Step 1: Pruebas que fallan:**
  - `opcionesDeLugar` con `[{id:1,nombre:'Aula B-101'},{id:2,nombre:'Taller'}]` da `[{texto:'Selecciona el lugar',valor:''},{texto:'Aula B-101',valor:'1'},{texto:'Taller',valor:'2'},{texto:'Otro (escríbelo)',valor:'otro'}]`.
  - `opcionesDeLugar([])` da solo `[{texto:'Otro (escríbelo)',valor:'otro'}]` (sin el texto de "Selecciona", para que quede elegida).
  - `datosDelLugar('1', 'algo')` da `{ lugarId: 1, lugarFalla: '' }`.
  - `datosDelLugar('otro', '  pasillo  ')` da `{ lugarId: null, lugarFalla: 'pasillo' }`.
- [ ] **Step 2:** `node --test SistemaSolicitudes.Tests/Web/Js`: fallan las nuevas.
- [ ] **Step 3:** Implementar y exportarlas en `window.FormularioSolicitud` y `module.exports`.
- [ ] **Step 4:** `node --test SistemaSolicitudes.Tests/Web/Js` pasa completo (incluye `sinInnerHTML`).
- [ ] **Step 5:** Commit `Lugares: lógica de la lista de lugares y de lo que se envía`.

### Task 6: Pantalla del solicitante (también la usa el jefe de área)

**Files:**
- Modify: `SistemaSolicitudesWeb/Views/Solicitante/NuevaSolicitud.cshtml` (la usa también `/JefeArea/NuevaSolicitud`)
- Modify: `SistemaSolicitudesWeb/wwwroot/js/Solicitante/NuevaSolicitud.js`
- Modify, si hace falta: `SistemaSolicitudesWeb/wwwroot/css/Solicitante/Solicitante.css`
- Test: `SistemaSolicitudes.Tests/Web/IntegracionWebTests.cs` (`UnSolicitanteAbreNuevaSolicitudConSusCamposYLimites`)

**Interfaces:**
- Consumes: `FormularioSolicitud.opcionesDeLugar`, `datosDelLugar` y `VALOR_OTRO` (Task 5); `GET /Proxy/Catalogos/Edificios/{id}/Lugares` (Task 2).

- [ ] **Step 1: Prueba que falla:** en `UnSolicitanteAbreNuevaSolicitudConSusCamposYLimites`, cambiar `id="lugarFalla"` por `id="lugar"` (un `<select>` con `data-error="errLugar"`) y `id="lugarOtro"` (con `maxlength="100"` y `hidden`); comprobar con `Assert.DoesNotMatch` que `lugarOtro` no lleve `required` en el HTML inicial.
- [ ] **Step 2:** Correr la prueba: falla.
- [ ] **Step 3:** Vista: `<select id="lugar" name="lugarId" class="form-select" required disabled data-error="errLugar">` con "Primero selecciona el edificio"; debajo, `<input id="lugarOtro" ... hidden data-error="errLugarOtro" aria-label o label "Escribe el lugar">` y su error. JS:
  - `edificio` `change`: aborta la carga anterior, vacía el lugar y el texto de "Otro", lo oculta, pone "Cargando lugares..." y pide `/Proxy/Catalogos/Edificios/${id}/Lugares` con `signal`. Llena con `opcionesDeLugar`. Si la única opción es "Otro", la deja elegida y muestra la caja.
  - `lugar` `change`: con `VALOR_OTRO` muestra `lugarOtro`, le pone `required` y `exigirTexto`; si no, lo oculta y le quita `required` y `setCustomValidity('')`.
  - Si falla la carga, "No se pudieron cargar los lugares" y `AvisoError.mostrarError(..., reintentar)`.
  - Los dos campos nuevos entran en `campos` (para `sincronizar`).
  - Al enviar, el cuerpo usa `...FormularioSolicitud.datosDelLugar(lugar.value, lugarOtro.value)`.
- [ ] **Step 4:** La prueba de integración pasa.
- [ ] **Step 5: Verificación en navegador** (como solicitante y como jefe de área): edificio con lugares → elegir uno y enviar (en "Mis solicitudes" sale el nombre del catálogo); "Otro" → enviar texto; edificio sin lugares → solo "Otro"; cambiar de edificio después de elegir; enviar sin lugar → error visible; red lenta: cambiar rápido de edificio no mezcla listas; ancho de celular.
- [ ] **Step 6:** Commit `Lugares: el solicitante elige el lugar de la lista del edificio u Otro`.

### Task 7: Modal "Nueva solicitud" del administrador

**Files:**
- Modify: `SistemaSolicitudesWeb/Controllers/Admin/AdminController.cs` (`ObtenerLugares` y `lugarId` en `CrearSolicitud`)
- Modify: `SistemaSolicitudesWeb/ViewModels/SolicitudViewModels/NuevaSolicitudPeticion.cs` (`int? LugarId`)
- Modify: `SistemaSolicitudesWeb/Views/Admin/_ModalNuevaSolicitud.cshtml` (cargar `~/js/Solicitante/formulario.js` antes de `NuevaSolicitud.js` y agregar `data-url-lugares`)
- Modify: `SistemaSolicitudesWeb/wwwroot/js/Admin/NuevaSolicitud.js`
- Test: nuevo `SistemaSolicitudes.Tests/Web/AdminControllerTests.cs`

**Interfaces:**
- Consumes: Task 5 y la ruta de la Task 2.
- Produces: `AdminController.ObtenerLugares(int edificioId)` (`[HttpGet]`), que reenvía a `api/Catalogos/Edificios/{edificioId}/Lugares`.

- [ ] **Step 1: Pruebas que fallan** (con `ApiServiceDePrueba` y `ContextosWeb.Con(...)`):
  - `CrearSolicitudReenviaElLugarId`: `CrearSolicitud(new NuevaSolicitudPeticion { EdificioId = 1, LugarId = 7, ... })`, y en `api.Llamadas` el cuerpo hacia `api/Solicitudes` trae `lugarId == 7` (leer la propiedad por reflexión o serializando el objeto anónimo a JSON).
  - `ObtenerLugaresPideLosDelEdificio`: `ObtenerLugares(3)` llama a `api/Catalogos/Edificios/3/Lugares`.
- [ ] **Step 2:** Correr: fallan.
- [ ] **Step 3:** Implementar el controlador y el modelo. En el modal, el `<select id="nuevaLugar">` (deshabilitado hasta elegir edificio) y `<input id="nuevaLugarOtro" hidden>`, con `is-invalid` y `invalid-feedback` como el resto del modal. En `NuevaSolicitud.js`, la misma conducta que en la Task 6 (abortar la carga anterior, vaciar, "Otro", reintentar), con la validación propia del modal: el lugar es válido si hay un lugar elegido, o si es "Otro" y tiene texto. Al cerrar o reiniciar el modal se vacían los dos campos.
- [ ] **Step 4:** Las pruebas pasan.
- [ ] **Step 5: Verificación en navegador** como SUPER_ADMIN: los mismos casos que en la Task 6, dentro del modal.
- [ ] **Step 6:** Commit `Lugares: el modal del administrador usa la lista de lugares del edificio`.

### Task 8: Lugares de ejemplo y documentación

**Files:**
- Create: `Scripts/LugaresEjemplo.sql`
- Modify: `Scripts/DatosPrueba.sql`, `docs/diccionario-datos.md`, `docs/modelo-bd.sql`
- Diagrama ER: https://claude.ai/artifact/GAQYbHk8Y2tCpi7C5QBUmv (de 23 a 24 tablas)

- [ ] **Step 1:** `LugaresEjemplo.sql`: `USE [SistemaSolicitudes]`; busca cada edificio con `LIKE N'%Dirección%'`, `N'%Cómputo%'` y `N'%Talleres%'`; inserta con `WHERE NOT EXISTS` (se puede correr varias veces) y dentro de una transacción. Lugares:
  - A: Dirección, Sala de juntas, Recursos Humanos, Servicios Escolares.
  - B: Laboratorio de Redes, Centro de Cómputo 1, Centro de Cómputo 2, Aula B-101, Aula B-102.
  - C: Taller de Electrónica, Taller de Máquinas y Herramientas, Almacén de talleres, Aula C-101.
- [ ] **Step 2:** Agregar los mismos a `DatosPrueba.sql`, después de los edificios.
- [ ] **Step 3:** Documentar `Lugares` y `Solicitudes.LugarId` en `diccionario-datos.md` y `modelo-bd.sql`; republicar el diagrama ER con la tabla nueva y sus relaciones.
- [ ] **Step 4: Verificación contra SQL Server** con una base temporal (receta en la memoria `pruebas-y-verificacion`): aplicar todas las migraciones, correr `DatosPrueba.sql` (copiado con el nombre de la base temporal) y `LugaresEjemplo.sql` dos veces (la segunda no agrega nada), probar que el índice único rechaza un nombre repetido en el mismo edificio y que `DELETE` de un edificio con lugares falla por la FK. Borrar la base temporal.
- [ ] **Step 5:** Commit `Lugares: datos de ejemplo y documentación`.

### Task 9: Cierre

- [ ] **Step 1:** Con el permiso de David: parar sus servidores, `dotnet test` completo (1530 o más pruebas), aplicar la migración a la base local `SistemaSolicitudes`, correr `Scripts/LugaresEjemplo.sql` y avisarle para que vuelva a arrancar los servidores.
- [ ] **Step 2:** Revisor final de solo lectura (general-purpose, modelo `fable`, sin Bash salvo `git`) sobre toda la rama desde el commit anterior a la Task 1.
- [ ] **Step 3:** Arreglar lo Important con su prueba; preguntar a David si se cierran los menores.
- [ ] **Step 4:** Resumen para David: qué cambió, qué se consultó en Context7 y en modern-web-guidance, y la ruta completa de cada archivo tocado.
