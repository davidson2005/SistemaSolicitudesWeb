# Jefe ejecutor, vistas sin conectar — Plan de implementación

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Habilitar JEFE_EJECUTOR en la Web con Por aceptar, Autorizaciones, Por cerrar, Préstamos y las tres compartidas.

**Architecture:** `wwwroot\js\Encargado\encargado.js` (pura), `fuenteEncargado.js` (memoria, `conectado: false`), un script por pantalla; `Views\Encargado\*.cshtml`; `Controllers\Encargado\EncargadoController.cs`; CSS `wwwroot\css\Encargado\Encargado.css`. Reusa `Subdirector\vistoBueno.js`, `JefeArea\resolucion.js`, `Solicitante\aviso.js`.

**Spec:** `docs\superpowers\specs\2026-12-11-jefe-ejecutor-design.md`

## Global Constraints

Mensajes y orden de la API (spec). Nada nuevo llama a la API (salvo la vista compartida de Asignar técnico, que ya estaba conectada). Sin commits. Reglas de la casa y del subdirector.

## Review Focus

1. Crear orden: externa sin proveedor o contacto; Programada sin programa; cambiar de interna a externa limpia el técnico; trabajo de 201 caracteres con espacios a los lados.
2. Cierre: la contraseña nunca queda en el DOM tras cerrar el bloque, cambiar de orden o una acción; con herramientas sin devolver no se deja cerrar.
3. Préstamos: pérdida sin observación; recibir con condición distinta; cobro sin valor de reposición.
4. Doble clic en cada acción; cambiar de pestaña con un motivo escrito lo limpia.
5. Login y acceso: JEFE_EJECUTOR entra a Por aceptar y a las compartidas; no entra a las del SUPER_ADMIN; nadie más entra a las suyas.

---

### Task 1: lógica pura `encargado.js`

Produce: `validarRechazoSolicitud(motivo)`, `validarOrden(datos, { tiposServicio, tecnicos })` → `{campo, mensaje}`|null, `validarMotivoAutorizacion(accion, motivo)` (`rechazo|reabrir|cancelar`), `validarCierre(contrasena)`, `validarNoCierre(motivo)`, `validarPrestamo(accion, { texto, condicionId }, { condiciones })` (`rechazo|devolucion|perdida|cobro`), `montoACobrar(prestamo)`, `textoResultado(accion, id, conectado)`, `textoCarga(tecnico)`, constantes de límites y listas (`GESTIONES`, `PROGRAMAS`).

- [ ] Pruebas `SistemaSolicitudes.Tests\Web\Js\encargado.test.js` (fallan), luego el código.

### Task 2: fuente `fuenteEncargado.js`

Produce `crear()` con `conectado: false` y: `solicitudesPorAceptar()`, `solicitudesSinOrden()`, `solicitud(folio)`, `catalogosOrden()` → `{ tiposServicio, tecnicos }` (con carga), `aceptar(folio)`, `rechazarSolicitud(folio, motivo)`, `crearOrden(datos)`; `porValidar()`, `rechazadas()`, `detalleOrden(n)`, `dictamen(n)`, `autorizacion(n)`, `validar(n)`, `rechazarAutorizacion(n, motivo)`, `reabrir(n, nota)`, `cancelarOrden(n, motivo)`; `porCerrar()`, `materiales(n)`, `prestamosDeOrden(n)`, `cerrar(n, contrasena)`, `noCerrar(n, motivo)`; `prestamos(estado)`, `condiciones()`, `entregar(id)`, `rechazarPrestamo(id, motivo)`, `recibir(id, datos)`, `perdida(id, observacion)`, `cobrar(id, observaciones)`. Cada acción valida con Task 1 (400 con `.campo`) y no cambia nada.

- [ ] Pruebas `fuenteEncargado.test.js` (fallan), luego el código.

### Task 3: rol, controlador, menú, compartidas y "Por aceptar"

Menú: "Por aceptar" (`bi-inbox`), "Autorizaciones" (`bi-clipboard-check`), "Por cerrar" (`bi-flag`), "Préstamos" (`bi-tools`), "Asignar técnico" (`bi-person-gear`), "Compras recibidas" (`bi-truck`), "Reportes" (`bi-file-earmark-bar-graph-fill`). Acciones compartidas con `VistaPantalla("~/Views/JefeOficina/AsignarTecnico.cshtml")` y `~/Views/Admin/{Compras,Reportes}.cshtml`. Pruebas: menú y controlador, login (`UnRolSinPantallaNoInicia` pasa a un rol desconocido), acceso en los dos sentidos, Por aceptar con sus controles; vigilancias con la carpeta `Encargado` y los globales `Encargado`, `FuenteEncargado`.

- [ ] Pruebas (fallan), luego código; suite completa.

### Task 4: Autorizaciones y Por cerrar

- [ ] Pruebas de integración de las dos vistas (fallan), luego vistas y scripts; suite completa.

### Task 5: Préstamos

- [ ] Prueba de integración (falla), luego vista y script; suite completa.

### Task 6: navegador

- [ ] Iniciar sesión con el usuario de prueba del jefe ejecutor; recorrer las siete pantallas; 360 px.
