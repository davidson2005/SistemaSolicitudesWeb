# Plan del proyecto SistemaSolicitudesWeb (borrador)

Fecha del borrador: 2026-11-22. Base: SRS v2.1 (26/10/2026), decisiones del 2026-11-18 y el estado del código en la rama `mejoras-arquitectura`.

Este borrador no tiene fechas porque no se conoce la fecha límite. Las fases van ordenadas por dependencia. Cada fase termina en algo que se puede demostrar.

## 1. Estado actual

**Hecho y commiteado:** autenticación con JWT y hash de contraseñas, 8 roles con permisos por rol y por área, jerarquía de áreas, flujo de la solicitud (`PorAprobar` → `Pendiente` → `Aceptada`, con rechazo y cancelación), bitácora, crear orden sin técnico y asignarlo después, panel de control, búsqueda, vista Órdenes en la web.

**Hecho pero sin commit:** dictamen con 1 a 6 fotos de evidencia, almacén de archivos en disco y migración `DictamenYEvidencias`. La migración no está aplicada. Falta verificar que los triggers de inmutabilidad no bloquean los INSERT de EF.

**Hecho el 2026-11-27 (API, sin pantallas):** gestión de usuarios (alta, edición, baja y reactivación, contraseña temporal y cambio de la propia, `api/Usuarios` y `api/Cuenta/Contrasena`); herramientas con valor de reposición, altas y bajas de piezas con motivo (`api/Herramientas`); materiales con entradas de almacén (`api/Materiales`); préstamos: el técnico pide, el Encargado entrega, recibe, reporta pérdida y cobra (`api/Prestamos`); reportes de órdenes, préstamos y consumo de materiales por rango de fechas con filtros y PDF (`api/Reportes`); avisos por correo con la lista de RF-018, apagados hasta tener una cuenta SMTP (sección `Correo` de `appsettings`); el login ya no pide el rol; triggers contra el borrado de solicitudes, órdenes, préstamos y movimientos. Entidades `Usuario`, `Herramienta` y `OrdenHerramienta` encapsuladas.

**Recuperación de contraseña (2026-11-28):** "Olvidé mi contraseña" por correo (`POST api/Recuperacion/Solicitud` y `POST api/Recuperacion/Contrasena`, sin sesión): enlace de un solo uso, 30 minutos, solo se guarda su huella, 5 peticiones por correo en 15 minutos y la misma respuesta exista o no el correo. Con `Correo:Habilitado` en `true` el administrador ya no puede restablecer la contraseña del jefe ejecutor (la recupera él con su buzón); sin SMTP sigue pudiendo. Producción usa HTTPS (confirmado por David el 2026-11-28). El límite de 5 peticiones es por correo y por IP (la Web manda `X-Forwarded-For` y la API solo lo acepta de `ForwardedHeaders:ProxiesConocidos`), los enlaces vencidos se borran cada hora y `Correo:MaximoPorHora` limita los correos de recuperación que salen por hora (los que no caben esperan su turno). El correo de recuperación ya no va en memoria: la petición se guarda con un `Nonce` y el servicio de envíos calcula el token al mandarlo, así que sobrevive a un reinicio sin guardar el token.

**Hecho el 2026-11-28:** administración de catálogos (`api/CatalogosAdmin/{edificios|tipos-servicio|categorias|condiciones|estados}`, RF-004: lo que ya usa algún registro no se elimina y el estado `Activa` está protegido), consulta de la bitácora con filtros (`GET api/Bitacora`, RF-027), cola de correos persistente (el progreso se guarda en `ProgresoAvisos`; los correos de recuperación van en memoria a propósito porque llevan el token), el escudo en los PDF y en `SistemaSolicitudesWeb\wwwroot\img\escudo.jpg`, y la prueba de humo `Scripts\PruebaDeHumo.py` (recorre el ciclo completo con un usuario de cada rol; solo contra una base de PRUEBA).

**No existe:** pantallas web para 7 de los 8 roles.

## 2. El SRS necesita una versión 3.0

El SRS v2.1 describe un sistema de 4 roles y un flujo más corto. Antes de usarlo como base de pruebas hay que reconciliarlo. Propuesta para cada diferencia (cada una necesita tu confirmación):

| Tema | SRS v2.1 | Realidad acordada | Propuesta |
|---|---|---|---|
| Roles | 4 | 8 | Actualizar el SRS a 8 roles |
| Solicitud | `Pendiente`, `Rechazada`, `En atención`, `Completada`, `Cancelada` | `PorAprobar`, `Pendiente`, `Aceptada`, `Rechazada`, `Cancelada` | Usar los estados del código |
| Orden | `Asignada` a `Cerrada` | Añade `PorAsignar`, `EnDiagnostico`, `FinalizadaTecnico` | Usar los estados del código |
| Dictamen y evidencia | No existe | Obligatorio, con fotos | Añadir requisitos |
| Autorización de gastos | Fuera de alcance | Camino B con Vo. Bo. y Finanzas | Meter al alcance |
| Cierre | Encargado verifica, Administrador aprueba | El jefe ejecutor (el Encargado) cierra con su contraseña, en un solo paso | Decidido por David el 2026-11-26 (opción A); el SRS v3.0 debe decirlo |
| Correos (RF-018) | Obligatorio | Decidido mantenerlos (2026-11-22) | Mantener RF-018 y reescribir la lista de eventos para el flujo de 8 roles |
| Sesión (RF-001) | JWT 3 h y sesión web igual | JWT 3 h y cookie 8 h | Igualar a 3 h o añadir renovación |
| Estudiantes | No contemplados | Sin cuenta por ahora | Dejar anotado como supuesto |

Entregable: `SRS v3.0` con la tabla de trazabilidad actualizada. HECHO el 2026-11-26: `docs\SRS_SistemaSolicitudesWeb_ISO29148_v3.0.docx` (parte de la v2.1 y reconcilia las diferencias de esta tabla; agrega RF-029 a RF-033, BR-10, RNF-013 y RNF-014, retira RF-020, nueva Figura 1, tablas de estados y TC-041 a TC-047). Quedan supuestos S-01 a S-14 por validar con el Encargado. El 2026-11-26 se cerraron en el código los huecos que el SRS exigía: usuario desactivado sin acceso (login y JWT revisado en cada petición), cierre y autorización con cuenta y rol revisados en la base, cookie Secure y sesión de 3 h sin renovación, alertas con días hábiles y de herramientas perdidas, días estimados para el solicitante, contacto del proveedor (migración `ContactoDelProveedor`) y cancelación de una OT (`PUT api/Ordenes/{n}/Cancelacion`). El 2026-11-27 se cerró lo que faltaba: login sin rol (RF-001), triggers contra el borrado (RNF-010), herramientas, usuarios, reportes y correos (ver la sección de lo hecho arriba).

## 3. Fases

### Fase 0: cerrar lo abierto y arreglar lo urgente
1. Aplicar `DictamenYEvidencias`, probar los triggers con INSERT reales (al menos 2 fotos), verificar `dotnet build` y commitear.
2. Bloquear usuarios inactivos en `AuthService`, `OrdenService` y `DictamenService` (RF-026).
3. Crear `HomeController` y la vista `Error`, y corregir `View("Error!")`.
4. Corregir los permisos de `CatalogosController` para que Edificios y TiposServicio los puedan leer los roles que crean solicitudes y órdenes.
5. Quitar o implementar los enlaces rotos del menú y de las acciones rápidas del panel.

Salida: rama limpia y sin errores conocidos de seguridad.

### Fase 1: ciclo de vida de la orden (backend)
Tramo 3c: iniciar reparación, pausar, reanudar, finalizar con trabajo realizado, cancelar con motivo (RF-011, RF-023). Incluye `GET Ordenes/{numControl}` para el detalle.
Tramo 4 (hecho en el código el 2026-11-25, sin commit; migración `AutorizacionDeGastos` sin aplicar a la base local): autorización `PorValidar` → `PorVoBo` → `PorPresupuesto` → `Autorizada` o `Rechazada`, con partida y monto. Finanzas sube la cotización (PDF, JPG o PNG, 5 MB). Una orden externa nace en `PorVoBo` y entra a `EnProceso` al autorizarse. Tras un rechazo el jefe ejecutor reabre o cancela. Cada decisión queda en la tabla inmutable `DecisionesAutorizacion` (diseño: `docs\superpowers\specs\2026-11-25-autorizacion-gastos-design.md`). Verificado contra SQL Server real y por HTTP (97 comprobaciones, incluidas las carreras de dos peticiones simultáneas). Sin probar: pantallas por rol y los correos de aviso a quien debe actuar.
Tramo 5 (hecho el 2026-11-26, sin migración: usa columnas que ya existían): cierre de la orden por el jefe ejecutor (el Encargado) con botón y contraseña otra vez (`PUT api/Ordenes/{n}/Cierre`, pasa a `Cerrada`; también `SUPER_ADMIN`), rechazo del cierre con motivo que devuelve la orden a `EnProceso` (`PUT api/Ordenes/{n}/Cierre/Rechazo`) y PDF de auditoría de la orden (`GET api/Ordenes/{n}/Pdf`, QuestPDF, con quién autorizó cada gasto; RF-015, RF-019, RF-020). El solicitante no cierra (David, 2026-11-26). Diseño: `docs\superpowers\specs\2026-11-26-cierre-y-pdf-design.md`. Además se encapsularon `OrdenDeTrabajo`, `Material`, `OrdenMaterial` y `MovimientoInventario` (el estado y el saldo solo cambian con métodos de la propia entidad). Suite de 904 pruebas; verificado por HTTP contra SQL Server real (permisos, rechazo y cierre, bloqueo de intentos, carrera de dos cierres, cuenta y rol revisados en la base, PDF con su contenido, ciclo completo de la orden y descuento de material). Sin probar: pantallas por rol y los correos.
Separar al `JEFE_EJECUTOR` por ramo: descartado el 2026-11-26. El sistema atiende solo el trabajo físico (Mantenimiento); Cómputo queda fuera y una solicitud de cómputo se rechaza con motivo. Si Cómputo entra algún día, la solicitud apuntaría al área ejecutora (`Area.JefeId`).

Salida: una solicitud recorre todo el proceso real de punta a punta usando solo la API.

### Fase 2: pantallas web por rol
Hoy solo `SUPER_ADMIN` puede entrar. Orden propuesto: Solicitante, Técnico, Jefe de área, Jefe ejecutor y Jefe de oficina, Subdirector, Finanzas. Cada rol necesita su destino en `Roles.Destinos` y sus vistas. Los diseños ya existen en el canvas "Pantallas por rol" y en los zips de Stitch.
Incluye: aprobar y cancelar solicitudes, diagnóstico y dictamen con fotos, cierre (solo el jefe ejecutor), mostrar `DiasEstimados`.

Salida: cada rol completa su parte del flujo sin usar Scalar ni Postman.

### Fase 3: inventario y materiales
Herramientas, materiales y movimientos con CRUD. Préstamo, devolución, pérdida y cobro (RF-012, RF-013). Consumo de materiales en la orden con descuento de existencia en la misma transacción (RF-014). Entradas de material y altas o bajas de piezas (RF-024). Alertas de existencias.

Salida: no se puede prestar ni consumir más de lo que hay.

### Fase 4: administración, reportes y auditoría
- CRUD de usuarios con alta, edición, rol, área, activar o desactivar y restablecer contraseña (RF-003, RF-025).
- Administración de catálogos: Edificios, TiposDeServicio, Categorias, CondicionesHerramienta y EstadosHerramienta (RF-004).
- Consulta de bitácora con filtros y trigger de inmutabilidad en `Bitacora` (RF-027).
- Reportes en PDF y PDF de la solicitud y la orden con firmas electrónicas (RF-019, RF-028).
- Notificaciones por correo (RF-018, decidido mantenerlas). Se avisa a quien debe actuar y al solicitante cuando hay respuesta, por ejemplo: solicitud en `PorAprobar` al jefe del área, en `Pendiente` al jefe ejecutor, rechazo al solicitante con el motivo, orden asignada al técnico, y autorización o cierre pendiente a quien corresponda. La lista final se fija al terminar la fase 1. Requiere una cuenta SMTP institucional (ver decisiones abiertas).

Salida: el Administrador opera el sistema sin tocar la base de datos.

### Fase 5: calidad y puesta en operación
- Pruebas: reglas de dominio y servicios (`SolicitudService`, `OrdenService`, `DictamenService`, `AuthService`, `AreaService`), `Dictamen`, `TipoImagen`, `Material.Descontar` y pruebas de integración de la API. Hoy hay 4 clases de prueba.
- Manejo global de errores en la API con formato `{ mensaje }`.
- Hardening: `Cookie.SecurePolicy` y `SameSite`, `UseForwardedHeaders` si hay proxy, validar `Jwt:Key` al arrancar, secretos fuera de `appsettings`, cuenta SQL de la API sin `db_owner`.
- README con instalación, migraciones, roles y variables de entorno. Plantilla de `appsettings` con `Evidencias:Ruta`.
- Datos de prueba que cubran los 8 roles, la jerarquía de áreas y todos los estados.
- Respaldos diarios (RNF-011) y UAT con Administrador, Encargado, Técnico y Solicitantes.

## 4. Decisiones abiertas

1. Quién cierra la orden (RESUELTO el 2026-11-26): el jefe ejecutor, en un solo paso (opción A). Falta que el SRS v3.0 lo diga; si el Encargado pide dos pasos como el SRS v2.1 (verifica y el Administrador aprueba), se agrega un estado y se rehace `CierreService`.
2. Cuenta SMTP institucional autorizada para envío de correos. Sin ella no se pueden probar las notificaciones. Los correos ya se mantienen como requisito.
3. ¿Se aceptan fotos HEIC de iPhone? Hoy la API las rechaza con 400.
4. ¿Cómo se hospeda la API? El límite de IIS de 30 MB corta antes que los 32 MB del límite de la API.
5. ¿Cuentas para estudiantes? Hoy no hay, y David va a preguntar mejor antes de decidirlo.
6. Fecha límite y qué se entrega al docente. Sin esto no se pueden poner fechas a las fases.
7. Retención de la bitácora (resuelto el 2026-11-25 con decisión de David): el trigger `TR_Bitacora_Inmutable` bloquea todo `UPDATE` y `DELETE`; la única forma de borrar es `POST api/Bitacora/Purga`, solo para `SUPER_ADMIN`, que llama al procedimiento `dbo.usp_PurgarBitacora`. Ese procedimiento comprueba que quien purga sea un `SUPER_ADMIN` activo, desactiva el trigger, borra solo los registros de más de 2 años, lo vuelve a activar y deja una constancia permanente (quién, cuándo, cuántos, de qué fechas a qué fechas y por qué; también cuando no había nada que borrar) en la tabla `PurgasBitacora`, que también es inmutable. La cuenta SQL de la API solo necesita `GRANT EXECUTE ON dbo.usp_PurgarBitacora`, nunca `ALTER` sobre la tabla; la plantilla `docs/permisos-cuenta-api.sql` (verificada con un usuario de prueba) deja esa cuenta sin `ALTER`, `UPDATE` ni `DELETE` sobre `Bitacora` (sí puede insertar) y sin escritura sobre `PurgasBitacora`. Hay que correrla al desplegar con el usuario real: el repo no define esa cuenta. Los triggers no frenan a quien sea `db_owner`, así que esa cuenta no debe serlo. Alcance de la constancia: se escribe cuando la purga corre, también si no había nada que borrar; un fallo (timeout, deadlock) o un rechazo de validación revierte todo y no deja constancia en la base, solo en el log de la app. Lo borrado no se archiva: la constancia guarda el conteo y el rango de fechas, no las filas. La primera purga puede ser grande y bloquea las escrituras de la bitácora hasta terminar: correrla en una ventana de mantenimiento. Falta confirmar si "2 años" cumple la norma que aplique a la institución y si hay que archivar las filas antes de borrarlas.

## 5. Riesgos

- Los triggers de inmutabilidad con INSERT de EF y `OUTPUT` no están probados. Es lo primero de la fase 0.
- Las pantallas por rol (fase 2) son el mayor volumen de trabajo y dependen de que la fase 1 esté estable.
- Si el Encargado pide el cierre en dos pasos, hay que rehacer `CierreService` y agregar un estado.
