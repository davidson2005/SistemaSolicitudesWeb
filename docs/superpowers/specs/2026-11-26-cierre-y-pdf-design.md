# Tramo 5: cierre de la orden y PDF de auditoría (diseño corto)

Fecha: 2026-11-26. Rama `mejoras-arquitectura`.

Historial: el 2026-11-26 se construyó primero con la conformidad del solicitante (commit `5f25616`). El mismo día David decidió que NO cierra el solicitante sino el jefe ejecutor (opción A de dos); este documento ya describe el modelo vigente.

## Intención

Una orden en `FinalizadaTecnico` todavía no está cerrada: el jefe ejecutor (el Encargado, que manda al técnico y responde por el trabajo) revisa lo que el técnico terminó y la cierra, o la devuelve con un motivo. De ese cierre depende, según el proceso real, el pago. Además, cada orden necesita un expediente en PDF para auditoría, con quién autorizó cada gasto.

## Metas

- El jefe ejecutor cierra la orden con un botón y su contraseña; la orden pasa a `Cerrada`.
- El jefe ejecutor puede rechazar el cierre con un motivo; la orden vuelve a `EnProceso` y el motivo queda en la bitácora.
- PDF del expediente de la orden: solicitud, dictamen y evidencias, cotización, decisiones de autorización, material usado, cierre y bitácora.

## No metas

- Separar al `JEFE_EJECUTOR` por ramo. Decisión de David (2026-11-26): el sistema atiende solo el trabajo físico (electricidad, luz, limpieza, plomería, mobiliario), o sea Mantenimiento. Cómputo queda fuera: una solicitud de cómputo se rechaza con motivo. Si Cómputo entra algún día, la opción recomendada es que la solicitud apunte al área ejecutora (`Area.JefeId` ya liga a cada jefe con su área).
- Cierre en dos pasos (el Encargado verifica y el Administrador aprueba, como dice el SRS v2.1): opción B, descartada. Si el Encargado la pide, hace falta un estado nuevo entre `FinalizadaTecnico` y `Cerrada`.
- Que el solicitante cierre o dé su conformidad. Su opinión no es un paso del sistema.
- Cierre automático por tiempo: una orden sin cerrar sigue en `FinalizadaTecnico` hasta que el jefe ejecutor la cierre o la rechace.
- Firma dibujada en pantalla. La pantalla llega con las pantallas por rol (otra sesión); este tramo es la API.
- Notificaciones por correo (fase aparte del plan).

## Decisiones de David

- Cierra el jefe ejecutor (opción A); `SUPER_ADMIN` también puede. Vive en un solo servicio (`CierreService`) por si el proceso vuelve a cambiar.
- Firma: botón y contraseña otra vez, para que una sesión abierta ajena no pueda cerrar (2026-11-26, opción B de las firmas).
- Si quien cierra no está conforme, la orden vuelve a `EnProceso` con su motivo en la bitácora.

## Enfoques considerados

- **Quién cierra**: A) el jefe ejecutor solo (elegido); B) el Encargado verifica y el Administrador aprueba, en dos pasos; C) el solicitante da su conformidad y el jefe ejecutor cierra (descartado: agrega un estado sin que David lo pida).
- **Firma**: A) solo botón con la sesión; B) botón y contraseña (elegido); C) firma dibujada.
- **PDF**: A) QuestPDF (API fluida en C#, escribe tablas y encabezados en código; la licencia Community es gratuita para organizaciones pequeñas, hay que confirmar que cubre a la institución); B) PdfSharp/MigraDoc (MIT, sin duda de licencia, más verboso). Elegido A por mantenibilidad; la generación queda detrás de una interfaz y cambiar de librería no toca el resto.

## Diseño

### Cierre (`CierreService`, en `SistemaSolicitudesApplication/Ordenes/`)

Rutas en `CierreController`, con su propio `[Authorize(Roles = Rol.CierranOrden)]`.

| Ruta | Datos | Efecto |
|---|---|---|
| `PUT api/Ordenes/{n}/Cierre` | `{ contrasena }` | `FinalizadaTecnico` -> `Cerrada`; guarda `FechaVerificacion` y `UsuarioId_Verificador`; bitácora "Orden cerrada" |
| `PUT api/Ordenes/{n}/Cierre/Rechazo` | `{ motivo }` (obligatorio, máx. 500) | `FinalizadaTecnico` -> `EnProceso`; bitácora "Cierre rechazado" con el motivo |

Quién puede: `JEFE_EJECUTOR` y `SUPER_ADMIN`; cualquier otro rol (solicitante, jefe de área, técnico, subdirector, Finanzas) recibe 403. El servicio vuelve a revisar en la base que la cuenta esté activa y con el mismo rol del token, y busca la orden con `OrdenesVisibles` como el resto de las acciones.

La contraseña se compara con `IContrasenaHasher`. Los fallos cuentan en `IIntentosLoginService` con un ámbito propio (clave `cierre-intentos:{correo}`; la del login sigue siendo `login-intentos:{correo}`): tras 5 fallos en 15 minutos, 15 minutos de bloqueo, sin bloquear el inicio de sesión. Un fallo da 400, el bloqueo 429. El estado es token de concurrencia: dos peticiones simultáneas, una gana y la otra recibe conflicto.

La transición vive en `OrdenDeTrabajo.Cerrar(verificadorId, fecha)` y `OrdenDeTrabajo.RechazarCierre()`. El cierre queda en la orden (`FechaVerificacion`, `UsuarioId_Verificador`), que no se purga, y en la bitácora. No hay migración: las columnas ya existían.

### PDF (`OrdenPdfService`, interfaz `IGeneradorPdfOrden`)

`GET api/Ordenes/{n}/Pdf`: las mismas órdenes que ve el rol (`OrdenesVisibles`; el técnico solo las suyas, subdirector y Finanzas las de su paso). `OrdenPdfService` arma un modelo plano (`ExpedienteOrdenDto`) con consultas de solo lectura; `GeneradorPdfOrden` (Infrastructure, QuestPDF) lo dibuja. Application no conoce la librería.

Contenido: datos de la orden y de la solicitud; dictamen con el SHA-256 de cada foto (no se incrustan); cotización (archivo y SHA-256); tabla de decisiones de autorización (paso, resolución, quién, cuándo, motivo, partida y monto) leída de `DecisionesAutorizacion`; material usado; cierre ("Cerrada por", fecha); bitácora de la solicitud y de la orden; pie con quién y cuándo generó el PDF.

Respuesta: `application/pdf`, descarga, `X-Content-Type-Options: nosniff`, `Cache-Control: private, no-store` y límite de 2 generaciones simultáneas por usuario (política `pdf`). Se puede generar en cualquier estado; el PDF muestra el estado, así que una orden abierta sale como expediente parcial.

## Decisiones del implementador (aprobadas por David el 2026-11-26)

- Rechazar el cierre no pide contraseña: no cierra nada, es reversible y queda en la bitácora.
- El PDF incluye la bitácora de la orden y de su solicitud para todos los roles que ven la orden, porque es el reporte de auditoría. Lleva los últimos 500 registros y avisa cuántos omite. Decisiones y materiales no se recortan: un recorte ahí escondería datos de auditoría.
- El solicitante no descarga el PDF (`VenOrdenes` no lo incluye) y no hay versión corta para él.
- Tras un rechazo, el técnico vuelve a finalizar y debe declarar solo el material nuevo: la API suma lo declarado a lo ya descontado. Una salida de almacén no guarda su `Num_Control` (`MovimientoInventario`); ligarla a la orden pide una migración y David decidió no hacerla por ahora.
- Dashboard: `MantenimientosFinalizados` y la eficiencia del mes cuentan solo `Cerrada`; las órdenes en `FinalizadaTecnico` salen aparte en `OrdenesPorCerrar`.
- Licencia: QuestPDF Community se asume. David no sabe si la institución la cubre: confirmar antes de desplegar; el plan B es MigraDoc (MIT).

## Verificación

Hecha el 2026-11-26: suite de pruebas (904, con reglas rotas a propósito para comprobar que fallan) y comprobaciones por HTTP contra SQL Server real (permisos, rechazo y cierre, bloqueo de intentos sin afectar el login, carrera de dos cierres, PDF con su contenido, dashboard).
