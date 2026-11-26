# Tramo 5: conformidad del solicitante y PDF de auditoría (diseño corto)

Fecha: 2026-11-26. Rama `mejoras-arquitectura`.

## Intención

Una orden en `FinalizadaTecnico` todavía no está cerrada: el solicitante debe confirmar que el trabajo quedó bien (conformidad) o devolverlo con un motivo. De la conformidad depende el cierre y, según el proceso real, el pago. Además, cada orden necesita un expediente en PDF para auditoría, con quién autorizó cada gasto.

## Metas

- El solicitante firma la conformidad con un botón y su contraseña; la orden pasa a `Cerrada`.
- El solicitante puede rechazar la conformidad con un motivo; la orden vuelve a `EnProceso` y el motivo queda en la bitácora.
- PDF del expediente de la orden: solicitud, dictamen y evidencias, cotización, decisiones de autorización, material usado, conformidad y bitácora.

## No metas

- Separar al `JEFE_EJECUTOR` por ramo. Decisión de David (2026-11-26): el sistema atiende solo el trabajo físico (electricidad, luz, limpieza, plomería, mobiliario), o sea Mantenimiento. Cómputo queda fuera: una solicitud de cómputo se rechaza con motivo. Si Cómputo entra algún día, la opción recomendada es que la solicitud apunte al área ejecutora (`Area.JefeId` ya liga a cada jefe con su área).
- Cierre automático por tiempo: una orden sin firmar sigue en `FinalizadaTecnico` hasta que alguien la firme o la rechace.
- Firma dibujada en pantalla. La pantalla del solicitante llega con las pantallas por rol (otra sesión); este tramo es la API.
- Notificaciones por correo (fase aparte del plan).

## Decisiones de David

- Cierra el solicitante con su conformidad. Pendiente de confirmar con el Encargado; si cambia, se rehace esta parte, por eso vive en un solo servicio.
- Firma: botón y contraseña otra vez, para que una sesión abierta ajena no pueda firmar (2026-11-26, opción B).
- Si no está conforme, la orden vuelve a `EnProceso` con su motivo en la bitácora.

## Enfoques considerados

- **Firma**: A) solo botón con la sesión; B) botón y contraseña (elegido); C) firma dibujada.
- **PDF**: A) QuestPDF (API fluida en C#, escribe tablas y encabezados en código; la licencia Community es gratuita para organizaciones pequeñas, hay que confirmar que cubre a la institución); B) PdfSharp/MigraDoc (MIT, sin duda de licencia, más verboso). Elegido A por mantenibilidad; la generación queda detrás de una interfaz y cambiar de librería no toca el resto.

## Diseño

### Conformidad (`ConformidadService`, en `SistemaSolicitudesApplication/Ordenes/`)

Rutas en un controlador propio (`ConformidadController`): el `[Authorize]` de clase de `OrdenesController` no deja pasar al solicitante.

| Ruta | Datos | Efecto |
|---|---|---|
| `PUT api/Ordenes/{n}/Conformidad` | `{ contrasena }` | `FinalizadaTecnico` -> `Cerrada`; guarda `FechaVerificacion` y `UsuarioId_Verificador`; bitácora "Conformidad firmada" |
| `PUT api/Ordenes/{n}/Conformidad/Rechazo` | `{ motivo }` (obligatorio, máx. 500) | `FinalizadaTecnico` -> `EnProceso`; bitácora "Conformidad rechazada" con el motivo |

Quién puede: el solicitante de la solicitud, el jefe de su área (o de un área superior en el árbol, mismo criterio que la aprobación) y `SUPER_ADMIN`. Quien no tiene relación con la orden recibe "no existe" (no descubre qué órdenes hay). Roles del grupo `Rol.FirmanConformidad`: `SUPER_ADMIN`, `SOLICITANTE`, `TECNICO` (también crea solicitudes) y `JEFE_AREA_SOLICITANTE`.

La contraseña se compara con `IContrasenaHasher`. Los fallos cuentan en `IIntentosLoginService` con un ámbito propio (clave `conformidad-intentos:{correo}`; la del login sigue siendo `login-intentos:{correo}`): tras 5 fallos en 15 minutos, 15 minutos de bloqueo, sin bloquear el inicio de sesión. Un fallo da 400, el bloqueo 429. El estado es token de concurrencia: dos peticiones simultáneas, una gana y la otra recibe conflicto.

El cierre queda en la orden (`FechaVerificacion`, `UsuarioId_Verificador`), que no se purga, y en la bitácora. No hay migración: las columnas ya existen.

### PDF (`OrdenPdfService`, interfaz `IGeneradorPdfOrden`)

`GET api/Ordenes/{n}/Pdf`: las mismas órdenes que ve el rol (`OrdenesVisibles`; el técnico solo las suyas, subdirector y Finanzas las de su paso). `OrdenPdfService` arma un modelo plano (`ExpedienteOrdenDto`) con consultas de solo lectura; `GeneradorPdfOrden` (Infrastructure, QuestPDF) lo dibuja. Application no conoce la librería.

Contenido: datos de la orden y de la solicitud; dictamen con el nombre y SHA-256 de cada foto (no se incrustan las fotos); cotización (archivo y SHA-256); tabla de decisiones de autorización (paso, resolución, quién, cuándo, motivo, partida y monto) leída de `DecisionesAutorizacion`; material usado; conformidad (quién y cuándo); bitácora de la solicitud y de la orden; pie con quién y cuándo generó el PDF.

Respuesta: `application/pdf`, descarga, `X-Content-Type-Options: nosniff`, `Cache-Control: private, no-store` y límite de 2 generaciones simultáneas por usuario (política `pdf`). Se puede generar en cualquier estado; el PDF muestra el estado, así que una orden abierta sale como expediente parcial.

## Decisiones del implementador (por confirmar con David)

- Rechazar la conformidad no pide contraseña: no cierra nada, es reversible y queda en la bitácora.
- El rol y el estado activo se revisan en la base al firmar o rechazar (el token dura 3 horas). Los fallos de contraseña usan un ámbito propio en `IIntentosLoginService` (`conformidad`), separado del login.
- El PDF incluye la bitácora de la orden y de su solicitud para todos los roles que ven la orden, porque es el reporte de auditoría. Lleva los últimos 500 registros y avisa cuántos omite. Decisiones y materiales no se recortan: un recorte ahí escondería datos de auditoría.
- El solicitante y el jefe de su área firman la conformidad, pero no descargan el PDF (`VenOrdenes` no los incluye). David lo confirmó el 2026-11-26: queda así, sin versión corta para el solicitante.
- Tras un rechazo, el técnico vuelve a finalizar y debe declarar solo el material nuevo: la API suma lo declarado a lo ya descontado. Una salida de almacén no guarda su `Num_Control` (`MovimientoInventario`); ligarla a la orden pide una migración, y David decide.
- Dashboard (David, 2026-11-26: sí separar): `MantenimientosFinalizados` y la eficiencia del mes cuentan solo `Cerrada`; las órdenes en `FinalizadaTecnico` salen aparte en `OrdenesPorConformidad`. Se ajustaron dos pruebas de `DashboardServiceTests`.
- Rechazo sin contraseña, y sin migración para ligar el almacén a la orden: David lo aprobó (2026-11-26).
- Licencia: QuestPDF Community se asume. David no sabe si la institución la cubre (2026-11-26): confirmar antes de desplegar; el plan B es MigraDoc (MIT).

## Lo que se deja al implementador

Nombres exactos de DTO, mensajes de error y el diseño visual del PDF (A4, encabezado con el folio, secciones con tabla). Pruebas y verificación contra SQL Server: hechas el 2026-11-26 (797 pruebas; 105 comprobaciones por HTTP).
