# Jefe ejecutor (Encargado), vistas sin conectar — Diseño

Fecha: 2026-12-11. Encargo de David (2026-12-10): terminar todas las vistas que faltan, sin conectar, con lo que un usuario agradecería.

## Para qué

El jefe ejecutor (JEFE_EJECUTOR, "el Encargado" de Mantenimiento) recibe las solicitudes aprobadas, crea las órdenes, valida el dictamen (primer paso de la autorización del gasto), resuelve los rechazos, cierra las órdenes terminadas y atiende los préstamos de herramientas. La API ya tiene todo; el rol no tiene pantallas y hoy no puede iniciar sesión en la Web.

## Qué hace

Se habilita el rol (`Roles.Destinos[JefeEjecutor] = ("PorAceptar", "Encargado")`), con `EncargadoController` (`[Authorize(Roles = JEFE_EJECUTOR)]`). Todas las vistas nuevas siguen el patrón del subdirector: lista y detalle, franja "Datos de ejemplo", acciones que validan como la API y terminan en "Pendiente de conectar…" sin cambiar nada (`conectado: false`), enfriamiento contra el doble clic.

1. **Por aceptar** (`Encargado/PorAceptar`), dos pestañas:
   - *Por aceptar*: solicitudes que ya aprobó el jefe de área. Aceptar, o rechazar con motivo (obligatorio, hasta 250).
   - *Sin orden*: solicitudes aceptadas sin orden. "Crear orden" (modal): tipo de servicio, trabajo a realizar (hasta 200), tipo de mantenimiento (Preventivo, Correctivo, Solicitud, Programada; con Programada, el programa: Anual, Trimestral, Extraordinario, Infraestructura), prioridad (Normal/Urgente), interna o externa (la de la solicitud propuesta); interna: técnico opcional (sin técnico nace "Por asignar"; la lista dice la carga de cada técnico); externa: proveedor y contacto (hasta 100 cada uno).
   - Extra: tras aceptar se ofrece "Crear la orden ahora".
2. **Autorizaciones** (`Encargado/Autorizaciones`), dos pestañas:
   - *Por validar*: dictámenes con gasto. Validar (pasa al subdirector) o rechazar con motivo (hasta 500).
   - *Rechazadas*: con el motivo de quien rechazó. Reabrir con una nota o cancelar la orden con motivo (hasta 500).
3. **Por cerrar** (`Encargado/PorCerrar`): órdenes que el técnico terminó, con el trabajo realizado, los materiales y las herramientas sin devolver (si hay, se avisa: la API no deja cerrar). Cerrar con tu contraseña (en la vista de muestra NO se compara ni se guarda: el campo se vacía al cerrar o cambiar de orden y la pantalla lo dice) o "No cerrar" con motivo (hasta 500; la orden vuelve a En proceso). El "PDF de auditoría" queda fuera de esta pantalla: es de órdenes ya cerradas (ruling del 2026-12-11).
4. **Préstamos** (`Encargado/Prestamos`), tres pestañas:
   - *Pedidas*: entregar o rechazar con motivo (obligatorio, hasta 200).
   - *Prestadas*: recibir (condición opcional si regresó distinta, observaciones hasta 200) o reportar pérdida (observación obligatoria, hasta 200; se dice cuánto se cobraría: valor de reposición × piezas).
   - *Perdidas*: cobrar (observaciones opcionales, hasta 200).
5. **Compartidas**: "Asignar técnico" (la vista CONECTADA del jefe de oficina: la API ya deja al jefe ejecutor), "Compras recibidas" y "Reportes" (las vistas del administrador, sin conectar). Cada una con una acción en `EncargadoController` que renderiza la vista existente; no se amplía el `[Authorize]` de otros controladores.

## Reglas copiadas de la API

- Rechazar solicitud: "El motivo del rechazo es obligatorio."; hasta 250 medidos SIN recortar ([StringLength] de RechazarSolicitudDto).
- Crear orden: primero los atributos del DTO, en el orden REAL de ModelState (por largo del nombre de la propiedad y luego alfabético; comprobado contra la API local el 2026-12-11): "Selecciona si la orden es interna o externa.", "Selecciona el tipo de mantenimiento.", "Selecciona el tipo de servicio.", "El proveedor no puede pasar de 100 caracteres.", "Describe el trabajo a realizar.", "El trabajo a realizar no puede pasar de 200 caracteres.", "El contacto del proveedor no puede pasar de 100 caracteres."; luego el servicio: trabajo recortado, "Selecciona el tipo de mantenimiento.", "Selecciona el programa de mantenimiento.", "La prioridad no es válida.", "Selecciona si la orden es interna o externa.", "Selecciona un técnico activo.", "Escribe el nombre del proveedor externo.", "El nombre del proveedor no puede pasar de 100 caracteres.", "Escribe un teléfono o correo de contacto del proveedor.", "El contacto del proveedor no puede pasar de 100 caracteres.", "El tipo de servicio seleccionado no existe.".
- Autorización: "Escribe el motivo del rechazo.", "Escribe la nota para reabrir la autorización.", "Escribe el motivo de la cancelación.", "El motivo no puede pasar de 500 caracteres.".
- Cierre: "Escribe tu contraseña para cerrar la orden.", "Escribe el motivo por el que no cierras la orden.", "El motivo no puede pasar de 500 caracteres.", 409 "La orden tiene herramientas prestadas sin devolver. Recíbelas o repórtalas como perdidas antes de cerrarla.".
- Préstamos: "Escribe el motivo.", "Escribe la observación.", "El motivo no puede pasar de 200 caracteres.", "La observación no puede pasar de 200 caracteres.", "Las observaciones no puede pasar de 200 caracteres." (texto tal cual de la API), "La condición elegida no existe.".

## Huecos de la API para este rol (para conectar; decidir con David)

- Tipos de servicio: `GET api/Catalogos/TiposServicio` es solo SUPER_ADMIN y su `OpcionDto` no trae `activo`.
- Condiciones de herramienta: `CatalogosAdmin` es solo SUPER_ADMIN.
- Valor de reposición: `PrestamoDto` no lo expone (ni el que se fijó al perder, que es el que se cobra).
- Reportes compartido: los filtros salen de `Usuarios` y `Areas` (solo SUPER_ADMIN) y de `Catalogos/Edificios` (sin JEFE_EJECUTOR).
- `OrdenMaterialDto` trae `unidadMedida` y no trae `codigo`; `CargaTecnicoDto` trae `tecnicoId` y `ordenesAbiertas`.

## Fuera

Conectar a la API; cancelar una orden cualquiera fuera del flujo de rechazo (hoy lo hace el administrador en "Órdenes de Trabajo"); el panel de inicio del Encargado.

## Hecho a mi criterio

Un solo módulo de lógica pura (`wwwroot\js\Encargado\encargado.js`) y una sola fuente de ejemplo (`fuenteEncargado.js`) para las cuatro pantallas; reusar `vistoBueno.js` (fechas, moneda, pasos, enfriamiento) y la franja del subdirector.
