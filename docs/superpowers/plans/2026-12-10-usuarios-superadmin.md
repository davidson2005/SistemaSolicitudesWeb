# Usuarios y técnicos (SUPER_ADMIN), vista sin conectar — Plan de implementación

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Pantalla "Usuarios" del SUPER_ADMIN (lista y detalle, alta, edición, baja, reactivación y contraseña temporal) con datos de ejemplo en memoria, sin llamar a la API.

**Architecture:** Tres scripts en `wwwroot\js\Usuarios\`: `usuarios.js` (lógica pura: roles, filtros, validaciones con los mensajes de la API, generador de contraseña), `fuenteEjemplo.js` (datos de ejemplo y un almacén en memoria con la MISMA forma que tendrá el cliente de `api/Usuarios`: métodos async que devuelven `UsuarioDto` o lanzan `Error` con `.status`) y `Usuarios.js` (la pantalla, que solo habla con la fuente). Al conectar se reemplaza `fuenteEjemplo.js` por una fuente que llame a `/Proxy/Usuarios`. Vista `Views\Admin\Usuarios.cshtml` con el patrón `JA-*` y CSS propio.

**Tech Stack:** ASP.NET Core MVC (Razor), Bootstrap 5.3.3 (modal), JavaScript sin framework, xUnit + `node:test`.

**Spec:** `docs\superpowers\specs\2026-12-10-usuarios-superadmin-design.md`

## Global Constraints

- Nada llama a la API ni al proxy. Aviso fijo arriba: `Vista de muestra: los cambios no se guardan.`
- Límites y mensajes idénticos a `UsuarioService`: nombre ≤25 (`Escribe el nombre.` / `El nombre no puede pasar de 25 caracteres.`), apellido ≤50, correo ≤50 (`El correo no tiene un formato válido.`, `Ya existe un usuario con ese correo.` sin distinguir mayúsculas), contraseña 8 a 256 (`La contraseña debe tener al menos 8 caracteres.` / `La contraseña no puede pasar de 256 caracteres.`), motivo de baja obligatorio ≤300 (`Escribe el motivo de la baja.` / `El motivo no puede pasar de 300 caracteres.`), `No puedes desactivar tu propia cuenta.`, `Es el único administrador activo. Crea otro antes de quitarle el acceso.`, `El usuario ya está desactivado.`, `El usuario ya está activo.`
- Roles fijos: `[{id:1,clave:'SUPER_ADMIN',texto:'Super administrador'},{id:2,'TECNICO','Técnico'},{id:3,'JEFE_EJECUTOR','Jefe ejecutor'},{id:4,'SOLICITANTE','Solicitante'},{id:5,'JEFE_AREA_SOLICITANTE','Jefe de área'},{id:6,'JEFE_OFICINA','Jefe de oficina'},{id:7,'SUBDIR_ADMIN','Subdirector administrativo'},{id:8,'FINANZAS','Finanzas'}]` (textos de `Roles.NombreLegible`).
- Contraseña generada: 12 caracteres de `abcdefghijkmnpqrstuvwxyzABCDEFGHJKLMNPQRSTUVWXYZ23456789` con `crypto.getRandomValues` y rechazo de bytes ≥ 216 (sin sesgo de módulo).
- Reglas de la casa: `textContent` siempre; `aria-disabled` + clase `disabled`; `bootstrap` solo dentro de funciones; raíz propia y `window.__usuariosCancelar` para `Navegacion.js`; regiones `role=status`/`role=alert` presentes y vacías desde el inicio; la confirmación de baja deja "No" en la caja del botón que reemplaza (`.Sol-Ranura` / `.Sol-Oculto` de `Solicitante.css`).
- Guías aplicadas: filtros dentro de `<search>`; correo `type="email"` con `spellcheck="false"` y `autocomplete="off"` (es la cuenta de otra persona); contraseña `autocomplete="new-password"` con botón `type="button"` y `aria-pressed` para mostrarla; botón Copiar con `navigator.clipboard.writeText`, burbuja `role=status` fuera del botón, mensaje de fallo, sin deshabilitar el botón.
- Sin commits hasta que David los pida.

## Review Focus

1. **Doble clic en "Dar de baja"**: el segundo clic cae en "No" (misma caja), nunca en "Sí, dar de baja".
2. **Editar el correo al mismo correo con otras mayúsculas**: no es "repetido" (se excluye el propio usuario).
3. **Filtro activo y la persona recién dada de baja**: con "Activos" la persona sale de la lista; el detalle muestra su nuevo estado y el foco no cae a `<body>`.
4. **Navegar a otra pantalla con el modal abierto**: `Navegacion.js` limpia modales; el script no debe escribir en la vista vieja.
5. **Copiar sin permiso del portapapeles**: se ve y se anuncia "No se pudo copiar"; la contraseña sigue a la vista para copiarla a mano.

---

### Task 1: Lógica pura (`usuarios.js`)

**Files:**
- Create: `SistemaSolicitudesWeb\wwwroot\js\Usuarios\usuarios.js`
- Create: `SistemaSolicitudes.Tests\Web\Js\usuarios.test.js`

**Interfaces:**
- Produces `window.Usuarios` / `module.exports`:
  - `ROLES` (arreglo de Global Constraints), `textoRol(rolId: number): string` (desconocido → `'Sin rol'`)
  - `nombreCompleto(u): string` → `'Nombre Apellido'`
  - `filtrar(lista, { texto = '', rolId = null, estado = 'activos' }): UsuarioDto[]` — `estado` ∈ `activos|inactivos|todos`; `texto` recortado, sin distinguir mayúsculas, busca en nombre, apellido, nombre completo y correo; ordena por apellido y luego nombre con `localeCompare('es')`; no modifica `lista`.
  - `validarUsuario(datos, { lista, idActual = null, conContrasena }): { campo, mensaje } | null` — `campo` ∈ `nombre|apellido|correo|rolId|contrasena`; recorta antes de medir; correo con el mismo criterio de la API (tiene `@`, sin espacios, `algo@algo.algo`); rol debe existir (`El rol elegido no existe.`).
  - `validarMotivo(motivo): string | null`
  - `motivoParaNoDarDeBaja(usuario, { lista, miId }): string | null` — en el orden de `UsuarioService.DesactivarAsync`: ya inactivo, propia cuenta, único SUPER_ADMIN activo (este último no se alcanza con "tú" activo, pero se conserva para que la lógica sea la de la API).
  - `motivoParaNoCambiarRol(usuario, nuevoRolId, { lista }): string | null` — como `ActualizarAsync`: si cambia el rol de un SUPER_ADMIN activo y no queda otro SUPER_ADMIN activo → `'Es el único administrador activo. Crea otro antes de quitarle el acceso.'`. Cambiarse el propio rol habiendo otro administrador se permite (igual que la API).
  - `generarContrasena(llenar = b => crypto.getRandomValues(b)): string`

- [ ] **Step 1: Pruebas que fallan** (`usuarios.test.js`; un `test()` por idea):
  - `textoRol(2) === 'Técnico'`, `textoRol(99) === 'Sin rol'`, `ROLES.length === 8`.
  - `filtrar`: con `estado:'activos'` excluye inactivos; `'inactivos'` solo inactivos; `rolId:2` solo técnicos; `texto:'  VEGA '` encuentra "Carlos Vega" por apellido y `texto:'carlos.vega@'` por correo; el orden es por apellido (`['Álvarez','Méndez','Vega']`); la lista original no cambia (`deepEqual` con una copia previa).
  - `validarUsuario`: nombre vacío → `{campo:'nombre', mensaje:'Escribe el nombre.'}`; nombre de 26 → `'El nombre no puede pasar de 25 caracteres.'`; `'  Ana  '` con 25 caracteres útiles pasa; correo `'ana@'` → `'El correo no tiene un formato válido.'`; correo `'ANA@ITC.MX'` con `ana@itc.mx` en la lista → `'Ya existe un usuario con ese correo.'`; el mismo caso con `idActual` del dueño → `null`; `rolId: 9` → `'El rol elegido no existe.'`; `conContrasena:true` y contraseña de 7 → `'La contraseña debe tener al menos 8 caracteres.'`; de 257 → `'La contraseña no puede pasar de 256 caracteres.'`; datos completos y válidos → `null`.
  - `validarMotivo('  ')` → `'Escribe el motivo de la baja.'`; 301 → `'El motivo no puede pasar de 300 caracteres.'`; 300 → `null`.
  - `motivoParaNoDarDeBaja`: propia cuenta → `'No puedes desactivar tu propia cuenta.'`; único SUPER_ADMIN activo (lista con ese admin activo y otro inactivo, `miId` de un tercero) → `'Es el único administrador activo. Crea otro antes de quitarle el acceso.'`; inactivo y propio a la vez → gana `'El usuario ya está desactivado.'` (orden de la API); técnico activo → `null`.
  - `motivoParaNoCambiarRol`: único admin activo pasando a Técnico → mensaje del último administrador; el mismo con otro admin activo → `null`; mismo rol → `null`; un técnico cambiando a Solicitante → `null`.
  - `generarContrasena`: 12 caracteres, todos del alfabeto; con un `llenar` falso que primero da bytes 216..255 y luego 0..11 el resultado es `'abcdefghijkm'` (los rechazados no se usan); 200 llamadas reales sin repetirse.

- [ ] **Step 2:** `node --test SistemaSolicitudes.Tests/Web/Js/usuarios.test.js` → FAIL (`Cannot find module`).
- [ ] **Step 3:** Implementar `usuarios.js` (IIFE como `cancelacion.js`).
- [ ] **Step 4:** `node --test SistemaSolicitudes.Tests/Web/Js` → todo PASS.

---

### Task 2: Datos de ejemplo y almacén en memoria (`fuenteEjemplo.js`)

**Files:**
- Create: `SistemaSolicitudesWeb\wwwroot\js\Usuarios\fuenteEjemplo.js`
- Create: `SistemaSolicitudes.Tests\Web\Js\fuenteEjemplo.test.js`

**Interfaces:**
- Consumes: `Usuarios.validarUsuario`, `validarMotivo`, `motivoParaNoDarDeBaja`, `generarContrasena` (en Node vía `require('./usuarios.js')`; en el navegador `window.Usuarios`).
- Produces `window.FuenteUsuarios = { crear(semilla?) }` / `module.exports = { crear, EJEMPLO }`. `crear()` devuelve una fuente nueva con copia profunda de `EJEMPLO` (`structuredClone`):
  - `miId: number` (el administrador de ejemplo que "inició sesión")
  - `async listar(): UsuarioDto[]` (copias), `async areas(): {id, nombre}[]`
  - `async crear(datos): UsuarioDto` (id siguiente, `activo:true`, `fechaCreacion` = ahora ISO, `rol` y `area` resueltos)
  - `async actualizar(id, datos): UsuarioDto` (aplica `motivoParaNoCambiarRol`)
  - `async desactivar(id, motivo): UsuarioDto`, `async reactivar(id): UsuarioDto`
  - `async restablecer(id): { contrasenaTemporal }`
  - Errores: `Error` con `.status` 400 (validación, `.campo` incluido), 404 (`No existe el usuario {id}.`) o 409 (correo repetido, baja no permitida, ya activo).
- Cada método lleva encima `// CONECTAR: <MÉTODO> <ruta>` (convención del diseño del subdirector, se busca con `grep "CONECTAR:"`): `GET api/Usuarios`, `GET api/Catalogos/Areas`, `POST api/Usuarios`, `PUT api/Usuarios/{id}`, `PUT api/Usuarios/{id}/Desactivacion`, `PUT api/Usuarios/{id}/Reactivacion`, `PUT api/Usuarios/{id}/Contrasena`.
- `EJEMPLO`: 12 usuarios con nombres en español (al menos 4 técnicos, uno por cada rol, uno inactivo, el administrador "tú" con id 1 y un segundo administrador activo), 6 áreas (`Dirección General`, `Laboratorio de Redes`, `Centro de Cómputo Principal`, `Taller de Electrónica`, `Mantenimiento`, `Recursos Financieros`), correos `@itcampeche.edu.mx`.

- [ ] **Step 1: Pruebas que fallan:** dos fuentes no comparten datos (cambiar una no cambia la otra ni `EJEMPLO`); `listar()` devuelve copias; `crear` válido aparece en `listar()` con `rol` y `area` en texto y `activo:true`; `crear` con correo repetido rechaza `{status:409, message:'Ya existe un usuario con ese correo.'}`; `crear` con nombre vacío rechaza `{status:400, campo:'nombre'}`; `actualizar` cambia rol y área; `actualizar` del único admin activo a Técnico (fuente con el otro admin dado de baja antes) → 409 con el mensaje del último administrador; `desactivar(miId, 'x')` → 409 propia cuenta; `desactivar(id, '')` → 400 motivo; `desactivar` válido deja `activo:false`; `reactivar` de un activo → 409 `'El usuario ya está activo.'`; `restablecer` devuelve 12 caracteres; id inexistente → 404 con el texto exacto.
- [ ] **Step 2:** `node --test SistemaSolicitudes.Tests/Web/Js/fuenteEjemplo.test.js` → FAIL.
- [ ] **Step 3:** Implementar.
- [ ] **Step 4:** `node --test SistemaSolicitudes.Tests/Web/Js` → PASS.

---

### Task 3: Pantalla, menú y controlador

**Files:**
- Modify: `SistemaSolicitudesWeb\Controllers\Admin\AdminController.cs` (acción `Usuarios()` → `VistaPantalla()`)
- Modify: `SistemaSolicitudesWeb\Services\Menu\MenuPorRol.cs` (`new("Usuarios", "bi-people-fill", "Admin", "Usuarios")` después de "Órdenes de Trabajo")
- Create: `SistemaSolicitudesWeb\Views\Admin\Usuarios.cshtml`
- Create: `SistemaSolicitudesWeb\wwwroot\js\Usuarios\Usuarios.js`
- Create: `SistemaSolicitudesWeb\wwwroot\css\Usuarios\Usuarios.css`
- Modify: `SistemaSolicitudes.Tests\Web\MenuPorRolTests.cs`, `SistemaSolicitudes.Tests\Web\IntegracionWebTests.cs`, `SistemaSolicitudes.Tests\Web\Js\sinInnerHTML.test.js` y `sinBootstrapAlCargar.test.js` (carpeta `Usuarios` en `CARPETAS`; globales `Usuarios`, `FuenteUsuarios`, `crypto`, `navigator`)

**Interfaces:**
- Consumes: `window.Usuarios.*`, `window.FuenteUsuarios.crear()`, `AvisoError` (`wwwroot\js\Solicitante\aviso.js`), `Resolucion.unaALaVez` (`wwwroot\js\JefeArea\resolucion.js`).

**Vista (ids fijos):** raíz `#vistaUsuarios` con `data-vista="lista"`; aviso `.alert.alert-warning` con el texto de muestra; `#avisoResultado role=status`; `<search>` con `#buscarUsuario` (`type=search`), `#filtroRol` (`<select>` "Todos los roles" + 8), chips `.Sol-Filtro[data-estado=activos|inactivos|todos]`; `#resumenUsuarios role=status`; lista `#listaUsuarios` (`JA-Items`, botones `JA-Item` con nombre, rol · área y "Inactivo" en texto si aplica); detalle `#detalleUsuario` con `#detTitulo`, `dl` (correo, rol, área o "Sin área", alta, estado), botones `#btnEditar`, `#btnRestablecer`, ranura `#ranuraBaja` (`.Sol-Ranura`) con `#btnNoBaja` (`Sol-Oculto`) y `#btnDarDeBaja` / `#btnReactivar`; confirmación de baja `#confirmarBaja` (hidden) con `<label for="motivoBaja">Motivo de la baja</label><textarea id="motivoBaja" maxlength="300">`, `#errMotivo`, `#btnSiBaja`; confirmación de restablecer `#confirmarRestablecer` (hidden) con `#btnSiRestablecer`/`#btnNoRestablecer`; resultado `#contrasenaNueva` (hidden) con `<output id="textoContrasena">`, `#btnCopiar` y burbuja `#copiado role=status`; modal `#modalUsuario` con `<form id="formUsuario" novalidate>`: `#uNombre` (maxlength 25), `#uApellido` (50), `#uCorreo` (`type=email`, 50), `#uRol`, `#uArea` ("Sin área" + áreas), bloque `#bloqueContrasena` con `#uContrasena` (`type=password`, `autocomplete=new-password`, maxlength 256), `#btnVerContrasena` (`aria-pressed`), `#btnGenerar`, texto "La persona la cambiará al entrar.", `#errFormulario role=alert`; scripts en orden: `aviso.js`, `resolucion.js`, `usuarios.js`, `fuenteEjemplo.js`, `Usuarios.js`; CSS `Solicitante.css`, `JefeArea.css`, `Usuarios.css`.

**Comportamiento de `Usuarios.js`:** una fuente por visita (`FuenteUsuarios.crear()`); el buscador filtra al escribir (sin recargar); seleccionar marca `aria-current` y, angosto, cambia `data-vista`; tras guardar o cambiar estado: aviso en `#avisoResultado`, la lista se vuelve a filtrar y el detalle muestra al usuario; si el usuario ya no pasa el filtro, el detalle sigue mostrándolo hasta elegir otro; errores de la fuente con `.campo` marcan ese campo (`aria-invalid` + mensaje en `#errFormulario`) y lo enfocan; las acciones pasan por `Resolucion.unaALaVez`; el foco al cerrar el modal vuelve al botón que lo abrió o al nuevo elemento de la lista.

- [ ] **Step 1: Pruebas que fallan**
  - `MenuPorRolTests.SuperAdminVeInicioSolicitudesOrdenesYBuscador`: esperado `{ "Inicio", "Solicitudes", "Órdenes de Trabajo", "Usuarios", "Cambiar contraseña" }`.
  - `IntegracionWebTests.UnSuperAdminAbreUsuarios`: 200; contiene `Vista de muestra: los cambios no se guardan.` (comparando con `HtmlDecode`); `<search`; `#avisoResultado` con `role="status"` y sin `d-none`; `<input[^>]*id="uCorreo"[^>]*type="email"`; `<input[^>]*id="uContrasena"[^>]*autocomplete="new-password"`; `<button[^>]*id="btnVerContrasena"[^>]*aria-pressed="false"`; ranura `<div class="Sol-Ranura" id="ranuraBaja">` con `#btnNoBaja` (`Sol-Oculto`) antes de `#btnDarDeBaja`; `#copiado` con `role="status"` fuera del botón; orden de scripts `usuarios.js` y `fuenteEjemplo.js` antes de `Usuarios.js`, y `resolucion.js` antes de `Usuarios.js`; no contiene `/Proxy/`.
  - `UnSolicitanteNoEntraALasPantallasDeAdmin`: agregar `[InlineData("/Admin/Usuarios")]`.
- [ ] **Step 2:** `dotnet test SistemaSolicitudes.Tests --filter "FullyQualifiedName~SuperAdminVeInicio|FullyQualifiedName~UnSuperAdminAbreUsuarios|FullyQualifiedName~UnSolicitanteNoEntraALasPantallasDeAdmin"` → FAIL (la de menú por la opción, la de integración por 404, la de acceso porque `/Admin/Usuarios` aún no existe).
- [ ] **Step 3:** Acción, menú, vista, CSS y `Usuarios.js`. Antes de escribir: Context7 (Bootstrap 5.3 modal) ya consultado en esta sesión; guías `dialog`, `forms`, `autofill-sign-up-form`, `copy-button` ya leídas.
- [ ] **Step 4:** `dotnet test SistemaSolicitudes.Tests` y `node --test SistemaSolicitudes.Tests/Web/Js` → todo PASS (las vigilancias incluyen la carpeta nueva).

---

### Task 4: Verificación en el navegador

**Files:** ninguno (un arreglo va con su prueba en la Task que corresponda).

- [ ] **Step 1:** Levantar API y Web; entrar como `admin@sistemas.edu.mx` (contraseña en `docs\usuarios-de-prueba.md`); abrir "Usuarios" desde el menú (navegación sin recarga).
- [ ] **Step 2:** Filtros (texto, rol Técnico, estados), alta con "Generar" y "Mostrar", correo repetido marcado en su campo, edición, doble clic en "Dar de baja", baja con motivo, reactivar, restablecer y Copiar (y su fallo simulado reemplazando `navigator.clipboard.writeText`), los cinco puntos de Review Focus.
- [ ] **Step 3:** 360, 768 y 1280 px con el `<iframe>` fijo: sin desbordes; lista y detalle alternan en angosto con "Volver a la lista".
- [ ] **Step 4:** Parar mis servidores y cerrar la pestaña.
