# Base de las pantallas web por rol: plan de implementación

> **Para quien ejecute:** SUB-SKILL requerida: `superpowers:subagent-driven-development` (recomendada) o `superpowers:executing-plans`. Los pasos usan casillas `- [ ]`.

**Meta:** dejar la Web lista para recibir las pantallas de los 8 roles: login sin selector de rol, contraseña temporal, cambio y recuperación de contraseña, proxy genérico hacia la API, y un solo layout con menú por rol.

**Arquitectura:** la Web sigue sin tocar la base: todo pasa por `IApiService`. Un `ProxyController` reenvía `/Proxy/{**ruta}` a `api/{ruta}` (JSON, multipart y PDF como flujo). Un middleware lleva a quien tiene contraseña temporal a cambiarla. `MenuPorRol` y `_LayoutApp.cshtml` reemplazan el menú fijo de `_LayoutAdmin.cshtml`; `ControladorPantalla` comparte la lógica de vista completa o parcial.

**Tecnología:** ASP.NET Core MVC (net10.0), cookie de autenticación, `HttpClient` tipado, JavaScript sin framework (`apiClient.js`, `Navegacion.js`), xUnit.

**Spec:** `C:\Users\chich\source\proyectos\SistemaSolicitudesWeb\docs\superpowers\specs\2026-11-28-base-pantallas-design.md`

Todas las rutas son relativas a `C:\Users\chich\source\proyectos\SistemaSolicitudesWeb\`. `W\` = `SistemaSolicitudesWeb\`.

## Restricciones globales

- El JWT se queda en la cookie `HttpOnly` (claim `JWToken`); nunca llega al JavaScript.
- Cookie `Secure` en producción; sesión de 3 horas (`LoginService.DuracionSesion`).
- `Roles.Destinos` sigue siendo la única puerta: un rol sin pantalla se rechaza en el login. No se extiende en este plan.
- `Views\Admin\_ViewStart.cshtml` debe seguir cargando el layout (apuntará a `_LayoutApp`).
- Sin scroll horizontal; `viewport` con `width=device-width, initial-scale=1.0`; controles táctiles.
- Contraseña nueva: 8 a 256 caracteres, con confirmación.
- Contraseña de recuperación: el token viaja en el cuerpo de un POST, nunca en la URL de la Web ni en logs.
- Textos de usuario en español. Comentarios en español, solo el porqué.
- Reglas de David: tras cada bloque de código compilar y lanzar el revisor (`caveman:cavecrew-reviewer`, herramientas de solo lectura) y resolver todos sus hallazgos; **pruebas xUnit, commits y push solo cuando David los pida** (por eso las pruebas van juntas en la Tarea 9 y no hay pasos de commit en las demás); commits en español, sin línea `Co-Authored-By`; dejar fuera de los commits `.vscode\` y `Scripts\crear-perfil-vscode.ps1`.

## Enfoque de verificación

Cada tarea de código termina con `dotnet build W\SistemaSolicitudesWeb.csproj` sin errores ni advertencias nuevas. La Tarea 9 (con permiso de David) agrega las pruebas automáticas; la Tarea 10 es la verificación a mano.

## Foco de la revisión

Casos que el spec insinúa y ninguna tarea nombra; cada uno tiene su prueba en la Tarea 9.

1. Ruta del proxy con trucos: `..`, `%2e%2e`, `\`, `:`, segmento vacío, doble barra, mayúsculas en la lista. Debe dar 400, nunca llegar a la API.
2. Contraseña temporal con petición de JavaScript (`fetch` en `Navegacion.js`): debe recibir 403 JSON, no una redirección a una página (que `Navegacion.js` confundiría con sesión vencida).
3. Cambio de contraseña con confirmación distinta, o menor de 8 o mayor de 256: se muestra error sin llamar a la API.
4. API caída o 429 en login, recuperación y cambio: mensaje claro, sin excepción ni página de error.
5. `Restablecer` abierto sin `#token=` en la URL: mensaje de enlace inválido, sin llamar a la API.

---

## Tarea 1: Roles legibles y `MenuPorRol`

**Archivos:**
- Modificar: `W\Constantes\Roles.cs`
- Crear: `W\Services\Menu\MenuPorRol.cs`

**Interfaces:**
- Produce en `Roles`: `public static string NombreLegible(string rol)`. Devuelve "Super administrador", "Técnico", "Jefe ejecutor", "Solicitante", "Jefe de área", "Jefe de oficina", "Subdirector administrativo", "Finanzas"; para un rol desconocido devuelve el texto recibido.
- Produce en `MenuPorRol.cs` (namespace `SistemaSolicitudesWeb.Services.Menu`):
  - `public sealed record OpcionMenu(string Texto, string Icono, string Controlador, string Accion)` (`Icono` es la clase `bi-...` de Bootstrap Icons).
  - `public sealed record MenuRol(IReadOnlyList<OpcionMenu> Opciones, bool Buscador)`.
  - `public static class MenuPorRol { public static MenuRol Para(string rol, bool debeCambiarContrasena); }`

- [ ] **Paso 1: `Roles.NombreLegible`** con un `switch` sobre las constantes de `Roles`.
- [ ] **Paso 2: `MenuPorRol.Para`.** `SUPER_ADMIN`: Inicio (`bi-house-door-fill`, `Admin/DashBoardPrincipal`), Solicitudes (`bi-file-text-fill`, `Admin/Solicitudes`), Órdenes de Trabajo (`bi-receipt-cutoff`, `Admin/Ordenes`), con `Buscador = true`. Los otros 7 roles devuelven solo lo común, `Buscador = false`. Todos los roles terminan con Cambiar contraseña (`bi-key-fill`, `Cuenta/CambiarContraseña`). "Cerrar sesión" no va en la lista: lo dibuja el layout como formulario POST. Con `debeCambiarContrasena = true` la lista es solo "Cambiar contraseña" y `Buscador = false` (para que el menú no ofrezca enlaces que el middleware rechaza). No se incluyen Reportes, Herramientas ni Empleados.
- [ ] **Paso 3: compilar.** `dotnet build W\SistemaSolicitudesWeb.csproj` → sin errores.

---

## Tarea 2: Login sin selector de rol y con contraseña temporal

**Archivos:**
- Modificar: `W\ViewModels\LoginViewModels\ViewModelsLogin.cs`, `W\Services\Api\Dtos\LoginRespuestaDto.cs`, `W\Services\Login\LoginService.cs`, `W\Services\Login\ILoginService.cs`, `W\Controllers\Login\LoginController.cs`, `W\Views\Login\Index.cshtml`, `W\Views\_ViewImports.cshtml` (solo si el cambio lo pide)

**Interfaces:**
- Produce: claim `"CambiarContrasena"` con valor `"1"` en la cookie cuando el login trae `debeCambiarContrasena = true`. Constante `LoginService.ClaimCambiarContrasena = "CambiarContrasena"`.
- Cambia: `ILoginService.IniciarSesionAsync(string correo, string contrasena, CancellationToken cancellationToken = default)` (sin parámetro `rol`).
- Cambia: `ResultadoLogin` gana `bool DebeCambiarContrasena { get; private init; }` y `Correcto(string rol, bool debeCambiarContrasena = false)`; el controlador lo usa para decidir el destino.

- [ ] **Paso 1: ViewModel.** Quitar `Rol` y `Recordarme` de `ViewModelsLogin`.
- [ ] **Paso 2: DTO.** Agregar `public bool DebeCambiarContrasena { get; set; }` a `LoginRespuestaDto` (nivel raíz; verificar en `SistemaSolicitudesApplication\Auth\AuthDtos.cs` y `AuthService.cs:81` si la API lo manda en la raíz o dentro de `User` y poner la propiedad donde llegue).
- [ ] **Paso 3: `LoginService`.** Mandar `Rol = null`; quitar el parámetro `rol`. Cambiar el mensaje de credenciales a "Correo o contraseña incorrectos." Si `DebeCambiarContrasena`, agregar el claim.
- [ ] **Paso 4: `LoginController`.** Ajustar la llamada. Si `?contrasenaCambiada=true`, mostrar el aviso verde "Contraseña actualizada, inicia sesión." (parámetro `bool contrasenaCambiada = false` en el GET, vía `ViewData`). Tras un login con contraseña temporal, redirigir a `Cuenta/CambiarContraseña` en lugar del destino del rol.
- [ ] **Paso 5: vista.** En `Index.cshtml` quitar el bloque de selector de rol, el checkbox "Recordarme" y su CSS muerto en `W\wwwroot\css\Login\Index.css` (`.Roles`, `.Rol`, `.Recordarme`, `.Etiqueta` si ya nadie los usa). El enlace "¿Olvidaste tu contraseña?" apunta a `asp-controller="Recuperacion" asp-action="RecuperarContraseña"`. Mostrar el aviso de contraseña actualizada.
- [ ] **Paso 6: compilar y revisar.** `dotnet build` limpio; lanzar el revisor sobre el bloque.

---

## Tarea 3: Middleware de contraseña temporal

**Archivos:**
- Crear: `W\Middleware\ContrasenaTemporalWeb.cs`
- Modificar: `W\Program.cs`

**Interfaces:**
- Consume: `LoginService.ClaimCambiarContrasena`.
- Produce: `public sealed class ContrasenaTemporalWeb` (middleware convencional, constructor `(RequestDelegate siguiente)`, `Task InvokeAsync(HttpContext contexto)`). Es público para las pruebas.

- [ ] **Paso 1: la clase.** Solo actúa si el usuario está autenticado y trae el claim. Deja pasar, sin distinguir mayúsculas: `/Cuenta/CambiarContraseña` (GET y POST), `/Login/CerrarSesion`, `/Login/Index`, y archivos estáticos (`/css`, `/js`, `/lib`, `/img`, `/favicon.ico`). Cualquier otra petición: si es de JavaScript (`X-Requested-With: fetch` o `Accept` que contiene `application/json`) responde 403 con JSON `{ "mensaje": "Tu contraseña es temporal. Cámbiala para continuar.", "cambiarContrasena": true }`; si no, redirige (302) a `/Cuenta/CambiarContraseña`.
- [ ] **Paso 2: registrarlo** en `Program.cs` con `app.UseMiddleware<ContrasenaTemporalWeb>()` justo después de `app.UseAuthorization()`.
- [ ] **Paso 3: compilar.**

---

## Tarea 4: Cambiar contraseña (voluntario y temporal)

**Archivos:**
- Crear: `W\Controllers\ControladorPantalla.cs` (se completa en la Tarea 6; aquí solo se crea la clase base), `W\Controllers\Cuenta\CuentaController.cs`, `W\ViewModels\CuentaViewModels\CambiarContrasenaViewModel.cs`, `W\Views\Cuenta\CambiarContraseña.cshtml`, `W\Views\Cuenta\_ViewStart.cshtml`, `W\wwwroot\css\Cuenta\Cuenta.css`

**Interfaces:**
- Produce: `public abstract class ControladorPantalla : Controller` con `protected IActionResult VistaPantalla(string? nombreVista = null, object? modelo = null)` (mismo comportamiento que `VistaAdmin`: `PartialView` si `X-Requested-With == "fetch"`, si no `View`).
- Produce: `CambiarContrasenaViewModel { ContrasenaActual, ContrasenaNueva, Confirmacion }` con `[Required]`, `[StringLength(256, MinimumLength = 8)]` en la nueva y `[Compare(nameof(ContrasenaNueva))]` en la confirmación; mensajes en español.
- Consume: `IApiService.PutAsync("api/Cuenta/Contrasena", new { contrasenaActual, contrasenaNueva })`, `ILoginService.CerrarSesionAsync`.

- [ ] **Paso 1: `ControladorPantalla`** con `VistaPantalla`.
- [ ] **Paso 2: `CuentaController`** (`[Authorize]`, hereda de `ControladorPantalla`). `GET CambiarContraseña` devuelve `VistaPantalla()`. `POST CambiarContraseña` (`[ValidateAntiForgeryToken]`): con el modelo inválido, regresa la vista sin llamar a la API; llama a la API; 204 → `CerrarSesionAsync` y redirige a `Login/Index` con `contrasenaCambiada=true`; `SinConexion` → "Sin conexión con el servidor, intenta más tarde."; otro error → el `mensaje` del JSON de la API si existe, si no "No se pudo cambiar la contraseña." (400 por contraseña actual incorrecta debe mostrarse tal cual).
- [ ] **Paso 3: vista** `CambiarContraseña.cshtml`: formulario HTML normal con tres campos `type="password"` y `autocomplete` correcto (`current-password`, `new-password`), `minlength="8"`/`maxlength="256"`, errores con `asp-validation-summary`, aviso si el usuario llegó por contraseña temporal (claim presente). Usa el layout de `Views\Cuenta\_ViewStart.cshtml` (`Layout = "_LayoutApp"`, que se crea en la Tarea 6; hasta entonces la vista no se prueba).
- [ ] **Paso 4: estilos** en `Cuenta.css`, reutilizando clases de `Admin.css` donde sirvan; ancho máximo de formulario y botones de 44 px de alto como mínimo.
- [ ] **Paso 5: compilar y revisar.**

---

## Tarea 5: Recuperación de contraseña (anónima)

**Archivos:**
- Crear: `W\Controllers\Cuenta\RecuperacionController.cs`, `W\ViewModels\CuentaViewModels\RecuperarContrasenaViewModel.cs`, `W\Views\Recuperacion\RecuperarContraseña.cshtml`, `W\Views\Recuperacion\Restablecer.cshtml`, `W\wwwroot\js\Login\restablecer.js`

**Interfaces:**
- Consume: `IApiService.PostAsync("api/Recuperacion/Solicitud", new { correo })` y `PostAsync("api/Recuperacion/Contrasena", new { token, contrasenaNueva })`.
- Produce rutas: `GET/POST Recuperacion/RecuperarContraseña`, `GET Recuperacion/Restablecer`, `POST Recuperacion/RestablecerContrasena` (JSON `{ token, contrasenaNueva }` → 204 o `{ mensaje }`).

- [ ] **Paso 1: `RecuperacionController`** (`[AllowAnonymous]`). `POST RecuperarContraseña` (`[ValidateAntiForgeryToken]`, `[EnableRateLimiting("login")]`): llama a la API y muestra siempre el mismo mensaje ("Si el correo está registrado, te enviamos un enlace…"); si la API responde 429 muestra su `mensaje`; si no hay conexión, mensaje de conexión.
- [ ] **Paso 2: `GET Restablecer`** responde con `Cache-Control: no-store` y `Referrer-Policy: no-referrer` (con `Response.Headers`). La vista tiene formulario con dos campos de contraseña y un `@Html.AntiForgeryToken()`.
- [ ] **Paso 3: `restablecer.js`.** Lee `location.hash` (`#token=...`), guarda el token en una variable y lo borra de la barra con `history.replaceState(null, '', location.pathname)` antes de cualquier otra cosa; sin token muestra "El enlace no es válido. Pide uno nuevo." y no envía nada; valida 8 a 256 y coincidencia; envía con `fetch` POST a `Recuperacion/RestablecerContrasena` con encabezado `RequestVerificationToken`; con 204 redirige a `Login/Index?contrasenaCambiada=true`; si no, muestra el `mensaje`.
- [ ] **Paso 4: `POST RestablecerContrasena`** (`[ValidateAntiForgeryToken]`, `[FromBody]`): reenvía a la API y devuelve su código y mensaje. No registra el token en ningún log.
- [ ] **Paso 5: compilar y revisar.**

---

## Tarea 6: Layout común y base de pantallas

**Archivos:**
- Mover: `W\Views\Shared\Administrador\_LayoutAdmin.cshtml` → `W\Views\Shared\_LayoutApp.cshtml` (con `git mv`)
- Modificar: `W\Views\Admin\_ViewStart.cshtml` (`Layout = "_LayoutApp"`), `W\Controllers\Admin\AdminController.cs`, `W\Controllers\ControladorPantalla.cs`
- Modificar: `W\wwwroot\js\Admin\Buscador.js` solo si hace falta (el buscador no debe fallar cuando falta `#buscador`; ya hace `if (!contenedor) return;`)

**Interfaces:**
- Consume: `MenuPorRol.Para(rol, debeCambiarContrasena)` (Tarea 1), `Roles.NombreLegible`, claim `CambiarContrasena`.

- [ ] **Paso 1: mover y generalizar el layout.** El menú se arma recorriendo `MenuPorRol.Para(...).Opciones` (`asp-controller`/`asp-action` desde la opción; ícono y texto de la opción). Se conserva el formulario "Cerrar sesión" (POST a `Login/CerrarSesion`). El subtítulo "Administración Central" pasa al nombre legible del rol. El bloque del buscador se dibuja solo si `Buscador` es true; las URLs `data-url-*` de `Empleados` y `Herramientas` (que no existen) se quitan: `tecnico`, `herramienta` y `material` no deben generar enlaces rotos (si `Buscador.js` necesita esas claves, hacer que ignore los tipos sin URL). El rol de la barra superior usa `Roles.NombreLegible`. Añadir `<meta charset="utf-8" />` y `lang="es"` si faltan.
- [ ] **Paso 2: estilos del layout.** Mantener `Admin.css` como está (la ruta física del CSS no cambia). El layout también carga `Cuenta.css` solo desde la vista de cuenta, con `@section` si hace falta; si `_LayoutApp` no define la sección, agregarla (`@await RenderSectionAsync("Estilos", required: false)` en `<head>`).
- [ ] **Paso 3: `ControladorPantalla`.** Ya existe desde la Tarea 4. `AdminController` pasa a heredar de ella, usa `VistaPantalla()` en lugar de `VistaAdmin()` y se borra su método privado `VistaAdmin`. `CuentaController` ya la usa.
- [ ] **Paso 4: revisar enlaces.** Buscar con `Grep` referencias a `_LayoutAdmin`, `Administrador/` y `VistaAdmin` en `W\`; no debe quedar ninguna.
- [ ] **Paso 5: compilar y revisar.**

---

## Tarea 7: Proxy genérico

**Archivos:**
- Modificar: `W\Services\Api\IApiService.cs`, `W\Services\Api\ApiService.cs`, `W\Program.cs`
- Crear: `W\Services\Api\RutaProxy.cs`, `W\Controllers\Proxy\ProxyController.cs`

**Interfaces:**
- Produce: `public static class RutaProxy` (namespace `SistemaSolicitudesWeb.Services.Api`) con `public static bool TryNormalizar(string? ruta, out string rutaApi)`. Devuelve true solo si todos los segmentos (separados por `/`) cumplen `^[A-Za-z0-9_-]+$`, no hay segmentos vacíos, y el primero está, sin distinguir mayúsculas, en `Permitidos`. `rutaApi` es `"api/" + ruta` con el primer segmento en su capitalización oficial. La ruta que llega ya viene decodificada por ASP.NET; por eso `%2e%2e` queda como `..` y se rechaza. Lista `Permitidos`: `Solicitudes`, `Ordenes`, `Dashboard`, `Catalogos`, `CatalogosAdmin`, `Busqueda`, `Reportes`, `Usuarios`, `Areas`, `Bitacora`, `Herramientas`, `Materiales`, `Prestamos`. Fuera: `Authenthi`, `Recuperacion`, `Cuenta` (el cierre de órdenes va en `Ordenes/{n}/Cierre`, ya cubierto). Verificar contra `SolicitudesApiWeb\Controllers\*.cs` que no falte ni sobre ningún controlador.
- Produce en `IApiService`: `Task<HttpResponseMessage?> ReenviarAsync(HttpMethod metodo, string rutaApi, Stream? cuerpo, string? contentType, CancellationToken cancellationToken = default)`. Devuelve `null` si no hay conexión o se agotó el tiempo; el llamador libera la respuesta. Usa `HttpCompletionOption.ResponseHeadersRead`, agrega `Authorization: Bearer` del claim `JWToken` y `X-Forwarded-For` como `EnviarAsync`, y no copia `Cookie`.

- [ ] **Paso 1: `RutaProxy`** como se describe arriba.
- [ ] **Paso 2: `ApiService.ReenviarAsync`.** Tiempos: quitar `client.Timeout = 30 s` de `Program.cs` (`Timeout.InfiniteTimeSpan`) y aplicar el límite con un `CancellationTokenSource` ligado al token: 30 s en `EnviarAsync` (sin cambiar su comportamiento ni sus mensajes) y 120 s en `ReenviarAsync` solo hasta recibir los encabezados (el cuerpo de una subida o un PDF largo no se corta). Las excepciones `HttpRequestException` y de tiempo agotado se manejan igual que en `EnviarAsync`.
- [ ] **Paso 3: `ProxyController`.** `[Authorize]`, `[AutoValidateAntiforgeryToken]`, `[Route("Proxy/{**ruta}")]`, métodos GET, POST, PUT y DELETE en una sola acción `Reenviar(string ruta)`. Límite de petición igual al de la API: `[RequestSizeLimit(32 * 1024 * 1024)]` y `[RequestFormLimits(MultipartBodyLengthLimit = 32 * 1024 * 1024)]` (la mayor de las dos acciones de la API, `LimitePeticionDictamen`). Flujo: `RutaProxy.TryNormalizar(ruta, out rutaApi)` (si falla, 400 `{ mensaje }`); agregar `Request.QueryString`; el cuerpo se pasa como `Request.Body` con su `Content-Type` (solo POST/PUT); la respuesta se devuelve con su código, `Content-Type` y `Content-Disposition`, copiando el flujo con `CopyToAsync`; `null` → 503 `{ mensaje: "Sin conexión con el servidor, intenta más tarde." }`; 401 de la API → `CerrarSesionAsync` y 401 (igual que `AdminController.ReenviarApi`); el resto, incluido 403 con `cambiarContrasena`, pasa tal cual.
- [ ] **Paso 4: no reenviar encabezados de conexión** (`Transfer-Encoding`, `Connection`, `Keep-Alive`, `Content-Length` de la respuesta lo recalcula Kestrel; copiar solo `Content-Type` y `Content-Disposition`).
- [ ] **Paso 5: compilar y revisar.** El revisor debe comprobar que el proxy no acepta rutas fuera de la lista, que POST/PUT/DELETE exigen antiforgery y que nada reenvía la cookie.

---

## Tarea 8: `apiClient.js`

**Archivos:**
- Modificar: `W\wwwroot\js\apiClient.js`

**Interfaces:**
- Produce: `apiClient.postForm(url, formData)` (envía `FormData` sin fijar `Content-Type`), `apiClient.descargar(url, parametros)` (GET, devuelve `Blob` y nombre de archivo tomado de `Content-Disposition`; el llamador decide si abrirlo o guardarlo), y en `solicitar`: un 403 cuya respuesta JSON trae `cambiarContrasena === true` redirige a `/Cuenta/CambiarContraseña` (URL tomada de `<body data-url-cambiar-contrasena>`, que pone `_LayoutApp`).

- [ ] **Paso 1:** extraer de `solicitar` la parte común (antiforgery, 401/redirección, lectura de error) para que `postForm` y `descargar` no la dupliquen.
- [ ] **Paso 2:** agregar `data-url-cambiar-contrasena="@Url.Action("CambiarContraseña", "Cuenta")"` al `<body>` de `_LayoutApp.cshtml`.
- [ ] **Paso 3: revisar a mano** que las pantallas actuales de `Admin` (`Solicitudes.js`, `Ordenes.js`, `DashBoardPrincipal.js`) sigan funcionando con el cliente cambiado: abrirlas en el navegador y ver que cargan datos.

---

## Tarea 9: Pruebas automáticas (solo cuando David las pida)

**Archivos:**
- Modificar: `SistemaSolicitudes.Tests\SistemaSolicitudes.Tests.csproj` (agregar `<ProjectReference Include="..\SistemaSolicitudesWeb\SistemaSolicitudesWeb.csproj" />` con su comentario)
- Crear: `SistemaSolicitudes.Tests\Web\RutaProxyTests.cs`, `MenuPorRolTests.cs`, `ContrasenaTemporalWebTests.cs`, `CuentaControllerTests.cs`, `LoginServiceTests.cs`, `ApiServiceReenviarTests.cs`

Cuidado: la Web y la API tienen un `CuentaController` cada una (namespaces `SistemaSolicitudesWeb.Controllers.Cuenta` y `SolicitudesApiWeb.Controllers`); calificar los nombres en las pruebas. Si la referencia a la Web rompe la compilación de las pruebas (por ejemplo por dos `Program` de nivel superior), quitarla y decirle a David qué pruebas quedaron sin escribir.

**Pruebas (nombre → qué afirma):**
- `RutaProxyTests`: acepta `Solicitudes`, `Ordenes/12/Dictamen`, `ordenes/12` (capitalización oficial en la salida); rechaza `""`, `null`, `Authenthi/Login`, `Cuenta/Contrasena`, `Recuperacion/Solicitud`, `Ordenes/../Usuarios`, `Ordenes/%2e%2e/x`, `Ordenes\\x`, `Ordenes/12:x`, `Ordenes//12`, `Desconocido/1`.
- `MenuPorRolTests`: cada uno de los 8 roles incluye "Cambiar contraseña"; `SUPER_ADMIN` trae Inicio, Solicitudes y Órdenes de Trabajo y `Buscador = true`; los demás `Buscador = false`; con `debeCambiarContrasena = true` solo queda "Cambiar contraseña" y `Buscador = false`; todo par `(Controlador, Accion)` del menú existe como método público en el tipo `{Controlador}Controller` de la Web (reflexión sobre `typeof(AdminController).Assembly`).
- `ContrasenaTemporalWebTests`: con el claim, `Cuenta/CambiarContraseña`, `Login/CerrarSesion`, `/js/x.js` pasan; `Admin/Solicitudes` por navegador da 302 a `/Cuenta/CambiarContraseña`; el mismo con `X-Requested-With: fetch` o `Accept: application/json` da 403 con `cambiarContrasena: true`; sin el claim todo pasa.
- `LoginServiceTests` (con `IApiService` falso y un `HttpContext` con `AddAuthentication().AddCookie()`): el cuerpo enviado a la API lleva `Rol = null`; con `debeCambiarContrasena: true` la identidad firmada trae el claim `CambiarContrasena`; sin él, no.
- `CuentaControllerTests` (con `IApiService` y `ILoginService` falsos): confirmación distinta, 7 y 257 caracteres → la vista con error y la API no se llama; 204 → `CerrarSesionAsync` llamado y redirección a `Login/Index` con `contrasenaCambiada=true`; 400 con `{ mensaje }` → ese mensaje en el modelo; sin conexión → mensaje de conexión.
- `ApiServiceReenviarTests` (con un `HttpMessageHandler` falso): el JWT viaja como `Bearer`; no se copia `Cookie`; el cuerpo y el `Content-Type` llegan intactos; `HttpRequestException` → `null`.
- Recuperación: `POST RecuperarContraseña` responde igual con 204 y con 429 mostrando el mensaje de la API; `Restablecer` GET trae `Cache-Control: no-store` y `Referrer-Policy: no-referrer`.

- [ ] **Paso 1:** escribir las pruebas; `dotnet test SistemaSolicitudes.Tests --filter "FullyQualifiedName~SistemaSolicitudes.Tests.Web"` → deben compilar y pasar.
- [ ] **Paso 2: comprobar que no son vacías**: romper a propósito una regla (por ejemplo quitar `..` del rechazo de `RutaProxy`) y ver que su prueba falla; restaurar.
- [ ] **Paso 3:** `dotnet test` completo → las 1272 pruebas anteriores más las nuevas, todas en verde.

---

## Tarea 10: Verificación a mano y cierre

- [ ] **Paso 1: levantar** la API local (`SolicitudesApiWeb`) y la Web, con un `SUPER_ADMIN` de prueba (`Scripts\DatosPrueba.sql`).
- [ ] **Paso 2: recorrer** del spec: login normal; login con contraseña temporal (redirige, cambia, vuelve a pedir login con el aviso); cambio voluntario desde el menú; "olvidé mi contraseña" con SMTP apagado (mismo mensaje); `Restablecer` con un token generado a mano (el token desaparece de la barra, contraseña cambiada, aviso en login); `Restablecer` sin token; subida y descarga por `/Proxy/...` (por ejemplo un PDF de `Ordenes/{n}/Cierre` o `Reportes/Ordenes`); 401 al vencer el token.
- [ ] **Paso 3: responsivo.** Login, cambiar contraseña, recuperar y restablecer a 360, 768 y 1280 px, sin scroll horizontal. Usar el navegador (`claude-in-chrome`) si David lo autoriza.
- [ ] **Paso 4: no verificable** sin SMTP real: que el correo llegue y que el enlace abra `Restablecer` desde el teléfono. Decírselo a David.
- [ ] **Paso 5: memoria.** Si David dice "guarda todo", actualizar `estado-sesion-2026-11-18.md`, `rutas-del-proyecto.md` y `MEMORY.md` con la base de pantallas.
- [ ] **Paso 6: commit y push** solo si David los pide: mensaje en español, sin `Co-Authored-By`, sin `.vscode\` ni `Scripts\crear-perfil-vscode.ps1`.

---

## Autorrevisión

- **Cobertura del spec:** metas 1 (T2), 2 (T2, T3, T4), 3 (T4), 4 (T2 enlace, T5), 5 (T7, T8), 6 (T1, T6), 7 (T1 menú, `Roles.Destinos` sin tocar y `ControladorPantalla` en T4/T6). Antimetas: JWT solo en cookie (T7 paso 3, T2); proxy sin acceso nuevo (T7 lista y revisión); token fuera de URL/logs (T5); móvil (T4, T10).
- **Sin cubrir a propósito:** pantallas de los roles, reescribir `AdminController`, SMTP, cambios en la API.
- **Decisiones del plan que David no vio:** tiempo de espera 30 s normal y 120 s hasta recibir encabezados en el proxy; límite de 32 MB; en estado de contraseña temporal el menú solo muestra "Cambiar contraseña"; pruebas diferidas a la Tarea 9 por tu regla de no escribirlas sin permiso.
