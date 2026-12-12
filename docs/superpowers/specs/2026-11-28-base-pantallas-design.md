# Base de las pantallas web por rol: diseño

Fecha: 2026-11-28. Alcance: solo la base. Las pantallas de cada rol se hacen después, en este orden: solicitante, jefe de área, jefe de oficina y técnico; luego subdirector, finanzas y jefe ejecutor; al final `SUPER_ADMIN` (usuarios, áreas y bitácora).

## Intención

La API ya está completa (8 roles), pero la Web solo deja entrar a `SUPER_ADMIN`. Antes de construir las 26 pantallas del canvas hace falta una base común, para no copiar en cada rol el manejo de sesión, de contraseñas ni de llamadas a la API. La Web es multidispositivo (teléfono, tableta, escritorio): sin scroll horizontal, controles táctiles, `viewport` con `width=device-width, initial-scale=1.0`.

## Metas

1. Login sin selector de rol (la API lo acepta opcional y el rol de cada usuario es único).
2. Contraseña temporal: el login recibe `debeCambiarContrasena`, la sesión queda marcada y toda la Web lleva al usuario a cambiarla. Al cambiarla se cierra la sesión y se pide entrar de nuevo, porque la API invalida los tokens anteriores.
3. Cambiar contraseña también de forma voluntaria, para cualquier rol.
4. "Olvidé mi contraseña" y `Restablecer` (hoy el enlace del login está roto).
5. Un proxy genérico hacia la API que maneje JSON, subida de archivos y descarga de PDF.
6. Un solo layout con el menú según el rol, tomado de `_LayoutAdmin.cshtml`.
7. Habilitar un rol nuevo debe costar: su controlador, sus vistas, su entrada en `Roles.Destinos` y su menú.

## No metas

- Las pantallas de los roles (cada una llega en su tramo).
- Reescribir `AdminController` o sus vistas. Siguen funcionando como están.
- Configurar SMTP: sin él, `RecuperarContraseña` responde igual pero no llega correo.
- Cambiar la API.

## Antimetas (fracaso aunque compile)

- Que el JWT llegue al JavaScript del navegador. Se queda en la cookie `HttpOnly`.
- Que el proxy dé acceso a algo que el usuario no podía pedir ya. La API sigue decidiendo por rol con el JWT.
- Que el token de recuperación quede en el servidor web, en sus logs o en el historial del navegador.
- Que algo no se pueda usar en el teléfono.

## Restricciones

- La Web no toca la base de datos: todo pasa por la API (`ApiService`).
- Cookie `Secure` en producción; sesión de 3 horas, igual que el JWT.
- `Roles.Destinos` sigue siendo la única puerta: un rol sin pantalla se rechaza en el login.
- `Views\Admin` carga `_LayoutAdmin` mediante su `_ViewStart`; no se puede romper.

## Opciones consideradas

- **A. Un controlador por rol con una clase base que reenvía a la API** (patrón de `AdminController`). Explícito, pero con 8 roles y decenas de endpoints repite casi el mismo código y hay que tocar C# por cada pantalla nueva.
- **B. Un solo proxy genérico `/Proxy/{**ruta}`** (elegida por David el 2026-11-28). Un único lugar para JSON, multipart y descargas; los controladores por rol solo devuelven vistas. Pide antiforgery en todo lo que no sea GET, lista de rutas permitidas y rechazar rutas raras.

## Diseño

Rutas dentro de `SistemaSolicitudesWeb\`.

**Proxy.** `Controllers\Proxy\ProxyController.cs`, `[Authorize]`, ruta `Proxy/{**ruta}`, métodos GET, POST, PUT y DELETE.
- Reenvía a `api/{ruta}` más la query. Solo acepta que el primer segmento esté en una lista (Solicitudes, Ordenes, Dashboard, Catalogos, CatalogosAdmin, Busqueda, Reportes, Usuarios, Areas, Bitacora, Herramientas, Materiales y Prestamos (el cierre de órdenes va por `Ordenes/{n}/Cierre`); los nombres exactos salen de los controladores de la API). `Authenthi`, `Recuperacion` y `Cuenta` quedan fuera: tienen su propio flujo en la Web. Cada segmento debe cumplir `^[A-Za-z0-9_-]+$`; cualquier otra cosa (`..`, `%2e`, `\`, `:`) da 400.
- `[AutoValidateAntiforgeryToken]`: POST, PUT y DELETE llevan el encabezado `RequestVerificationToken` (`apiClient.js` ya lo manda si la página tiene `@Html.AntiForgeryToken()`; el layout lo trae).
- Reenvía el cuerpo como flujo con su `Content-Type` (JSON o multipart) sin leerlo entero en memoria. El límite de tamaño de la petición es el mayor de los de la API (32 MB, el dictamen con fotos); cada acción de la API hace cumplir el suyo.
- La respuesta vuelve con su código, `Content-Type` y `Content-Disposition`, como flujo. No se reenvían `Cookie` ni encabezados propios de la conexión.
- 401 de la API: cierra la sesión y devuelve 401. 403 con `cambiarContrasena`: pasa tal cual.
- Para esto `IApiService` gana un método que reenvía la petición cruda y devuelve la respuesta como flujo; los demás métodos no cambian. El tiempo de espera de 30 s se sube para las subidas y el PDF (cifra en el plan).

**Cliente.** `wwwroot\js\apiClient.js` gana: redirigir a `Cuenta/CambiarContraseña` si recibe 403 con `cambiarContrasena`; `postForm` (FormData sin `Content-Type` manual); `descargar` (para PDF).

**Login.**
- `ViewModels\LoginViewModels\ViewModelsLogin.cs`: se quitan `Rol` y `Recordarme` (la cookie ya es persistente; el checkbox no hacía nada).
- `Services\Login\LoginService.cs`: manda `Rol = null`; lee `DebeCambiarContrasena` (se agrega a `Services\Api\Dtos\LoginRespuestaDto.cs`) y, si es true, agrega el claim `CambiarContrasena`.
- `Views\Login\Index.cshtml`: sin selector de rol; muestra el aviso "Contraseña actualizada, inicia sesión" cuando viene `?contrasenaCambiada=true`.

**Contraseña temporal.** Un middleware (`Middleware\ContrasenaTemporalWeb.cs`) revisa el claim: si está, solo deja pasar `Cuenta/CambiarContraseña`, cerrar sesión, los archivos estáticos y el login; una página redirige a `Cuenta/CambiarContraseña`; una petición de JavaScript (`X-Requested-With: fetch` o `Accept: application/json`) recibe 403 `{cambiarContrasena:true}`.

**Cuenta.** `Controllers\Cuenta\CuentaController.cs` y `Views\Cuenta\CambiarContraseña.cshtml` (formulario HTML normal, con la regla de 8 a 256 caracteres y confirmación; funciona sin JavaScript). POST llama a `PUT api/Cuenta/Contrasena` con `{contrasenaActual, contrasenaNueva}`. Con 204: cierra sesión y redirige a `Login/Index?contrasenaCambiada=true`. Con error: muestra el mensaje de la API. Disponible para todos los roles.

**Recuperación (anónima).** `Controllers\Cuenta\RecuperacionController.cs`:
- `RecuperarContraseña` (GET y POST): pide el correo, llama a `api/Recuperacion/Solicitud` y siempre muestra el mismo mensaje. Un 429 de la API se muestra con su mensaje.
- `Restablecer` (GET): vista con `Cache-Control: no-store` y `Referrer-Policy: no-referrer`. Su JavaScript lee `#token=`, lo borra de la barra con `history.replaceState`, y envía por `fetch` POST (con antiforgery) a una acción de la Web que llama a `api/Recuperacion/Contrasena`. El token viaja en el cuerpo, nunca en la URL de la Web.
- El enlace de login `asp-action="RecuperarContraseña"` pasa a apuntar a esta acción.

**Layout y menú.**
- `Views\Shared\Administrador\_LayoutAdmin.cshtml` se generaliza a `Views\Shared\_LayoutApp.cshtml`. `Views\Admin\_ViewStart.cshtml` se actualiza a la nueva ruta.
- `Services\Menu\MenuPorRol.cs`: devuelve, por rol, la lista (texto, ícono, controlador, acción). Hoy solo `SUPER_ADMIN` con las acciones que sí existen (Inicio, Solicitudes, Órdenes). Se quitan los enlaces rotos a `Admin/Reportes`, `Admin/Herramientas` y `Admin/Empleados`, que vuelven con su pantalla. Todos los roles tienen "Cambiar contraseña" y "Cerrar sesión".
- El buscador de la barra superior solo aparece si el menú del rol lo declara.
- `Controllers\ControladorPantalla.cs`: clase base con el método que hoy es `VistaAdmin` (devuelve vista completa o parcial según `X-Requested-With: fetch`, para `Navegacion.js`). `AdminController` hereda de ella y borra su copia.
- Nombre del rol en la barra: se muestra con un texto legible ("Jefe de oficina"), no con el nombre técnico.

## Verificación

- Pruebas automáticas, si el proyecto de pruebas puede referenciar la Web: validador de rutas del proxy (acepta lo permitido, rechaza `..`, `%2e`, `\`, vacío, segmentos fuera de la lista) y `MenuPorRol` (cada rol con su menú y ningún enlace a acciones inexistentes). Si no puede, queda dicho.
- A mano, con la API local y un `SUPER_ADMIN` de prueba: login con contraseña normal; login con contraseña temporal (redirige, cambia, vuelve a pedir login); cambio voluntario; "olvidé" con SMTP apagado; `Restablecer` con un token generado a mano; subida y descarga por el proxy; 401 al vencer el token.
- Responsivo: login, cambiar contraseña, recuperar y restablecer a 360, 768 y 1280 px, sin scroll horizontal.
- No se puede verificar sin SMTP real: que el correo de recuperación llegue y que el enlace abra `Restablecer` desde el teléfono.

## Para el constructor

Decide él: lista exacta de segmentos permitidos (leer los controladores de la API), el límite de tamaño y el tiempo de espera del proxy, estilos de las vistas nuevas (reutilizar `Login\Index.css` y `Admin.css`), mensajes de error, y los textos de las vistas.

## Llamadas que hizo Claude (David puede corregirlas)

- Quitar el checkbox "Recordarme" junto con el selector de rol.
- Cambiar contraseña con formulario normal (sin JavaScript) y no con `fetch`.
- Cerrar sesión tras cambiar la contraseña, aunque la API ya invalide el token.
- No extender `Roles.Destinos` en la base: cada rol se habilita con su pantalla.
- El buscador de la barra solo donde el menú lo declare.
